using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Bir oyun oturumunun özeti. Ölçülmeyen değer null kalır, uydurulmaz.</summary>
    public sealed record PlaySession(DateTime Ended, string Settings, string Label, double Minutes, double? Fps, double? Low1, double? StuttersPerMinute,
        double? Gpu, double? VideoMemoryPeak, double Cpu, double MemoryPeak, string Card = "")
    {
        public bool Measured => Fps is > 0 && Low1 is > 0;
    }

    /// <summary>Oyun açıkken örnekleri biriktirir; oyun kapanınca tek satırlık özet çıkarır.</summary>
    public sealed class SessionRecorder
    {
        public const double MinimumMinutes = 3;
        private readonly string _settings, _label, _card;
        private readonly DateTime _started;
        private readonly double _videoMemory;
        private int _count, _gpuCount;
        private double _cpu, _gpu, _ram;
        private double? _vram;
        private FrameStats? _frames;
        private ScreenStats _screen;

        /// <summary>Oyun sürerken arka planda alınan akıcılık örneği.</summary>
        public void Add(ScreenStats s) => _screen = _screen.Add(s);
        public ScreenStats? Screen => _screen.Seconds > 0 ? _screen : null;

        public SessionRecorder((string Settings, string Label) current, GpuInfo? card, DateTime started, string? cardKey = null) { (_settings, _label) = current; _card = cardKey ?? card?.Name ?? ""; _videoMemory = card?.VideoMemory ?? 0; _started = started; }

        public void Add(LoadSample s, FrameStats? frames)
        {
            _count++;
            _cpu += s.Cpu;
            _ram = Math.Max(_ram, 100.0 * s.MemoryUsed / Math.Max(1, s.MemoryTotal));
            if (s.Gpu is { } g) { _gpu += g; _gpuCount++; }
            if (s.VideoMemoryUsed is { } v && _videoMemory > 0) _vram = Math.Max(_vram ?? 0, Math.Min(100, 100.0 * v / _videoMemory));
            if (frames != null && frames.Seconds > (_frames?.Seconds ?? 0)) _frames = frames;
        }

        public PlaySession? Finish(DateTime ended)
        {
            double minutes = (ended - _started).TotalMinutes;
            if (_count == 0 || minutes < MinimumMinutes) return null; // kısa açılış ayar hakkında bir şey söylemez
            var f = _frames is { } x && x.Seconds >= MinimumMinutes * 60 ? x : null;
            // Yönetici izni verilmediyse ekrandan alınan örnekler kullanılır; ikisi de varsa donmayı ekran daha iyi görür.
            double? sent = f == null ? null : f.Stutters / (f.Seconds / 60), seen = Screen?.FreezesPerMinute, stutters = sent is { } a && seen is { } b ? Math.Max(a, b) : sent ?? seen;
            return new PlaySession(ended, _settings, _label, Math.Round(minutes, 1), f?.SessionFps ?? Screen?.Fps, f?.SessionLow1 ?? Screen?.Low1, stutters is { } st ? Math.Round(st, 1) : null,
                _gpuCount == 0 ? null : Math.Round(_gpu / _gpuCount), _vram is { } v ? Math.Round(v) : null, Math.Round(_cpu / _count), Math.Round(_ram), _card);
        }
    }

    /// <summary>Oyun başına son oturumlar ve önce / sonra eşleştirmesi.</summary>
    public static class SessionLog
    {
        private const int Keep = 40;
        private static string FileOf(GameType game, string root) => Path.Combine(root, "Performans", game.ToString(), "oturumlar.json");

        public static List<PlaySession> Load(GameType game, string root)
        {
            try { return File.Exists(FileOf(game, root)) ? JsonSerializer.Deserialize<List<PlaySession>>(File.ReadAllText(FileOf(game, root))) ?? new() : new(); }
            catch (JsonException) { return new(); }
        }

        public static void Add(GameType game, string root, PlaySession session)
        {
            var all = Load(game, root).Append(session).TakeLast(Keep).ToList();
            string file = FileOf(game, root), temp = file + ".yeni";
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temp, JsonSerializer.Serialize(all));
            File.Move(temp, file, overwrite: true);
        }

        /// <summary>Sonra = son oturum, önce = ondan farklı ayarla oynanmış en yakın oturum. FPS ölçülmüş oturumlar yeğlenir.</summary>
        public static (PlaySession? Before, PlaySession? After) Compare(IReadOnlyList<PlaySession> sessions)
        {
            if (sessions.Count == 0) return (null, null);
            string current = sessions[^1].Settings;
            PlaySession? Pick(IEnumerable<PlaySession> s) => s.LastOrDefault(x => x.Measured) ?? s.LastOrDefault();
            var before = sessions.LastOrDefault(s => s.Settings != current)?.Settings;
            return (before == null ? null : Pick(sessions.Where(s => s.Settings == before)), Pick(sessions.Where(s => s.Settings == current)));
        }
    }

    /// <summary>En iyi ayar: önce donanım, sonra oyunun bu bilgisayarda gerçekten nasıl çalıştığı.</summary>
    public static class BestSettings
    {
        public static (GraphicsPreset Preset, string Reason) For(GameType game, HardwareInfo hardware, IReadOnlyList<PlaySession> sessions)
        {
            var start = GraphicsTuner.Recommend(game, hardware);
            // Yalnız hazır üç ayardan biriyle ölçülmüş son oturum yol gösterir.
            var last = sessions.LastOrDefault(s => s.Measured && s.Card == hardware.CardKey && Enum.TryParse<GraphicsPreset>(s.Label, out _));
            string why = (GameNeeds.For(game)?.Text + " Bilgisayarına göre seçildi.").Trim();
            if (last == null) return (start, why);
            var used = Enum.Parse<GraphicsPreset>(last.Label);
            string numbers = $"Son ölçüm: {last.Fps:0} FPS, en düşük {last.Low1:0}";
            double target = hardware.OnBattery ? 40 : 60; // FramePacing bu sınırı koyar
            bool slow = last.Fps < target * 0.75 || last.Low1 < target * 0.47 || last.StuttersPerMinute >= 6;
            // Kare hızı tam ve kart boşken görülen takılma grafik ayarından gelmez; ayarı düşürmek yalnız görüntüyü bozar.
            if (slow && last.Fps >= target * 0.9 && last.Gpu is < 70 && used <= start) return (used, numbers + $". Ekran kartı zorlanmıyor (%{last.Gpu:0}); takılma grafik ayarından gelmediği için bu ayar korundu.");
            if (slow && used > GraphicsPreset.Smooth) return (used - 1 < start ? used - 1 : start, numbers + ". Takıldığı için bir alt ayar seçildi.");
            if (slow) return (used, numbers + ". En hafif ayar seçili; kalan yük işlemciden ya da modlardan geliyor olabilir.");
            if (used > start) return (start, why); // kendiliğinden yukarı çıkılmaz
            return (used, numbers + ". Akıcı çalıştığı için bu ayar korundu.");
        }

        /// <summary>Oturum kaydına yazılan ayar kimliği: hazır ayarın adı ya da "elle", yanında değerlerin özeti.</summary>
        public static (string Settings, string Label) Current(GameType game, string install, string? documents = null, HardwareInfo? hardware = null)
        {
            var options = GraphicsTuner.Options(game, documents);
            string label = options.Count == 0 ? "yok" : "elle";
            foreach (var preset in Enum.GetValues<GraphicsPreset>())
                if (options.Count > 0 && (GraphicsTuner.Plan(game, preset, documents, hardware).Count == 0 || GraphicsTuner.Plan(game, preset, documents).Count == 0)) { label = preset.ToString(); break; }
            string values = string.Join(";", options.Select(o => $"{o.Key}={o.Now}")) + (TexturePack.IsOn(game, install) ? ";HD" : "");
            byte[] hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(values));
            return (label + "-" + Convert.ToHexString(hash, 0, 6), label);
        }
    }
}
