using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Çökme ve takılma nedenini arar; hiçbir dosyayı değiştirmez. Üç kaynağa bakar: modların gösterdiği ama var olmayan kayıtlar,
    /// son çökme kaydı (Crash Logger / Buffout) ve betik gecikme raporu (Script and DLL Lag Recorder).
    /// </summary>
    public static class ModDoctor
    {
        public static List<ModProblem> Examine(GameType game, string installPath, string? documents = null, string? localAppData = null, CancellationToken ct = default)
        {
            var list = BrokenLinks(game, installPath, localAppData, ct);
            string? folder = game switch { GameType.SkyrimSE => @"Skyrim Special Edition\SKSE", GameType.Fallout4 => @"Fallout4\F4SE", _ => null };
            if (folder == null) return list;
            if (LaunchCheck.SaveWarning(game, installPath, documents, localAppData) is { } save) list.Add(new(ProblemLevel.Critical, "Son kayıt kapalı ya da silinmiş modlara bağlı", save));
            list.AddRange(BodyMods(game, installPath, localAppData));
            list.AddRange(PerkMods(game, installPath, localAppData));
            if (ScriptMismatch(game, installPath) is { } scripts) list.Add(scripts);
            string logs = Path.Combine(documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", folder);
            if (!Directory.Exists(logs)) return list;
            string loader = Path.Combine(logs, game == GameType.SkyrimSE ? "skse64.log" : "f4se.log");
            if (File.Exists(loader)) list.AddRange(ReadLoader(ReadOpen(loader), Path.Combine(installPath, "Data", game == GameType.SkyrimSE ? "SKSE" : "F4SE", "Plugins")));
            if (Newest(logs, "crash-*.log") is { } crash) list.Add(ReadCrash(File.ReadAllText(crash.FullName), crash.LastWriteTime));
            string lag = Path.Combine(logs, "ScriptLagRecorder");
            if (Directory.Exists(lag) && Newest(lag, "*.txt") is { } report && ReadLag(File.ReadAllText(report.FullName)) is { Length: > 0 } answer)
                list.Add(new(ProblemLevel.Information, $"Betik gecikme raporu ({report.LastWriteTime:dd.MM HH:mm})", answer));
            return list;
        }

        private static FileInfo? Newest(string folder, string pattern) => new DirectoryInfo(folder).EnumerateFiles(pattern).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();

        // ---- Script yükleyicisinin açamadığı eklentiler ----

        // Oyun açıkken de okunur: yükleyici günlüğü yazmak için açık tutar.
        private static string[] ReadOpen(string file)
        {
            try
            {
                using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                return reader.ReadToEnd().Split('\n');
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
        }

        private static readonly Regex Refused = new(@"^plugin (?<dll>.+?\.dll) \(.*?\) (?<why>must be recompiled|disabled|reported as incompatible|couldn't load|.*fatal error)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>SKSE / F4SE son açılışta hangi .dll dosyasını oyunun sürümüne uymadığı için almadı?</summary>
        internal static List<ModProblem> ReadLoader(IEnumerable<string> lines, string plugins) =>
            lines.Select(l => Refused.Match(l)).Where(m => m.Success).Select(m => m.Groups["dll"].Value).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(d => File.Exists(Path.Combine(plugins, d)))
                .Select(d => new ModProblem(ProblemLevel.Warning, $"{d}: oyunun sürümüne uymuyor",
                    "Script yükleyicisi bu dosyayı açamadı; açılıştaki eklenti hatasının nedeni budur. Modun güncel sürümünü kur; yoksa modu kapat.")).ToList();

        // ---- Vücut modları ----

        internal static List<ModProblem> BodyMods(GameType game, string installPath, string? localAppData = null)
        {
            var list = new List<ModProblem>();
            if (game != GameType.SkyrimSE) return list;
            var on = ConflictScanner.ActivePlugins(game, installPath, localAppData).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool cbbe = on.Contains("3BBB.esp"), unp = on.Contains("BHUNP3BBB.esp");
            if (cbbe && unp) list.Add(new(ProblemLevel.Warning, "İki kadın vücudu modu birlikte açık: CBBE 3BA ve BHUNP",
                "İkisi aynı vücut dosyalarını değiştirir. Birini seç, ötekini mod yöneticisinde kapat; zırhların hangisi için yapıldığına bak."));
            string plugins = Path.Combine(installPath, "Data", "SKSE", "Plugins");
            if ((cbbe || unp) && !(Directory.Exists(plugins) && Directory.EnumerateFiles(plugins, "*.dll").Any(f => Regex.IsMatch(Path.GetFileName(f), "^(cbp|hdtsmp)", RegexOptions.IgnoreCase))))
                list.Add(new(ProblemLevel.Warning, "Vücut fiziği için gereken mod eksik", "3BA / BHUNP hareketi CBPC ya da FSMP (Faster HDT-SMP) ile çalışır; ikisi de kurulu değil. Nexus'tan oyunun sürümüne uygun olanını kur."));
            return list;
        }

        /// <summary>Yetenek ağacını baştan kuran modlar aynı ağaçları değiştirir; ikisi birlikte açıksa sonda yüklenen ötekini yarım bırakır.</summary>
        internal static List<ModProblem> PerkMods(GameType game, string installPath, string? localAppData = null)
        {
            var list = new List<ModProblem>();
            if (game != GameType.SkyrimSE) return list;
            var on = ConflictScanner.ActivePlugins(game, installPath, localAppData).Where(p => Regex.IsMatch(p, @"^(Ordinator - Perks of Skyrim|Adamant|Vokrii - Minimalistic Perks of Skyrim|SPERG-SSE)\.esp$", RegexOptions.IgnoreCase)).ToList();
            if (on.Count > 1) list.Add(new(ProblemLevel.Critical, "Birden çok yetenek ağacı modu açık: " + string.Join(", ", on.Select(Path.GetFileNameWithoutExtension)),
                "Hepsi aynı yetenek ağaçlarını değiştirir. Kaydında kullandığını bırak, ötekini mod yöneticisinde kapat."));
            return list;
        }

        /// <summary>
        /// SKSE / F4SE'nin betikleri (.pex) ile .dll dosyası aynı sürümden mi? İkisi aynı günlerde derlenir; arada bir aydan fazla varsa başka bir mod
        /// (çoğunlukla VR ya da eski sürüm) betiklerin üzerine yazmıştır.
        /// </summary>
        internal static ModProblem? ScriptMismatch(GameType game, string installPath)
        {
            string? name = game switch { GameType.SkyrimSE => "SKSE", GameType.Fallout4 => "F4SE", _ => null };
            if (name == null) return null;
            string script = Path.Combine(installPath, "Data", "Scripts", name + ".pex");
            if (!File.Exists(script)) return null;
            try
            {
                var newest = Directory.EnumerateFiles(installPath, game == GameType.SkyrimSE ? "skse64_1_*.dll" : "f4se_1_*.dll").Select(Built).DefaultIfEmpty().Max();
                byte[] pex = File.ReadAllBytes(script);
                if (newest.Year < 2012 || pex.Length < 16) return null;
                bool little = pex[0] == 0xDE; // Fallout 4 betikleri küçük uçludur
                long seconds = little ? BinaryPrimitives.ReadInt64LittleEndian(pex.AsSpan(8)) : BinaryPrimitives.ReadInt64BigEndian(pex.AsSpan(8));
                if (seconds is <= 0 or > 4102444800) return null;
                var scripts = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
                if (Math.Abs((newest - scripts).TotalDays) <= 30) return null;
                return new(ProblemLevel.Critical, $"{name} betikleri başka bir sürümden ({scripts:yyyy}, olması gereken {newest:yyyy})",
                    $"Bir mod {name} betiklerinin üzerine yazmış; çoğunlukla VR ya da eski sürüm {name} paketidir. Mod yöneticisinde o paketi kapat, asıl {name} açık kalsın ve modları yeniden dağıt.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        private static DateTime Built(string dll)
        {
            using var file = new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[4096];
            int n = file.Read(head, 0, head.Length);
            int pe = n > 64 ? BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(60)) : 0;
            return pe <= 0 || pe + 12 > n ? default : DateTimeOffset.FromUnixTimeSeconds(BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(pe + 8))).UtcDateTime;
        }

        // ---- Var olmayan kayıtlar ----

        // Kayıt türü → (alan, gösterdiği şey, sonucu). Yalnız oyunu çökerttiği ya da sonsuz yükletmesi bilinen bağlar.
        private static readonly Dictionary<string, (string Field, string What, string Effect, ProblemLevel Level)[]> Links = new()
        {
            ["NPC_"] = new[] { ("RNAM", "ırk", "Oyun ana menüden önce çökebilir.", ProblemLevel.Critical), ("PKID", "davranış", "Oyun açılışta sonsuza dek yüklenebilir.", ProblemLevel.Critical) },
            ["REFR"] = new[] { ("NAME", "nesne", "Kayıt yüklenirken çökebilir.", ProblemLevel.Warning) },
            ["ACHR"] = new[] { ("NAME", "karakter", "Kayıt yüklenirken çökebilir.", ProblemLevel.Warning) },
            ["LTEX"] = new[] { ("GNAM", "çimen", "Oyun açılışta sonsuza dek yüklenebilir.", ProblemLevel.Critical) },
        };

        public static List<ModProblem> BrokenLinks(GameType game, string installPath, string? localAppData = null, CancellationToken ct = default)
        {
            var problems = new List<ModProblem>();
            if (game is not (GameType.SkyrimSE or GameType.Fallout4)) return problems;
            string data = Path.Combine(installPath, "Data");
            var names = ConflictScanner.ActivePlugins(game, installPath, localAppData).Where(n => File.Exists(Path.Combine(data, n))).ToList();
            var known = new Dictionary<string, HashSet<uint>>(StringComparer.OrdinalIgnoreCase);
            foreach (string n in names) known[n] = new();
            var wanted = new List<(string Plugin, string Record, (string Field, string What, string Effect, ProblemLevel Level) Link, string Owner, uint Id)>();
            var last = new Dictionary<(string Owner, uint Id, string Field), string>();
            foreach (string name in names)
            {
                ct.ThrowIfCancellationRequested();
                bool official = ConflictScanner.IsOfficial(name);
                try { Read(Path.Combine(data, name), name, known, official ? null : wanted, last); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { } // ConflictScanner ayrıca bildirir
            }
            // Ana dosya hiç yoksa onu ConflictScanner söyler; burada ana dosya açık ama içinde kayıt yok.
            foreach (var g in wanted.Where(w => last[(Owner(w.Record), Id(w.Record), w.Link.Field)] == w.Plugin && known.TryGetValue(w.Owner, out var ids) && !ids.Contains(w.Id))
                         .GroupBy(w => (w.Plugin, w.Owner, w.Link)).OrderByDescending(g => g.Key.Link.Level).ThenByDescending(g => g.Count()).Take(40))
                problems.Add(new(g.Key.Link.Level, g.Key.Plugin.Equals(g.Key.Owner, StringComparison.OrdinalIgnoreCase) ? $"{g.Key.Plugin}: kendi içinde olmayan {g.Key.Link.What}" : $"{g.Key.Plugin}: {g.Key.Owner} içinde olmayan {g.Key.Link.What}",
                    $"{g.Count()} yerde var olmayan kaydı gösteriyor (ilk: {g.First().Id:X6}). {g.Key.Link.Effect} " + (g.Key.Plugin.Equals(g.Key.Owner, StringComparison.OrdinalIgnoreCase) ? "Modu yeniden indir ya da yazarına bildir." : $"{g.Key.Owner} modunun sürümü eski ya da eksik olabilir; bu modun istediği sürümü kur.")));
            return problems;
        }

        private static string Owner(string key) => key[..key.LastIndexOf('|')];
        private static uint Id(string key) => Convert.ToUInt32(key[(key.LastIndexOf('|') + 1)..], 16);

        private static void Read(string file, string name, Dictionary<string, HashSet<uint>> known,
            List<(string, string, (string Field, string What, string Effect, ProblemLevel Level), string, uint)>? wanted, Dictionary<(string, uint, string), string> last)
        {
            byte[] b = File.ReadAllBytes(file);
            if (b.Length < 24 || Encoding.ASCII.GetString(b, 0, 4) != "TES4") throw new InvalidDataException();
            var masters = new List<string>();
            int end = Math.Min(b.Length, 24 + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(4)));
            for (int at = 24; at + 6 <= end;)
            {
                int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at + 4));
                if (Encoding.ASCII.GetString(b, at, 4) == "MAST" && at + 6 + n <= end) masters.Add(Encoding.Latin1.GetString(b, at + 6, n).TrimEnd('\0'));
                at += 6 + n;
            }
            (string Owner, uint Id) Resolve(uint id) => ((int)(id >> 24) < masters.Count ? masters[(int)(id >> 24)] : name, id & 0xFFFFFF);
            for (int at = end; at + 24 <= b.Length;)
            {
                string type = Encoding.ASCII.GetString(b, at, 4);
                int size = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at + 4));
                if (type == "GRUP") { at += 24; continue; }
                if (size < 0 || at + 24 + (long)size > b.Length) break;
                uint flags = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at + 8));
                var self = Resolve(BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at + 12)));
                if (known.TryGetValue(self.Owner, out var ids)) ids.Add(self.Id);
                if (Links.TryGetValue(type, out var links))
                {
                    // Aynı kaydı daha sonra yükleyen eklenti geçerlidir; öncekinin bozuk bağı oyuna ulaşmaz.
                    foreach (var link in links) if (wanted != null || last.ContainsKey((self.Owner, self.Id, link.Field))) last[(self.Owner, self.Id, link.Field)] = name;
                    if (wanted != null && (flags & 0x20) == 0) // silinmiş kayıt değil
                    {
                        ReadOnlySpan<byte> body = (flags & 0x40000) != 0 ? Inflate(b, at + 24, size) : b.AsSpan(at + 24, size);
                        for (int f = 0; f + 6 <= body.Length;)
                        {
                            int n = BinaryPrimitives.ReadUInt16LittleEndian(body[(f + 4)..]);
                            string field = Encoding.ASCII.GetString(body.Slice(f, 4));
                            if (field == "XXXX" && f + 10 <= body.Length) { f += 12 + n - 6 + 6 + BinaryPrimitives.ReadInt32LittleEndian(body[(f + 6)..]); continue; }
                            if (f + 6 + n > body.Length) break;
                            if (n == 4)
                                foreach (var link in links)
                                    if (link.Field == field)
                                    {
                                        uint raw = BinaryPrimitives.ReadUInt32LittleEndian(body[(f + 6)..]);
                                        var to = Resolve(raw);
                                        if (raw >= 0x800 || raw >> 24 != 0) wanted.Add((name, self.Owner + "|" + self.Id.ToString("X"), link, to.Owner, to.Id));
                                    }
                            f += 6 + n;
                        }
                    }
                }
                at += 24 + size;
            }
        }

        private static byte[] Inflate(byte[] b, int at, int size)
        {
            if (size < 6) return Array.Empty<byte>();
            byte[] o = new byte[Math.Clamp(BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at)), 0, 64 << 20)];
            try
            {
                using var z = new ZLibStream(new MemoryStream(b, at + 4, size - 4), CompressionMode.Decompress);
                int n = 0, r;
                while (n < o.Length && (r = z.Read(o, n, o.Length - n)) > 0) n += r;
            }
            catch (InvalidDataException) { return Array.Empty<byte>(); }
            return o;
        }

        // ---- Çökme kaydı ----

        private static readonly HashSet<string> System = new(StringComparer.OrdinalIgnoreCase)
        { "ntdll.dll", "kernel32.dll", "kernelbase.dll", "ucrtbase.dll", "vcruntime140.dll", "msvcp140.dll", "user32.dll", "win32u.dll", "combase.dll", "d3d11.dll", "dxgi.dll", "crashlogger.dll", "buffout4.dll", "x3daudio1_7.dll", "xaudio2_7.dll", "steam_api64.dll" };

        /// <summary>Windows'un, sürücünün ya da Steam'in dosyası; mod değildir.</summary>
        internal static bool IsSystemFile(string name) => System.Contains(name) || name.StartsWith("nv", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("nvse", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("api-ms-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("gameoverlayrenderer", StringComparison.OrdinalIgnoreCase);

        /// <summary>Çağrı listesinde adı ilk geçen mod dosyası ve kayıtta en çok anılan eklentiler. Kesin suçlu değil, ilk bakılacak yerdir.</summary>
        internal static ModProblem ReadCrash(string log, DateTime when)
        {
            int stack = log.IndexOf("CALL STACK", StringComparison.OrdinalIgnoreCase);
            int stop = stack < 0 ? -1 : Regex.Match(log[stack..], @"\r?\n\s*(?:REGISTERS|STACK|MODULES|POSSIBLE)\b") is { Success: true } m ? stack + m.Index : log.Length;
            string calls = stack < 0 ? string.Empty : log[stack..stop];
            var dll = Regex.Matches(log.Split('\n').Take(12).FirstOrDefault(l => l.Contains("exception", StringComparison.OrdinalIgnoreCase)) + "\n" + calls, @"0x[0-9A-F]+\s+([\w\-. ]+?\.dll)\+", RegexOptions.IgnoreCase)
                .Select(x => x.Groups[1].Value.Trim()).Where(d => !System.Contains(d) && !d.StartsWith("nv", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToList();
            int plugins = log.IndexOf("\nPLUGINS", StringComparison.OrdinalIgnoreCase);
            var mods = Regex.Matches(plugins < 0 ? log : log[..plugins], @"[^""\\/\r\n\t:\[\]()]+\.es[pml]\b", RegexOptions.IgnoreCase).Select(x => x.Value.Trim())
                .Where(n => !ConflictScanner.IsOfficial(n)).GroupBy(n => n, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key).ToList();
            string detail = dll.Count == 0 && mods.Count == 0 ? "Kayıtta belirli bir mod geçmiyor; oyunun kendi hatası olabilir."
                : (dll.Count > 0 ? "Önce bakılacak dosya: " + string.Join(", ", dll) + ". " : "") + (mods.Count > 0 ? "Kayıtta geçen eklenti: " + string.Join(", ", mods) + ". " : "") + "Kesin kanıt değildir; birini kapatıp dene.";
            return new(ProblemLevel.Warning, $"Son çökme: {when:dd.MM.yyyy HH:mm}", detail);
        }

        /// <summary>Raporun "kısa cevap" bölümü; başlık numaraları her dilde aynıdır.</summary>
        internal static string ReadLag(string report)
        {
            var m = Regex.Match(report.Replace("\r", ""), @"\n1\. [^\n]*\n(.*?)\n2\. ", RegexOptions.Singleline);
            return m.Success ? Regex.Replace(m.Groups[1].Value, @"\s+", " ").Trim() : string.Empty;
        }
    }
}