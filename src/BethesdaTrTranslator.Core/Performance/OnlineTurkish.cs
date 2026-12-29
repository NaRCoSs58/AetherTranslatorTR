using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Fonts76 = BethesdaTrTranslator.Core.Fonts.SwfTurkishFontPatcher;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Fallout 76'nın Türkçesi. Yazılan yerler Data\strings klasörü ve kullanıcı onayladıysa resmî metin arşividir (<see cref="PlaceArchive"/>: menü
    /// yazılarını oyun yalnız oradan okur; özgünü saklanır). Öteki .ba2 dosyalarına ve ayarlara dokunulmaz. Modlarda yalnız
    /// eski oyun sürümünden kalma tam metin tablosu değişir (<see cref="SyncModTables"/>): her kuruluşta bizimkinin üstüne yazıp yazıları siliyordu.
    /// Her tablo oyunun o anki resmî tablosundan kurulur: satır kimlikleri birebir aynıdır ("LOOKUP FAILED" çıkmaz), Türkçe yalnız İngilizcesi
    /// değişmemiş satıra yazılır. Oyun güncellenince yeni ve değişen satırlar önce İngilizce gelir, sonra arka planda çevrilir; kalkan satırlar çıkar.
    /// </summary>
    public static class OnlineTurkish
    {
        public sealed class Row
        {
            public string English { get; init; } = string.Empty;
            public string Turkish { get; init; } = string.Empty; // boş: çevrilmesi denendi, güvenli sonuç çıkmadı
        }

        public sealed class Report
        {
            /// <summary>Data\strings tablolarının satırları; aşağıdaki parçaların toplamı tam olarak budur.</summary>
            public Parts Texts { get; } = new();
            /// <summary>Menü dosyasının satırları (arayüz paketine girer).</summary>
            public Parts Menu { get; } = new();
            public int Lines => Texts.Total;
            public int Turkish => Texts.Translated;
            public int KeptFromMods => Texts.Mod;
            public int Unsafe { get; set; }
            /// <summary>Resmî metin arşivi güncellenmiş (ne bizim ne sakladığımız özgün): Türkçesi yeni özgünden yeniden yapıldı.</summary>
            public bool ArchiveUpdated { get; set; }
            /// <summary>Çevrilmeyi bekleyen farklı İngilizce metinler (geliştirici adları sayılmaz).</summary>
            public HashSet<string> Waiting { get; } = new(StringComparer.Ordinal);
            public List<string> OldTables { get; } = new();
            public List<string> Notes { get; } = new();
        }

        /// <summary>Her satır yalnız bir parçada sayılır.</summary>
        public sealed class Parts
        {
            public int Translated { get; set; }
            public int Waiting { get; set; }      // çevrilecek, henüz çevrilmedi
            public int Refused { get; set; }      // çevirisi güvenli çıkmadı, İngilizce duruyor
            public int Names { get; set; }        // kişi, yer, marka adı ya da kısaltma: özgün kalır
            public int Internal { get; set; }     // geliştiricinin iç adı: oyunda görünmez
            public int NoText { get; set; }       // boş, sayı ya da işaret
            public int Mod { get; set; }          // kurulu modun kendi yazısı
            public int Total => Translated + Waiting + Refused + Names + Internal + NoText + Mod;
            /// <summary>Çevrilmesi gereken satırların yüzde kaçı Türkçe.</summary>
            public double Percent => Translated + Waiting + Refused == 0 ? 100 : 100.0 * Translated / (Translated + Waiting + Refused);
            public override string ToString() => $"çevrildi {Translated:N0}, bekliyor {Waiting:N0}, güvenli çevrilemedi {Refused:N0}, özgün kalan ad {Names:N0}, iç ad {Internal:N0}, yazısız {NoText:N0}, mod yazısı {Mod:N0}";

            internal void Add(string english, Row? row)
            {
                if (row is { Turkish.Length: > 0 }) Translated++;
                else if (!Regex.IsMatch(english, @"\p{L}{2}")) NoText++;
                else if (!IsVisible(english)) Internal++;
                else if (row == null) Waiting++;
                else if (english.Length > 60 || Word.Matches(english).Count(w => !SmallWords.Contains(w.Value)) > 3) Refused++;
                else Names++;
            }
        }

        public enum KeepResult { NotInstalled, Current, Busy, Renewed }

        private sealed class State
        {
            public bool Installed { get; set; }
            public string Official { get; set; } = string.Empty;                 // resmî arşivin boyu ve tarihi
            public Dictionary<string, string> Written { get; set; } = new();     // tablo → son yazdığımız dosyanın özeti
            public Dictionary<string, string> Seen { get; set; } = new();        // tablo → boy ve tarih (hızlı denetim)
            public bool ReplaceArchive { get; set; }                             // kullanıcı resmî metin arşivinin değişmesini onayladı
            public string ArchiveSha { get; set; } = string.Empty;               // yerine koyduğumuz arşivin özeti
            public string ArchiveSeen { get; set; } = string.Empty;              // onun boyu ve tarihi
            public string Words { get; set; } = string.Empty;                    // son yazımda kullanılan elle yazılmış karşılıkların özeti
            public string ArchiveKey { get; set; } = string.Empty;               // neyden yapıldığı: aynıysa yeniden kurulmaz
            public Dictionary<string, string> Mods { get; set; } = new();        // Mods klasöründeki tablo → son yazdığımız dosyanın özeti
        }

        private const string Official = "SeventySix - Localization.ba2";
        private const string Absent = ".yoktu";
        // Tuşları bozduğu düşünülen menü ekranları: güncel özgünden yeniden üretilip oyunda denenene kadar pakete ve arşive konmaz.
        private static readonly string[] HeldScreens = { "mainmenu.swf", "atomicshopmenu.swf" };
        private const int OldTableLimit = 200; // resmî tabloda bulunmayan bu kadar satır: dosya eski oyun sürümünden kalmadır
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static readonly object Gate = new();

        private static string Root(string app) => Path.Combine(app, "Performans", "Fallout76", "turkce");
        private static string StatePath(string app) => Path.Combine(Root(app), "durum.json");
        private static string MemoryPath(string app) => Path.Combine(Root(app), "hafiza.gz");
        private static string BackupDir(string app) => Path.Combine(Root(app), "yedek");
        private static string Folder(string install) => Path.Combine(install, "Data", "strings");

        public static bool IsInstalled(string app) => LoadState(app).Installed;
        public static bool HasMemory(string app) => File.Exists(MemoryPath(app));

        // ---- Kaynak yama -----------------------------------------------------------------------------------------

        /// <summary>İndirilenler klasöründeki en yeni Fallout 76 Türkçe metin yaması (zip ya da ba2).</summary>
        public static string? FindPatch(string folder)
        {
            if (!Directory.Exists(folder)) return null;
            return new DirectoryInfo(folder).EnumerateFiles("SeventySix - Localization*")
                .Where(f => f.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".ba2", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
        }

        /// <summary>Yamadaki Türkçeyi, oyunun bugünkü İngilizcesiyle eşleyip hafızaya alır. Oyun klasörüne yazmaz.</summary>
        public static Report Learn(string install, string app, string patch, Func<string, string?>? known = null)
        {
            lock (Gate)
            {
                string? temp = null;
                try
                {
                    if (patch.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        using var zip = ZipFile.OpenRead(patch);
                        var entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".ba2", StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidDataException("Yama dosyasının içinde .ba2 yok.");
                        temp = Path.Combine(Path.GetTempPath(), "aether_f76_" + Guid.NewGuid().ToString("N") + ".ba2");
                        entry.ExtractToFile(temp);
                    }
                    var turkish = ReadArchive(temp ?? patch);
                    var official = ReadOfficial(install, app);
                    if (!turkish.Keys.Any(official.ContainsKey)) throw new InvalidDataException("Bu dosyada Fallout 76 metin tablosu yok.");
                    var memory = LoadMemory(app);
                    var report = new Report();
                    foreach (var (name, rows) in official)
                    {
                        if (!turkish.TryGetValue(name, out var ours)) continue;
                        if (!memory.TryGetValue(name, out var table)) memory[name] = table = new();
                        foreach (var (id, english) in rows)
                        {
                            if (!ours.TryGetValue(id, out var text) || text == english) continue;
                            string? safe = Clean(english, text);
                            if (safe == null) { report.Unsafe++; continue; }
                            table[id] = new Row { English = english, Turkish = safe };
                        }
                    }
                    Spread(official, memory, known);
                    SaveMemory(app, memory);
                    return report;
                }
                finally { if (temp != null && File.Exists(temp)) File.Delete(temp); }
            }
        }

        // ---- Tabloları kurma --------------------------------------------------------------------------------------

        /// <summary>Oyunun bugünkü tablolarının Türkçesini bellekte kurar; diske yazmaz.</summary>
        public static (Dictionary<string, byte[]> Files, Report Report) Compose(string install, string app)
        {
            lock (Gate) return Compose(install, app, LoadState(app), LoadMemory(app));
        }

        private static (Dictionary<string, byte[]>, Report) Compose(string install, string app, State state, Dictionary<string, Dictionary<uint, Row>> memory)
        {
            var report = new Report();
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var official = ReadOfficial(install, app);
            if (!official.Keys.Any(k => k != Menu)) throw new InvalidDataException("Oyunun resmî metin arşivi okunamadı.");
            Spread(official, memory, null);
            foreach (var (name, rows) in official)
            {
                memory.TryGetValue(name, out var table);
                if (name == Menu)
                {
                    foreach (var (id, english) in rows)
                    {
                        var row = table != null && table.TryGetValue(id, out var r) && r.English == english ? r : null;
                        report.Menu.Add(english, row);
                        if (row == null && IsVisible(english)) report.Waiting.Add(english);
                    }
                    continue; // menü yazıları Data\strings'e değil, ayrı arayüz paketine girer
                }
                var mods = ModRows(install, app, state, name, rows, table, report);
                var result = new List<StringsEntry>(rows.Count);
                foreach (var (id, english) in rows)
                {
                    string text = english;
                    if (mods.TryGetValue(id, out var mod)) { text = mod; report.Texts.Mod++; }
                    else
                    {
                        var row = table != null && table.TryGetValue(id, out var r) && r.English == english ? r : null;
                        report.Texts.Add(english, row);
                        if (row is { Turkish.Length: > 0 }) text = row.Turkish;
                        else if (row == null && IsVisible(english)) report.Waiting.Add(english);
                    }
                    result.Add(new StringsEntry { Id = id, Text = text });
                }
                var kind = StringsFileCodec.DetectKind(name);
                byte[] bytes = StringsFileCodec.Write(result, kind, Utf8);
                var back = StringsFileCodec.Read(bytes, kind, Utf8);
                if (back.Count != rows.Count || back.Any(e => !rows.ContainsKey(e.Id))) throw new InvalidDataException($"{name}: satır kimlikleri resmî tabloyla aynı değil; yazılmadı.");
                files[name] = bytes;
            }
            return (files, report);
        }

        /// <summary>
        /// Data\strings içinde bir modun kendi yazısı olan satırlar. Dosya eski oyun sürümünden kalmaysa (artık olmayan yüzlerce satır taşıyorsa)
        /// farkları mod yazısı değil eski metindir: eski bilgi göstermemek için oyunun güncel metni geçerlidir.
        /// </summary>
        private static Dictionary<uint, string> ModRows(string install, string app, State state, string name, Dictionary<uint, string> official, Dictionary<uint, Row>? table, Report report)
        {
            var kept = new Dictionary<uint, string>();
            string path = Path.Combine(Folder(install), name);
            if (!File.Exists(path)) return kept;
            byte[] bytes = ReadShared(path);
            if (state.Written.TryGetValue(name, out var ours) && ours == Sha(bytes))
            {
                path = Path.Combine(BackupDir(app), name); // bizim dosyamız: modun satırları ilk hâlinde aranır
                if (!File.Exists(path)) return kept;
                bytes = File.ReadAllBytes(path);
            }
            var loose = Parse(name, bytes);
            if (loose.Keys.Count(id => !official.ContainsKey(id)) >= OldTableLimit || official.Keys.Count(id => !loose.ContainsKey(id)) >= OldTableLimit)
            {
                report.OldTables.Add(name);
                return kept;
            }
            foreach (var (id, text) in loose)
                if (official.TryGetValue(id, out var english) && text != english
                    && (table == null || !table.TryGetValue(id, out var row) || text != row.English && text != row.Turkish)) kept[id] = text;
            return kept;
        }

        // ---- Kurma, koruma, geri alma ------------------------------------------------------------------------------

        /// <summary>Oyun kapalıyken Türkçe tabloları yazar; ilk yazıştan önce klasördeki dosyalar yedeklenir.</summary>
        public static Report Install(string install, string app, bool replaceArchive = false)
        {
            lock (Gate)
            {
                if (Blocked(install) is { } why) throw new IOException(why);
                if (!HasMemory(app)) throw new InvalidOperationException("Önce Türkçe yama dosyası okunmalı.");
                var state = LoadState(app);
                state.ReplaceArchive |= replaceArchive;
                return Write(install, app, state, LoadMemory(app));
            }
        }

        private static Report Write(string install, string app, State state, Dictionary<string, Dictionary<uint, Row>> memory)
        {
            var (files, report) = Compose(install, app, state, memory);
            Directory.CreateDirectory(Folder(install));
            Directory.CreateDirectory(BackupDir(app));
            var temps = new List<(string Temp, string Target)>();
            try
            {
                foreach (var (name, bytes) in files)
                {
                    string target = Path.Combine(Folder(install), name), copy = Path.Combine(BackupDir(app), name);
                    // Mod yöneticisi dosyayı yeniden koyduysa yedek de o yeni dosya olur.
                    if (File.Exists(target))
                    {
                        byte[] now = ReadShared(target);
                        if (!state.Written.TryGetValue(name, out var ours) || ours != Sha(now)) { File.WriteAllBytes(copy, now); File.Delete(copy + Absent); }
                    }
                    else if (!File.Exists(copy)) File.WriteAllText(copy + Absent, string.Empty);
                    string temp = target + ".aether_yeni";
                    temps.Add((temp, target));
                    File.WriteAllBytes(temp, bytes);
                }
                if (Blocked(install) is { } why) throw new IOException(why); // hazırlık sürerken oyun açıldıysa hiçbir şey değişmez
                state.Installed = true;
                foreach (var (name, bytes) in files) state.Written[name] = Sha(bytes);
                SaveState(app, state); // yarıda kesilirse hangi dosyanın bizim olduğu bilinir
                foreach (var (temp, target) in temps) File.Move(temp, target, overwrite: true);
                foreach (string name in files.Keys) state.Seen[name] = Signature(Path.Combine(Folder(install), name));
                if (state.ReplaceArchive)
                {
                    report.ArchiveUpdated = IsUpdatedArchive(install, app, state);
                    PlaceArchive(install, app, state, files, memory);
                }
                state.Official = OfficialSignature(install);
                state.Words = WordsKey.Value;
                SaveState(app, state);
                SaveMemory(app, memory);
                SyncModTables(install, app, state, files);
                RefreshPack(install, app, memory);
            }
            finally { foreach (var (temp, _) in temps) if (File.Exists(temp)) File.Delete(temp); }
            return report;
        }

        /// <summary>
        /// Sessiz bekçi: oyun güncellendiyse ya da bir mod yöneticisi dosyaları geri koyduysa Türkçe tablolar yeniden kurulur. Değişiklik yoksa yalnız
        /// dosya boyuna ve tarihine bakar. Oyun açıkken ve Steam güncelleme yaparken beklenir.
        /// </summary>
        public static (KeepResult Result, Report? Report) Keep(string install, string app, bool force = false)
        {
            lock (Gate)
            {
                var state = LoadState(app);
                if (!state.Installed) return (KeepResult.NotInstalled, null);
                if (!force && state.Words == WordsKey.Value && state.Official == OfficialSignature(install)
                    && state.Seen.Count > 0 && state.Seen.All(s => Signature(Path.Combine(Folder(install), s.Key)) == s.Value)) return (KeepResult.Current, null);
                if (Blocked(install) != null) return (KeepResult.Busy, null);
                return (KeepResult.Renewed, Write(install, app, state, LoadMemory(app)));
            }
        }

        /// <summary>Data\strings klasörünü kurulumdan önceki hâline döndürür. Sonradan başka programın koyduğu dosyaya dokunulmaz.</summary>
        public static int Remove(string install, string app)
        {
            lock (Gate)
            {
                if (Blocked(install) is { } why) throw new IOException(why);
                var state = LoadState(app);
                int count = 0;
                foreach (var (name, sha) in state.Written)
                {
                    string target = Path.Combine(Folder(install), name), copy = Path.Combine(BackupDir(app), name);
                    if (File.Exists(target) && Sha(ReadShared(target)) != sha) continue;
                    if (File.Exists(copy)) File.Copy(copy, target, true);
                    else if (File.Exists(target)) File.Delete(target);
                    count++;
                }
                foreach (var (relative, sha) in state.Mods)
                {
                    string target = Path.Combine(install, "Mods", relative), copy = Path.Combine(ModBackupDir(app), relative);
                    if (File.Exists(target) && File.Exists(copy) && Sha(ReadShared(target)) == sha) Replace(target, File.ReadAllBytes(copy));
                }
                string live = Path.Combine(install, "Data", Official), kept = OriginalCopy(app);
                if (IsOurArchive(install, state) && File.Exists(kept)) CopyOver(kept, live);
                SaveState(app, new State());
                if (File.Exists(kept)) File.Delete(kept);
                if (Directory.Exists(BackupDir(app))) Directory.Delete(BackupDir(app), true);
                return count;
            }
        }

        // ---- Resmî metin arşivi --------------------------------------------------------------------------------------

        private static string OriginalCopy(string app) => Path.Combine(Root(app), "resmi", Official);

        private static bool IsOurArchive(string install, State state)
        {
            string live = Path.Combine(install, "Data", Official);
            if (state.ArchiveSha.Length == 0 || !File.Exists(live)) return false;
            return Signature(live) == state.ArchiveSeen || Sha(ReadShared(live)) == state.ArchiveSha;
        }

        private static bool IsUpdatedArchive(string install, string app, State state)
        {
            string live = Path.Combine(install, "Data", Official), kept = OriginalCopy(app);
            return state.ArchiveSha.Length > 0 && File.Exists(live) && File.Exists(kept) && !IsOurArchive(install, state) && Sha(ReadShared(live)) != Sha(ReadShared(kept));
        }

        /// <summary>İngilizce özgün metinler: oyundaki arşiv bizimkiyse saklanan özgünden, değilse (oyun güncellendi) oyundakinden okunur.</summary>
        private static string OriginalPath(string install, string app, State state) =>
            IsOurArchive(install, state) && File.Exists(OriginalCopy(app)) ? OriginalCopy(app) : Path.Combine(install, "Data", Official);

        /// <summary>
        /// Menü yazılarını oyun açılışta yalnız resmî metin arşivinden okur; ayrı paketteki menü dosyası geç kalır. Arşiv özgününden yeniden kurulur:
        /// İngilizce tablolar ile menü dosyası Türkçe olur, Türkçe harfli yazı tipi eklenir, öteki dosyalar aynen kalır. Özgünü önce saklanır.
        /// </summary>
        private static void PlaceArchive(string install, string app, State state, Dictionary<string, byte[]> tables, Dictionary<string, Dictionary<uint, Row>> memory)
        {
            string live = Path.Combine(install, "Data", Official), kept = OriginalCopy(app);
            bool ours = IsOurArchive(install, state) && File.Exists(kept);
            if (!ours)
            {
                using (var check = ArchiveFactory.Open(live))
                    if (check.Contains(@"interface\fonts_en.swf")) throw new InvalidDataException("Oyundaki metin arşivi resmî değil (başka bir yama). Steam'de oyun dosyalarının bütünlüğünü doğrulayıp yeniden dene.");
                CopyOver(live, kept);
            }
            var put = tables.ToDictionary(t => @"strings\" + t.Key, t => t.Value, StringComparer.OrdinalIgnoreCase);
            foreach (var (path, bytes) in PackFiles(install, app, memory).Where(f => f.Path.StartsWith(@"interface\", StringComparison.OrdinalIgnoreCase))) put[path] = bytes;
            foreach (var (path, bytes) in Screens(install, app)) put[path] = bytes;
            string key = Sha(Utf8.GetBytes(Signature(kept) + string.Join("|", put.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + Sha(p.Value)))));
            if (ours && key == state.ArchiveKey) { state.ArchiveSeen = Signature(live); return; }

            var all = new List<(string, byte[])>();
            using (var original = ArchiveFactory.Open(kept))
                foreach (var file in original.Files)
                    all.Add((file.VirtualPath, put.Remove(file.VirtualPath, out var turkish) ? turkish : original.ReadFile(file.VirtualPath)));
            all.AddRange(put.Select(p => (p.Key, p.Value)));
            string temp = Path.Combine(Root(app), "hazir", Official); // uzantı .ba2 kalmalı: okuyucu türü ondan seçer
            Directory.CreateDirectory(Path.GetDirectoryName(temp)!);
            try
            {
                File.WriteAllBytes(temp, Ba2Writer.Write(all));
                using (var back = ArchiveFactory.Open(temp))
                    foreach (var (path, bytes) in all)
                        if (!back.Contains(path) || !back.ReadFile(path).AsSpan().SequenceEqual(bytes)) throw new InvalidDataException($"{path}: hazırlanan arşiv geri okununca tutmadı; oyundaki dosya değişmedi.");
                if (Blocked(install) is { } why) throw new IOException(why);
                state.ArchiveSha = Sha(ReadShared(temp));
                state.ArchiveSeen = string.Empty;
                state.ArchiveKey = key;
                SaveState(app, state); // taşıma yarıda kalırsa hangi arşivin bizim olduğu özetten bilinir
                CopyOver(temp, live);
                state.ArchiveSeen = Signature(live);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        /// <summary>
        /// Mağaza ve haber ekranı: ürün adını sunucu İngilizce gönderir, tablo okunmaz; ekranın kendisi listeden Türkçesini yazar. Ekran dosyası,
        /// yapıldığı resmî dosya (yanındaki .sha) oyunda hâlâ aynıysa konur; oyun güncellenip ekran değiştiyse oyununki kalır.
        /// </summary>
        private static IEnumerable<(string Path, byte[] Bytes)> Screens(string install, string app)
        {
            string folder = Path.Combine(Root(app), "ekran"), source = Path.Combine(install, "Data", "SeventySix - Interface.ba2");
            if (!Directory.Exists(folder) || !File.Exists(source)) yield break;
            using var archive = ArchiveFactory.Open(source);
            foreach (string file in Directory.GetFiles(folder, "*.swf").Where(f => !HeldScreens.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)))
            {
                string path = @"interface\" + Path.GetFileName(file).ToLowerInvariant(), of = Path.ChangeExtension(file, ".sha");
                if (File.Exists(of) && archive.Contains(path) && Sha(archive.ReadFile(path)).Equals(File.ReadAllText(of).Trim(), StringComparison.OrdinalIgnoreCase)) yield return (path, File.ReadAllBytes(file));
            }
        }

        private static void CopyOver(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            string temp = to + ".aether_yeni";
            File.Copy(from, temp, true);
            File.Move(temp, to, true);
        }

        private static string ModBackupDir(string app) => Path.Combine(Root(app), "mod_yedek");

        /// <summary>
        /// Quick Configuration, Mods klasöründeki tabloyu her kuruluşta oyuna kopyalar. Güncel satırları eksik (eski) bir tablo "LOOKUP FAILED" ve İngilizce
        /// yazı getirir; o dosya yedeklenip bizim tam tablomuzla değiştirilir. Satırları tam olan tabloya ve modun öteki dosyalarına dokunulmaz.
        /// </summary>
        private static void SyncModTables(string install, string app, State state, Dictionary<string, byte[]> files)
        {
            string mods = Path.Combine(install, "Mods");
            if (!Directory.Exists(mods)) return;
            foreach (string path in Directory.GetFiles(mods, "*strings", SearchOption.AllDirectories))
            {
                string name = files.Keys.FirstOrDefault(n => n.Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
                if (name.Length == 0) continue;
                try
                {
                    string relative = Path.GetRelativePath(mods, path);
                    byte[] now = ReadShared(path);
                    string sha = Sha(now), ours = Sha(files[name]);
                    if (sha == ours) { state.Mods[relative] = ours; continue; }
                    if (!state.Mods.TryGetValue(relative, out var last) || last != sha)
                    {
                        var kind = StringsFileCodec.DetectKind(name);
                        var has = StringsFileCodec.Read(now, kind, Utf8).Select(e => e.Id).ToHashSet();
                        if (StringsFileCodec.Read(files[name], kind, Utf8).All(e => has.Contains(e.Id))) continue;
                        Replace(Path.Combine(ModBackupDir(app), relative), now);
                    }
                    Replace(path, files[name]);
                    state.Mods[relative] = ours;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { } // mod dosyası kullanımda ya da bozuk: olduğu gibi kalır
            }
            SaveState(app, state);
        }

        private static string? Blocked(string install)
        {
            if (ModAutoTranslator.IsProcessRunning("Fallout76")) return "Fallout 76 açık; dosyalar oyun kapanınca yazılır.";
            // Steam güncelleme indirirken ya da kurarken bayrak 4 (hazır) değildir.
            string? apps = Path.GetDirectoryName(Path.GetDirectoryName(install.TrimEnd('\\', '/')));
            string manifest = Path.Combine(apps ?? install, "appmanifest_1151340.acf");
            if (!File.Exists(manifest)) return null;
            var flags = Regex.Match(File.ReadAllText(manifest), "\"StateFlags\"\\s+\"(\\d+)\"");
            return flags.Success && flags.Groups[1].Value != "4" ? "Steam oyunu güncelliyor; bitince devam edilir." : null;
        }

        // ---- Arayüz paketi (yazı tipi + menü yazıları) ---------------------------------------------------------------

        private const string Menu = "translate_en.txt";
        public const string PackName = "AetherTR_Arayuz";
        private static readonly (string Archive, string Path)[] Fonts =
        {
            ("SeventySix - Interface_en.ba2", @"interface\fonts_en.swf"),
            ("SeventySix - Interface.ba2", @"programs\fonts_programs.swf"),
            ("SeventySix - Interface.ba2", @"programs\automatron\fonts_programs.swf"),
        };

        public static string PackPath(string app) => Path.Combine(Root(app), PackName + ".ba2");

        /// <summary>
        /// Oyunun kendi yazı tiplerine eksik Türkçe harfleri ekler (ana yazı tipi zaten tamdır; terminal, el yazısı ve daktilo eksiktir) ve menü
        /// yazılarını Türkçeleştirir. Oyuna yazmaz: çıkan .ba2 Quick Configuration'a sıradan bir mod gibi eklenir.
        /// </summary>
        public static string BuildPack(string install, string app)
        {
            lock (Gate)
            {
                byte[] pack = Ba2Writer.Write(PackFiles(install, app, LoadMemory(app)));
                Replace(PackPath(app), pack);
                return PackPath(app);
            }
        }

        private static List<(string Path, byte[] Bytes)> PackFiles(string install, string app, Dictionary<string, Dictionary<uint, Row>> memory)
        {
            var files = new List<(string, byte[])>();
            string data = Path.Combine(install, "Data");
            foreach (var group in Fonts.GroupBy(f => f.Archive).Where(g => File.Exists(Path.Combine(data, g.Key))))
            {
                using var archive = ArchiveFactory.Open(Path.Combine(data, group.Key));
                foreach (var (_, path) in group.Where(f => archive.Contains(f.Path)))
                {
                    var (bytes, report) = Fonts76.PatchTurkishGlyphs(archive.ReadFile(path));
                    if (report.WasModified && Fonts76.ValidateStructure(bytes)) files.Add((path, bytes));
                }
            }
            if (ReadMenu(install) is { } menu)
            {
                memory.TryGetValue(Menu, out var table);
                var lines = InterfaceTextCodec.Read(menu);
                var turkish = new Dictionary<int, string>();
                foreach (var line in lines.Lines)
                    if (line.Key != null && table != null && table.TryGetValue(MenuId(line.Key), out var row) && row.English == line.Value && row.Turkish.Length > 0) turkish[line.Index] = row.Turkish;
                files.Add((@"interface\" + Menu, InterfaceTextCodec.Write(lines, turkish, safe: Same)));
            }
            // Mağaza ve haber ekranı yalnız metin arşivine konunca oyun kendi arşivindekini gösterdi; ekran modları bu paketteki listeden okunur.
            files.AddRange(Screens(install, app));
            return files;
        }

        /// <summary>Kullanıcı paketi Quick Configuration'a eklediyse oyun güncellenince o kopya da yenilenir; eski menü dosyası "$ANAHTAR" gösterirdi.</summary>
        private static void RefreshPack(string install, string app, Dictionary<string, Dictionary<uint, Row>> memory)
        {
            string data = Path.Combine(install, "Data"), mods = Path.Combine(install, "Mods");
            var archives = Directory.GetFiles(data, PackName + "*.ba2");
            var folders = Directory.Exists(mods) ? Directory.GetDirectories(mods, PackName + "*") : Array.Empty<string>();
            if (archives.Length == 0 && folders.Length == 0 && !File.Exists(PackPath(app))) return;
            var files = PackFiles(install, app, memory);
            byte[] pack = Ba2Writer.Write(files);
            Replace(PackPath(app), pack);
            foreach (string archive in archives) Replace(archive, pack);
            foreach (string folder in folders)
                foreach (var (path, bytes) in files)
                    if (Directory.Exists(Path.GetDirectoryName(Path.Combine(folder, path)))) Replace(Path.Combine(folder, path), bytes);
        }

        // Menü anahtarlarında büyük küçük harf ayrıdır: "$All" ile "$ALL" iki ayrı satırdır.
        private static uint MenuId(string key) => key.Aggregate(2166136261u, (h, c) => unchecked((h ^ c) * 16777619u));

        private static byte[]? ReadMenu(string install)
        {
            string path = Path.Combine(install, "Data", "SeventySix - Interface.ba2");
            if (!File.Exists(path)) return null;
            using var archive = ArchiveFactory.Open(path);
            return archive.Contains(@"interface\" + Menu) ? archive.ReadFile(@"interface\" + Menu) : null;
        }

        private static Dictionary<string, Dictionary<uint, string>> ReadOfficial(string install, string app)
        {
            var tables = ReadArchive(OriginalPath(install, app, LoadState(app)));
            if (ReadMenu(install) is { } menu)
            {
                var rows = tables[Menu] = new();
                foreach (var line in InterfaceTextCodec.Read(menu).Lines)
                    if (line.Key != null && !string.IsNullOrWhiteSpace(line.Value)) rows[MenuId(line.Key)] = line.Value;
            }
            return tables;
        }

        private static string OfficialSignature(string install) =>
            string.Join(";", new[] { Official, "SeventySix - Interface.ba2", "SeventySix - Interface_en.ba2" }.Select(f => Signature(Path.Combine(install, "Data", f))));

        // ---- Yeni satırları çevirme --------------------------------------------------------------------------------

        /// <summary>Bekleyen satırlardan en çok <paramref name="max"/> tanesini çevirip hafızaya alır; dosya yazmaz. Dönen: çevrilen satır sayısı.</summary>
        public static async Task<int> TranslateWaitingAsync(string install, string app, IOnlineTranslator translator, int max, TurkishGlossary? glossary = null, CancellationToken ct = default)
        {
            var waiting = (await Task.Run(() => Compose(install, app), ct)).Report.Waiting.OrderBy(t => t.Length).Take(max).ToList();
            if (waiting.Count == 0 || !await translator.CheckInternetAsync(ct)) return 0;
            var done = new Dictionary<string, string>(StringComparer.Ordinal);
            var common = await Task.Run(() => CommonWords(ReadOfficial(install, app).Values.SelectMany(t => t.Values)), ct);
            foreach (string name in waiting.Where(t => IsName(t, common))) done[name] = name;
            waiting.RemoveAll(done.ContainsKey);
            int names = done.Count;
            foreach (var part in waiting.Chunk(200))
            {
                ct.ThrowIfCancellationRequested();
                // Kısa satır bütün hâlinde çevrilir; etiketler, {1} alanları ve yaratık adları yerlerini tutan işaretle gider, geri konur.
                // Uzun ya da işareti kaybolan satır, etiketleri dışarıda bırakılarak parça parça çevrilir.
                var whole = part.Where(t => !t.Contains('\n') && t.Length < 400).ToList();
                var masks = whole.Select(t => TagProtector.Mask(t, Kept)).ToList();
                if (whole.Count > 0)
                {
                    var answer = await translator.TranslateBatchAsync(masks.Select(m => m.MaskedText).ToList(), ct);
                    if (answer.Count == whole.Count)
                        for (int i = 0; i < whole.Count; i++)
                        {
                            string back = TagProtector.Restore(answer[i], masks[i].Tokens).Trim();
                            if (TagProtector.ValidateTagParity(whole[i], back) && Kept.Preserved(whole[i], back)) done[whole[i]] = back;
                        }
                }
                foreach (string text in part.Where(t => !done.ContainsKey(t)))
                    if (await SegmentedTranslator.TranslateAsync(text, translator, Kept, ct) is { } t) done[text] = t;
            }
            // Çoğu aynen döndüyse çeviri hizmeti yanıt vermiyordur; "denendi" diye işaretlenmez.
            if (done.Count(d => d.Value != d.Key) * 2 < done.Count - names) return 0;
            int count = 0;
            await Task.Run(() =>
            {
                lock (Gate)
                {
                    var memory = LoadMemory(app);
                    foreach (var (name, rows) in ReadOfficial(install, app))
                    {
                        if (!memory.TryGetValue(name, out var table)) memory[name] = table = new();
                        foreach (var (id, english) in rows)
                        {
                            if (!done.TryGetValue(english, out var text) || table.TryGetValue(id, out var old) && old.English == english) continue;
                            string? safe = text == english ? null : Clean(english, Capitals(english, glossary == null ? text : glossary.ApplyPostTranslationConsistency(english, text, GameFamily.Fallout76)));
                            if (safe != null && !Kept.Preserved(english, safe)) safe = null;
                            if (safe != null && safe != english) count++;
                            table[id] = new Row { English = english, Turkish = safe ?? string.Empty };
                        }
                    }
                    SaveMemory(app, memory);
                }
            }, ct);
            return count;
        }

        /// <summary>Oyunun kendi metinlerinde küçük harfle de geçen, yani özel ad olmayan sözcükler.</summary>
        internal static HashSet<string> CommonWords(IEnumerable<string> texts)
        {
            Dictionary<string, int> count = new(StringComparer.Ordinal), caps = new(StringComparer.Ordinal);
            foreach (string t in texts)
                {
                    foreach (Match m in LowerWord.Matches(t)) count[m.Value] = count.GetValueOrDefault(m.Value) + 1;
                    foreach (Match m in MidCapital.Matches(t)) { string w = m.Groups[1].Value.ToLowerInvariant(); caps[w] = caps.GetValueOrDefault(w) + 1; }
                }
            // Cümle içinde çoğunlukla büyük harfle geçen sözcük addır (Rose, Grace, Frank).
            return count.Where(c => c.Value >= 2 && c.Value * 5 >= caps.GetValueOrDefault(c.Key)).Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
        }
        private static readonly Regex LowerWord = new(@"(?<![\p{L}'’\-_$.])[a-z]{3,}(?![\p{L}_])", RegexOptions.Compiled);
        private static readonly Regex MidCapital = new(@"(?<=[a-z,] )([A-Z][a-z]{2,})(?![\p{L}_])", RegexOptions.Compiled);
        private static readonly Regex Word = new(@"\p{L}[\p{L}'’]*", RegexOptions.Compiled);
        private static readonly HashSet<string> SmallWords = new(StringComparer.OrdinalIgnoreCase) { "the", "and", "for", "with", "from", "of", "a", "an", "in", "on", "to", "at", "by", "or" };

        /// <summary>
        /// Kişi, yer ve marka adı ya da kısaltma: çeviri motoru "Mary"yi Meryem, "Rob"u Soymak yapıyor. Kısa satırda sözcüklerin hiçbiri oyunda
        /// olağan sözcük olarak geçmiyorsa ya da son sözcük geçmiyorsa satır özgün kalır; kararsız kalınan ad çevrilmez.
        /// </summary>
        internal static bool IsName(string english, HashSet<string> common)
        {
            var words = Word.Matches(english).Select(m => m.Value).Where(w => !SmallWords.Contains(w)).ToList();
            if (words.Count == 0) return true;
            if (words.Count > 3 || Regex.IsMatch(english, "[<%\n]")) return false;
            bool Known(string w)
            {
                w = w.ToLowerInvariant();
                if (w.Length <= 3) return false;
                if (common.Contains(w)) return true;
                // Çekimli biçim: toolboxes, paralyzing, untangled
                foreach (string end in new[] { "s", "es", "ed", "ing", "er", "ers" })
                    if (w.Length - end.Length >= 4 && w.EndsWith(end, StringComparison.Ordinal) && (common.Contains(w[..^end.Length]) || common.Contains(w[..^end.Length] + "e"))) return true;
                return false;
            }
            if (words.Any(w => char.IsLower(w[0])) && words.Count > 1) return false;
            return words.Count switch { 1 => !Known(words[0]), 2 => !Known(words[1]) || Regex.IsMatch(english, @"^\p{Lu}\p{L}+, \p{Lu}"), _ => !words.Skip(1).Any(Known) };
        }

        /// <summary>Başlık ve düğme yazılarında büyük harf düzeni İngilizcesine uyar ("Combat Knife" → "Savaş Bıçağı").</summary>
        internal static string Capitals(string english, string turkish)
        {
            if (turkish.Length == 0 || english.Length > 80 || Regex.IsMatch(english, @"[<%\n\[{]")) return turkish;
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            var words = Word.Matches(english).Select(m => m.Value).ToList();
            if (words.Count == 0) return turkish;
            if (words.Any(w => w.Length > 2) && english.ToUpperInvariant() == english) return turkish.ToUpper(tr);
            bool title = words.Where(w => w.Length > 3).All(w => char.IsUpper(w[0])) && char.IsUpper(words[0][0]);
            if (!title) return char.IsUpper(english[0]) ? char.ToUpper(turkish[0], tr) + turkish[1..] : turkish;
            bool first = true;
            return Regex.Replace(turkish, @"(?<![\p{L}'’])\p{L}[\p{L}'’]*", m =>
            {
                string w = m.Value;
                bool small = !first && w is "ve" or "ile" or "için" or "veya" or "ya" or "da" or "de" or "mi" or "mı" or "mu" or "mü";
                first = false;
                return small ? w : char.ToUpper(w[0], tr) + w[1..];
            });
        }

        // Yaratık adları özgün kalır; çeviri motoru bozarsa satır İngilizce bırakılır.
        private static readonly ProtectedNameSet Kept = new(new[] { "Deathclaw", "Mothman", "Wendigo", "Sheepsquatch", "Grafton Monster", "Snallygaster", "Mirelurk", "Yao Guai", "Scorchbeast", "Jersey Devil", "Blue Devil", "Ogua", "Brahmin", "Flatwoods", "Fog Crawler", "Gulper", "Radstag", "Radtoad", "Megasloth", "Liberator", "Protectron", "Assaultron", "Sentry Bot", "Mr. Handy", "Mister Gutsy", "Brahmins", "Deathclaws", "Mirelurks", "Liberators", "Protectrons", "Assaultrons", "Radstags", "Radtoads", "Gulpers", "Scorchbeasts", "Megasloths", "Wendigos", "Sentry Bots", "C.A.M.P.", "C.A.M.P.s", "S.C.O.R.E.", "V.A.T.S.", "S.P.E.C.I.A.L." });

        // ---- Satır denetimi ----------------------------------------------------------------------------------------

        private static readonly Regex Engine = new(@"%[\d.]*[sdfiu](?!\p{L})|<(?:Alias|Global|Token|Variable|Relationship|BaseName|\d+\.)[^<>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Amount = new(@"<\+?(mag|dur|area)\b[^<>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Special = new(@"S\.P\.E\.C\.I\.A\.L\.?|(?<!\p{Lu}{2} )\bSPECIAL\b(?! \p{Lu}{2})", RegexOptions.Compiled);
        private static readonly Regex AnyTag = new(@"<[^<>\n]{1,80}>", RegexOptions.Compiled);

        /// <summary>
        /// Oyunun doldurduğu alanları (%.0f, &lt;Alias=…&gt;, &lt;mag&gt;) İngilizcesiyle karşılaştırır, çeviri motorunun bozduğunu onarır.
        /// Onarılamıyorsa null: o satır İngilizce kalır, yarım ya da yanlış yazı gösterilmez.
        /// </summary>
        public static string? Clean(string english, string turkish)
        {
            if (string.IsNullOrWhiteSpace(turkish)) return english.Trim().Length == 0 ? english : null;
            if (turkish.Contains('\uFFFD')) return null;
            string t = turkish.Replace("i\u0307", "i").Replace("I\u0307", "İ").Replace("\u200B", string.Empty).Replace('Ģ', 'Ğ');
            if (!english.Contains('\u0307')) t = t.Replace("\u0307", string.Empty);
            if (!Same(english, t))
            {
                t = Regex.Replace(t, @"<\s*(Alias|Token|Variable|Global)([^<>]*?)\s*>", m => "<" + m.Groups[1].Value + Regex.Replace(m.Groups[2].Value, @"\s*=\s*", "=") + ">");
                t = Regex.Replace(t, @"<\s*Değişken\s*=\s*", "<Variable=");
                t = Regex.Replace(t, @"(?<=>)(?=(?:Alias|Token|Variable)=[^<>]*>)", "<");
                if (english.Contains("%.0f")) t = Regex.Replace(t, @"(?<![%.\d])0f\b", "%.0f");
                var want = Fields(english);
                var have = Fields(t);
                var lost = want.Where(f => f.StartsWith('<')).ToList();
                foreach (string f in have) lost.Remove(f);
                var source = AnyTag.Matches(english).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var odd = AnyTag.Matches(t).Select(m => m.Value).Where(v => !source.Contains(v)).ToList();
                if (lost.Count > 0 && lost.Count == odd.Count)
                    for (int i = 0; i < lost.Count; i++)
                    {
                        int at = t.IndexOf(odd[i], StringComparison.Ordinal);
                        t = t[..at] + lost[i] + t[(at + odd[i].Length)..];
                    }
                if (!Same(english, t)) return null;
            }
            // S.P.E.C.I.A.L. adı özgün kalır; "SPECIAL NOTES" gibi tümü büyük başlık bu ad değildir.
            if (Special.Match(english) is { Success: true } special && !Regex.IsMatch(t, @"S\.P\.E\.C\.I\.A\.L|SPECIAL"))
                t = Regex.Replace(t, @"(?<!\p{L})ÖZEL('?)(\p{L}*)", m => m.Groups[2].Length == 0 ? special.Value : special.Value + "'" + m.Groups[2].Value.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")));
            return Markup(english, t) is { } whole && SameKeys(english, whole = Keys(english, whole)) ? Terms(english, whole) : null;
        }

        private static readonly Regex Html = new(@"<\s*(/?)\s*(font|p|b|i|u|br|img|li|ul|div|span|a)\b[^<>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// Yazı biçimi etiketleri İngilizcesindeki hâliyle geri konur: çeviri motoru "align='right'" sözünü bile çevirip notu bozabiliyor.
        /// Etiketlerin sırası tutmuyorsa yalnız bozuk etiket taşıyan satır reddedilir.
        /// </summary>
        private static string? Markup(string english, string turkish)
        {
            var a = Html.Matches(english);
            var b = Html.Matches(turkish);
            if (a.Count == 0 && b.Count == 0) return turkish;
            static string Name(Match m) => m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant();
            if (a.Select(Name).SequenceEqual(b.Select(Name)))
            {
                int i = 0;
                return Html.Replace(turkish, _ => a[i++].Value);
            }
            var known = a.Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return b.All(m => known.Contains(m.Value)) ? turkish : null;
        }

        private static readonly Regex Bracket = new(@"\[[^\[\]\r\n]{1,30}\]", RegexOptions.Compiled);

        /// <summary>Çevrilmiş tuş adını ("[Atla]") oyunun tanıdığı ada ("[Jump]") döndürür.</summary>
        private static string Keys(string english, string turkish)
        {
            if (!Key.IsMatch(english)) return turkish;
            var lost = Bracket.Matches(english).Select(m => m.Value).ToList();
            var odd = Bracket.Matches(turkish).Select(m => m.Value).Where(b => !lost.Remove(b)).ToList();
            if (lost.Count != odd.Count) return turkish;
            for (int i = 0; i < odd.Count; i++)
            {
                int at = turkish.IndexOf(odd[i], StringComparison.Ordinal);
                turkish = turkish[..at] + lost[i] + turkish[(at + odd[i].Length)..];
            }
            return turkish;
        }

        private static readonly Regex Key = new(@"(?i:\b(?:press|pressing|hold|holding|tap|tapping|use|using|release|with|or|and) )\[([A-Z]\w*)\]", RegexOptions.Compiled);
        private static readonly Regex Percent = new(@"(?<![\d.])(\d+(?:\.\d+)?)%", RegexOptions.Compiled);

        /// <summary>Oyunun tuş resmine çevirdiği [PrimaryAttack] gibi adlar ve yüzde değerleri çeviride aynen bulunmalı (eski çeviri eski değeri gösterirdi).</summary>
        private static bool SameKeys(string english, string turkish) =>
            Key.Matches(english).All(m => turkish.Contains("[" + m.Groups[1].Value + "]", StringComparison.Ordinal))
            && Percent.Matches(english).All(m => Regex.IsMatch(turkish, $@"(?<![\d.,]){Regex.Escape(m.Groups[1].Value).Replace(@"\.", "[.,]")}(?!\d)"));

        /// <summary>Topluluk yamasının yazım yanlışı (Sığnak) ve özgün kalması gereken yaratık adları.</summary>
        private static string Terms(string english, string t)
        {
            t = t.Replace("ığnak", "ığınak").Replace("ığnağ", "ığınağ").Replace("IĞNAK", "IĞINAK").Replace("IĞNAĞ", "IĞINAĞ");
            if (!english.Contains("F76", StringComparison.Ordinal)) t = t.Replace(" (F76)", string.Empty);
            if (english.Contains("Mothman", StringComparison.OrdinalIgnoreCase)) t = Regex.Replace(Creature(t, "Güveadam", "Mothman", "matmen"), @"(Mothman(?:'\p{L}+)?) m[ıu](?!\p{L})", "$1 mi");
            if (english.Contains("Scorchbeast", StringComparison.OrdinalIgnoreCase)) t = Creature(t, "Kavurucu Canavar", "Scorchbeast", "skorçbist");
            return t;
        }

        private static string Creature(string text, string wrong, string name, string spoken) =>
            Regex.Replace(text, $@"{wrong}('?)([a-zçğıöşü]*)", m =>
                m.Groups[2].Length == 0 ? name : name + "'" + (NameSuffixFixer.Harmonise(spoken, m.Groups[2].Value) ?? m.Groups[2].Value), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static List<string> Fields(string s) => Engine.Matches(s).Select(m => m.Value.Replace("%0.", "%.")).ToList();

        private static bool Same(string english, string turkish)
        {
            var a = Fields(english).Select(f => f.ToLowerInvariant()).ToList();
            var b = Fields(turkish).Select(f => f.ToLowerInvariant()).ToList();
            if (!Placeholder.Matches(english).Select(m => m.Value).OrderBy(f => f, StringComparer.Ordinal).SequenceEqual(Placeholder.Matches(turkish).Select(m => m.Value).OrderBy(f => f, StringComparer.Ordinal))) return false;
            // Sırayla doldurulan % alanlarının sırası da aynı olmalı; adıyla doldurulanların yeri değişebilir.
            if (!a.Where(f => f[0] == '%').SequenceEqual(b.Where(f => f[0] == '%'))) return false;
            if (!a.Where(f => f[0] == '<').OrderBy(f => f, StringComparer.Ordinal).SequenceEqual(b.Where(f => f[0] == '<').OrderBy(f => f, StringComparer.Ordinal))) return false;
            var amounts = Amount.Matches(turkish).Select(m => m.Groups[1].Value.ToLowerInvariant()).ToHashSet();
            return Amount.Matches(english).Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct().All(amounts.Contains);
        }

        private static readonly Regex Internal = new(@"_|TEMPLATE|DEBUG|\bTEST|^\S*[a-z][A-Z]\S*$|\b(?:Script|Magic|Invisible) ?Effect\b|\b[Ee]ffect$|\bGeo$|\bDNU\b|DO NOT USE|^zzz|^\W*$", RegexOptions.Compiled);
        /// <summary>Çevrilecek harfi olan ve geliştiricinin iç adı olmayan satır.</summary>
        internal static bool IsVisible(string english) => Regex.IsMatch(english, "[A-Za-z]{2}") && !Internal.IsMatch(english) && Regex.IsMatch(english, "[a-z]{2}|[A-Z]{3}");

        /// <summary>Aynı İngilizcenin başka satırdaki Türkçesi ve elle yazılmış karşılıklar boş kalan satırlara da konur.</summary>
        private static void Spread(Dictionary<string, Dictionary<uint, string>> official, Dictionary<string, Dictionary<uint, Row>> memory, Func<string, string?>? known)
        {
            var byText = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
            foreach (var row in memory.Values.SelectMany(t => t.Values))
            {
                if (row.Turkish.Length == 0 || row.English.Length > 200) continue;
                if (!byText.TryGetValue(row.English, out var votes)) byText[row.English] = votes = new(StringComparer.Ordinal);
                votes[row.Turkish] = votes.GetValueOrDefault(row.Turkish) + 1;
            }
            foreach (var (name, rows) in official)
            {
                if (!memory.TryGetValue(name, out var table)) memory[name] = table = new();
                foreach (var (id, english) in rows)
                {
                    if ((name == Menu ? MenuHand(english) : null) is { } hand || Hand.Value.TryGetValue(english, out hand)) { table[id] = new Row { English = english, Turkish = name == Menu ? MenuTerms.Unify(hand) : hand }; continue; }
                    if (table.TryGetValue(id, out var row) && row.English == english)
                    {
                        if (row.Turkish.Length == 0) continue;
                        string same = name == Menu ? MenuTerms.Unify(row.Turkish) : Spelled(english, ItemTerms.Fix(english, row.Turkish));
                        if (same != row.Turkish && (name == Menu || Same(english, same) && SameKeys(english, same))) table[id] = new Row { English = english, Turkish = same };
                        continue;
                    }
                    if (!IsVisible(english)) continue;
                    string? text = byText.TryGetValue(english, out var votes) ? votes.MaxBy(v => v.Value).Key : known?.Invoke(english);
                    if (text != null && text != english && Clean(english, text) is { } safe) table[id] = new Row { English = english, Turkish = name == Menu ? safe : Spelled(english, ItemTerms.Fix(english, safe)) };
                }
            }
        }

        /// <summary>Türkçe yazım kuralları: ek uyumu, bitişik/ayrı yazım, noktalama ve cümle başı. Oyunun dolduracağı alanlar bozulacaksa eski hâli kalır.</summary>
        internal static string Spelled(string english, string turkish)
        {
            string fixedText = TurkishProofreader.KeepTitle(turkish, TurkishProofreader.Sentences(TurkishProofreader.Fix(SpellingFixer.Fix(NameSuffixFixer.Fix(turkish), english), english), english));
            return fixedText == turkish || Same(english, fixedText) && SameKeys(english, fixedText) ? fixedText : turkish;
        }

        /// <summary>Yamada bozuk ya da eski kalmış satırların elle yazılmış Türkçesi: "İngilizce⇥Türkçe", satır sonu \r\n.</summary>
        private static readonly Lazy<Dictionary<string, string>> Hand = new(() =>
        {
            var map = ReadHand("fallout76_magaza_tr.txt", '\t', StringComparer.Ordinal);
            foreach (var (english, turkish) in ReadHand("fallout76_tr.txt", '\t', StringComparer.Ordinal)) map[english] = turkish;
            return map;
        });

        /// <summary>Menü yazılarının elle yazılmış Türkçesi: "İngilizce=Türkçe". Büyük küçük harf ayrımı yok.</summary>
        internal static readonly Lazy<Dictionary<string, string>> MenuLines = new(() => ReadHand("fallout76_menu_tr.txt", '=', StringComparer.OrdinalIgnoreCase));
        private static readonly Regex Placeholder = new(@"\{[^{}]*\}", RegexOptions.Compiled);
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>Elle yazılmış karşılık; harf düzeni oyundaki satıra uyar: büyükse büyük, küçükse Baş Harfleri Büyük.</summary>
        internal static string? MenuHand(string english)
        {
            if (!MenuLines.Value.TryGetValue(english, out var text)) return null;
            static bool Upper(string s) { s = Placeholder.Replace(s, ""); return s.Any(char.IsLetter) && !s.Any(char.IsLower); }
            bool up = Upper(english);
            if (up == Upper(text)) return text;
            string cased = up ? text.ToUpper(Tr) : Tr.TextInfo.ToTitleCase(text.ToLower(Tr));
            var kept = new Queue<string>(Placeholder.Matches(text).Select(m => m.Value));
            return Placeholder.Replace(cased, _ => kept.Dequeue());
        }

        private static Dictionary<string, string> ReadHand(string file, char split, StringComparer comparer)
        {
            var map = new Dictionary<string, string>(comparer);
            using var s = typeof(OnlineTurkish).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources." + file);
            if (s == null) return map;
            using var r = new StreamReader(s, Utf8);
            while (r.ReadLine() is { } line)
            {
                int tab = line.IndexOf('\t') is > 0 and var at ? at : line.IndexOf(split);
                if (tab <= 0 || line[0] == '#') continue;
                map[Unescape(line[..tab])] = Unescape(line[(tab + 1)..]);
            }
            return map;
        }
        private static string Unescape(string s) => s.Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");
        internal static IReadOnlyDictionary<string, string> HandWritten => Hand.Value;

        /// <summary>Programdaki elle yazılmış karşılıkların özeti: program güncellenince düzelen satırlar oyuna kendiliğinden ulaşır.</summary>
        private static readonly Lazy<string> WordsKey = new(() => Sha(Utf8.GetBytes(string.Join("\n", Hand.Value.Concat(MenuLines.Value).Select(p => p.Key + "\t" + p.Value)))));

        // ---- Dosyalar ----------------------------------------------------------------------------------------------

        private static Dictionary<uint, string> Parse(string name, byte[] bytes)
        {
            var map = new Dictionary<uint, string>();
            foreach (var e in StringsFileCodec.Read(bytes, StringsFileCodec.DetectKind(name), Utf8)) map[e.Id] = e.Text;
            return map;
        }

        private static Dictionary<string, Dictionary<uint, string>> ReadArchive(string path)
        {
            var result = new Dictionary<string, Dictionary<uint, string>>(StringComparer.OrdinalIgnoreCase);
            using var archive = ArchiveFactory.Open(path);
            foreach (var f in archive.Files.ToList())
            {
                string name = Path.GetFileName(f.VirtualPath.Replace('\\', '/')).ToLowerInvariant();
                if (Regex.IsMatch(name, @"_en\.(dl|il)?strings$")) result[name] = Parse(name, archive.ReadFile(f.VirtualPath));
            }
            return result;
        }

        private static byte[] ReadShared(string path)
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        private static string Signature(string path) => new FileInfo(path) is { Exists: true } f ? $"{f.Length}|{f.LastWriteTimeUtc.Ticks}" : "yok";

        private static State LoadState(string app)
        {
            try { return File.Exists(StatePath(app)) ? JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath(app))) ?? new() : new(); }
            catch (JsonException) { return new(); }
        }

        private static void SaveState(string app, State state) => Replace(StatePath(app), JsonSerializer.SerializeToUtf8Bytes(state));

        private static Dictionary<string, Dictionary<uint, Row>> LoadMemory(string app)
        {
            var memory = new Dictionary<string, Dictionary<uint, Row>>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(MemoryPath(app))) return memory;
            using var r = new BinaryReader(new BufferedStream(new GZipStream(File.OpenRead(MemoryPath(app)), CompressionMode.Decompress), 1 << 16), Utf8);
            for (int tables = r.ReadInt32(); tables > 0; tables--)
            {
                var table = memory[r.ReadString()] = new();
                for (int n = r.ReadInt32(); n > 0; n--) table[r.ReadUInt32()] = new Row { English = r.ReadString(), Turkish = r.ReadString() };
            }
            return memory;
        }

        private static void SaveMemory(string app, Dictionary<string, Dictionary<uint, Row>> memory)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(new BufferedStream(new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true), 1 << 16), Utf8))
            {
                w.Write(memory.Count);
                foreach (var (name, table) in memory)
                {
                    w.Write(name); w.Write(table.Count);
                    foreach (var (id, row) in table) { w.Write(id); w.Write(row.English); w.Write(row.Turkish); }
                }
            }
            Replace(MemoryPath(app), ms.ToArray());
        }

        private static void Replace(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path + ".yeni", bytes);
            File.Move(path + ".yeni", path, true);
        }
    }
}
