using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Voice
{
    /// <summary>
    /// Hiçbir yerde kaydı olmayan mod konuşmalarını yapay sesle okur (Piper + LibriTTS-R hazır sesleri).
    /// Oyuncuların sesi taklit edilmez; her ses tipine yalnızca perdesi ve tınısı yakın hazır bir ses verilir.
    /// </summary>
    public sealed class VoiceSynthesizer
    {
        private const string Model = "en_US-libritts_r-medium.onnx";
        private static readonly (string File, string Url, string Sha)[] Downloads =
        {
            ("piper_windows_amd64.zip", "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip", "F3C58906402B24F3A96D92145F58ACBA6D86C9B5DB896D207F78DC80811EFCEA"),
            (Model, "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/libritts_r/medium/en_US-libritts_r-medium.onnx", "10BB85E071D616FCF4071F369F1799D0491492AB3C5D552EC19FB548FAC13195"),
            (Model + ".json", "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/libritts_r/medium/en_US-libritts_r-medium.onnx.json", "B471DC60D2D8335E819C393D196D6FBF792817F40051257B269878505BC9AFB3"),
        };

        // Hazır ses numarası → oyunun ses tipleri. Eşleme, oyundaki kayıtlarla 904 hazır sesin perde ve tını ölçümünden çıkarıldı.
        private static readonly Dictionary<string, int> Speakers = new(StringComparer.OrdinalIgnoreCase);
        private static readonly int[] FemaleBank = { 434, 184, 370, 305, 656, 56, 593 }, MaleBank = { 176, 584, 697, 405, 822, 564, 858, 339 };

        static VoiceSynthesizer()
        {
            foreach (var (id, names) in new[]
            {
                (593, "FemaleKhajiit"), (434, "FemaleElfHaughty FemaleYoungEager FemaleEvenToned FemaleCommoner"),
                (184, "FemaleCommander FemaleDarkElf DLC2FemaleDarkElfCommoner DLC1FemaleVampire FemaleSultry FemaleArgonian"),
                (370, "FemaleNord"), (305, "DLC2FemaleUniqueFrea DLC1SeranaVoice FemaleUniqueKarliah"),
                (656, "FemaleOldKindly FemaleShrill FemaleOldGrumpy FemaleCoward"), (56, "FemaleOrc FemaleCondescending"),
                (697, "MaleCommonerAccented MaleOldKindly MaleEvenTonedAccented"), (564, "MaleOrc MaleArgonian"),
                (822, "MaleUniqueBrynjolf MaleKhajiit DLC1MaleVampire"),
                (176, "DLC2MaleDarkElfCynical MaleNord MaleGuard MaleEvenToned MaleYoungEager MaleCoward MaleSoldier MaleElfHaughty MaleOldGrumpy"),
                (584, "MaleNordCommander MaleCommander MaleDarkElf DLC2MaleDarkElfCommoner"), (339, "MaleBrute"),
                (405, "MaleDrunk MaleCommoner MaleSlyCynical MaleUniqueCicero"), (858, "MaleCondescending"),
            })
                foreach (string name in names.Split(' ')) Speakers[name] = id;
        }

        /// <summary>Kime söyleneceği modda belirtilmeyen satırlar için ses verilen tipler.</summary>
        public static IEnumerable<string> GeneralVoices => Speakers.Keys;

        public static bool IsFemale(string voice) => voice.Contains("female", StringComparison.OrdinalIgnoreCase) || voice.Contains("serana", StringComparison.OrdinalIgnoreCase);

        public static int SpeakerFor(string voice, bool female)
        {
            if (Speakers.TryGetValue(voice, out int id)) return id;
            var bank = female ? FemaleBank : MaleBank;
            return bank[SHA256.HashData(Encoding.UTF8.GetBytes(voice.ToLowerInvariant()))[0] % bank.Length];
        }

        private readonly string _root;
        private string Exe => Path.Combine(_root, "piper", "piper.exe");
        private string Ready => Path.Combine(_root, "hazir");

        public VoiceSynthesizer(string appDataRoot) => _root = Path.Combine(appDataRoot, "Ses");

        public bool IsInstalled => File.Exists(Exe) && File.Exists(Path.Combine(_root, Model)) && File.Exists(Path.Combine(_root, Model + ".json"));

        /// <summary>Yalnızca kullanıcı düğmeye basınca çağrılır. Dosya özeti tutmazsa kurulmaz.</summary>
        public async Task InstallAsync(IProgress<string>? progress, CancellationToken ct)
        {
            Directory.CreateDirectory(_root);
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            foreach (var (file, url, sha) in Downloads)
            {
                string target = Path.Combine(_root, file), part = target + ".indiriliyor";
                if (!File.Exists(target) || Hash(target) != sha)
                {
                    using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
                    {
                        response.EnsureSuccessStatusCode();
                        long total = response.Content.Headers.ContentLength ?? 0, done = 0;
                        await using var from = await response.Content.ReadAsStreamAsync(ct);
                        await using var to = File.Create(part);
                        var buffer = new byte[1 << 20];
                        for (int n; (n = await from.ReadAsync(buffer, ct)) > 0;)
                        {
                            await to.WriteAsync(buffer.AsMemory(0, n), ct);
                            done += n;
                            progress?.Report($"İndiriliyor: {file} — {done >> 20} / {total >> 20} MB");
                        }
                    }
                    if (Hash(part) != sha) { File.Delete(part); throw new InvalidDataException($"{file} beklenen dosya değil; kurulmadı."); }
                    File.Move(part, target, true);
                }
                if (file.EndsWith(".zip", StringComparison.Ordinal)) ZipFile.ExtractToDirectory(target, _root, true);
            }
        }

        /// <summary>Programın modlara eklediği sesleri ve indirilen dosyaları siler.</summary>
        public int Uninstall(string appDataRoot)
        {
            int removed = VoiceCompletion.RemoveAll(Path.Combine(appDataRoot, "VoiceBackups"));
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            return removed;
        }

        /// <summary>Okunacak metin: sahne notları, etiketler ve yıldızlar çıkar. Söylenecek söz kalmazsa boş döner.</summary>
        public static string Speakable(string english)
        {
            string s = Regex.Replace(english, @"\([^)]*\)|\*[^*]*\*|\[[^\]]*\]|<[^>]*>", " ");
            s = Regex.Replace(s.Replace('\u2019', '\'').Replace('\u201C', '"').Replace('\u201D', '"').Replace("\u2026", "..."), @"\s+", " ").Trim();
            return s.Count(char.IsLetter) < 2 ? string.Empty : s;
        }

        private string FileFor(string text, int speaker) =>
            Path.Combine(Ready, $"{speaker}_{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..24]}.fuz");

        public string? Find(string text, int speaker) => FileFor(text, speaker) is var f && File.Exists(f) ? f : null;

        /// <summary>Eksik kayıtları üretir; hazır olanlar yeniden üretilmez, yarıda kesilirse kaldığı yerden sürer.</summary>
        public int Produce(IReadOnlyCollection<(string Text, int Speaker)> wanted, IReadOnlyList<(double Seconds, byte[] Lip)> lips, int workers, IProgress<(int Done, int Total)>? progress, CancellationToken ct)
        {
            Directory.CreateDirectory(Ready);
            var missing = wanted.Distinct().Where(w => Find(w.Text, w.Speaker) == null).ToList();
            if (missing.Count == 0) return 0;
            int done = 0;
            string work = Path.Combine(_root, "gecici_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                var queue = new System.Collections.Concurrent.ConcurrentQueue<(string Text, int Speaker)>(missing);
                Task.WaitAll(Enumerable.Range(0, Math.Clamp(workers, 1, 4)).Select(w => Task.Run(() =>
                {
                    using var piper = Start(gentle: workers <= 1);
                    using var stop = ct.Register(() => { try { piper.Kill(); } catch (InvalidOperationException) { } });
                    var errors = piper.StandardError.ReadToEndAsync();
                    int number = 0;
                    while (queue.TryDequeue(out var item))
                    {
                        ct.ThrowIfCancellationRequested();
                        string wav = Path.Combine(work, $"{w}_{number++}.wav");
                        piper.StandardInput.WriteLine(JsonSerializer.Serialize(new { text = item.Text, speaker_id = item.Speaker, output_file = wav.Replace('\\', '/') }));
                        piper.StandardInput.Flush();
                        if (piper.StandardOutput.ReadLine() == null) { ct.ThrowIfCancellationRequested(); throw new InvalidDataException("Ses üretilemedi: Piper durdu."); }
                        var pcm = Master(ReadWav(wav));
                        try { File.Delete(wav); } catch (IOException) { } // klasörle birlikte silinir
                        double seconds = pcm.Length / (double)XwmaCodec.Rate;
                        byte[] lip = lips.Count == 0 ? Array.Empty<byte>() : lips.MinBy(l => Math.Abs(l.Seconds - seconds)).Lip;
                        string target = FileFor(item.Text, item.Speaker), part = target + "." + w;
                        File.WriteAllBytes(part, XwmaCodec.Fuz(lip, XwmaCodec.Encode(pcm)));
                        File.Move(part, target, true);
                        progress?.Report((Interlocked.Increment(ref done), missing.Count));
                    }
                    piper.StandardInput.Close();
                    if (!piper.WaitForExit(5000)) piper.Kill();
                }, ct)).ToArray());
            }
            catch (AggregateException ex) when (ex.InnerExceptions.All(e => e is OperationCanceledException)) { throw new OperationCanceledException(ct); }
            catch (AggregateException ex) { throw new InvalidDataException(ex.InnerException!.Message, ex); }
            finally { try { Directory.Delete(work, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
            return done;
        }

        // Oyun açıkken Piper bütün çekirdekleri doldurup oyunu yavaşlatıyordu; yalnız son iki iş parçacığında çalışır.
        private Process Start(bool gentle)
        {
            var info = new ProcessStartInfo(Exe)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false), WorkingDirectory = Path.GetDirectoryName(Exe)!
            };
            foreach (string a in new[] { "-q", "-m", Path.Combine(_root, Model), "--json-input" }) info.ArgumentList.Add(a);
            var p = Process.Start(info) ?? throw new InvalidDataException("Piper başlatılamadı.");
            try
            {
                p.PriorityClass = ProcessPriorityClass.Idle;
                int n = Math.Min(Environment.ProcessorCount, 62);
                if (gentle && n > 4) p.ProcessorAffinity = (IntPtr)(3L << (n - 2));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            return p;
        }

        private static short[] ReadWav(string path)
        {
            byte[] b;
            // Piper dosyayı bırakmadan ya da virüs tarayıcı bakarken kısa süre kilitli kalabilir.
            for (int attempt = 0; ; attempt++)
            {
                try { b = File.ReadAllBytes(path); break; }
                catch (IOException) when (attempt < 60) { Thread.Sleep(50); }
            }
            for (int at = 12; at + 8 <= b.Length;)
            {
                int n = Math.Min(BitConverter.ToInt32(b, at + 4), b.Length - at - 8);
                if (n < 0) break;
                if (Encoding.ASCII.GetString(b, at, 4) == "data")
                {
                    var s = new short[n / 2];
                    Buffer.BlockCopy(b, at + 8, s, 0, s.Length * 2);
                    return s;
                }
                at += 8 + n + (n & 1);
            }
            throw new InvalidDataException("Ses dosyası okunamadı.");
        }

        /// <summary>22 kHz → 44,1 kHz; ses düzeyi oyunun konuşmalarıyla eşitlenir, sona kısa sessizlik eklenir.</summary>
        internal static short[] Master(short[] s)
        {
            if (s.Length == 0) throw new InvalidDataException("Boş ses.");
            const int window = 1024;
            double peak = Math.Max(1, s.Max(v => Math.Abs((double)v))), energy = 0;
            int loud = 0;
            for (int at = 0; at + window <= s.Length; at += window)
            {
                double e = 0;
                for (int i = 0; i < window; i++) e += (double)s[at + i] * s[at + i];
                if (Math.Sqrt(e / window) < peak * 0.08) continue;
                energy += e / window; loud++;
            }
            double gain = loud == 0 ? 1 : Math.Min(4260 / Math.Sqrt(energy / loud), 30000 / peak);
            var o = new short[s.Length * 2 + XwmaCodec.Rate / 4];
            double S(int i) => s[Math.Clamp(i, 0, s.Length - 1)];
            for (int i = 0; i < s.Length; i++)
            {
                o[i * 2] = Clip(S(i) * gain);
                o[i * 2 + 1] = Clip((9 * (S(i) + S(i + 1)) - S(i - 1) - S(i + 2)) / 16 * gain);
            }
            return o;
            static short Clip(double v) => (short)Math.Clamp(v, -32000, 32000);
        }

        /// <summary>Aynı kayıt çok ses tipinde kullanılır; aynı diskte ek yer kaplamaz.</summary>
        internal static void Place(string source, string target)
        {
            if (!CreateHardLink(target, source, IntPtr.Zero)) File.Copy(source, target, false);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateHardLink(string target, string source, IntPtr security);

        private static string Hash(string path) { using var f = File.OpenRead(path); using var sha = SHA256.Create(); return Convert.ToHexString(sha.ComputeHash(f)); }
    }
}
