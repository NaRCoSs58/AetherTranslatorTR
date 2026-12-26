using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>
    /// Fallout 76 modları: Quick Configuration'ın listesinden okunur. Yazısı olan yardımcı modlar çevrilir;
    /// hile modlarına ve oyunun kendi metin tablosuna dokunulmaz.
    /// </summary>
    public static class OnlineMods
    {
        public const string Manager = "Quick Configuration";

        private static readonly Regex CheatName = new(
            @"unknowncheats|cheat(?!.?sheet)|no.?clip|god.?mode|aim.?bot|wall.?hack|\besp\b|faster.?(fire|reload)|fast.?plasma|instant.?(reload|power|kill|pick|craft)|quick.?reload|no.?stagger|no.?spin.?up|infinite|unlimited|more.?loot|vats.?chance|\b999|doors.?b.?gone",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        // Kısaltmalar yalnız bu yazılışla sayılır: "ESP" görünür işaret, "FFR" hızlı ateş, "OPGuns" aşırı güçlü silah.
        private static readonly Regex CheatMark = new(@"ESP$|FFR|\bOP(?=[A-Z][a-z])", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex MenuFile = new(@"_(en|english)\.txt$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex TableFile = new(@"_(en|english)\.(strings|dlstrings|ilstrings)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static string ProfileFile(string? localAppData) =>
            Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fallout 76 Quick Configuration", "profiles.xml");

        public static bool HasQuickConfiguration(string install, string? localAppData = null) =>
            File.Exists(ProfileFile(localAppData)) || File.Exists(Path.Combine(install, "Mods", "managed.xml"));

        /// <summary>Quick Configuration'ın kendi listesi (managed.xml); yalnız okunur.</summary>
        public static List<ManagedMod> Discover(string install, bool includeDisabled, string? localAppData = null)
        {
            var mods = new List<ManagedMod>();
            string root = Path.Combine(ModsPath(install, localAppData), "Mods"), list = Path.Combine(root, "managed.xml");
            if (Load(list) is not { } xml) return mods;
            foreach (var m in xml.Descendants("Mod"))
            {
                string folder = m.Element("Folder")?.Value.Trim() ?? "";
                if (folder.Length == 0 || folder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                string dir = Path.Combine(root, folder);
                bool on = string.Equals(m.Descendants("Pending").FirstOrDefault()?.Attribute("isEnabled")?.Value, "true", StringComparison.OrdinalIgnoreCase);
                if (!on && !includeDisabled || !Directory.Exists(dir)) continue;
                mods.Add(new ManagedMod { Manager = Manager, Name = m.Element("Title")?.Value.Trim() is { Length: > 0 } t ? t : folder, Directory = dir, Enabled = on });
            }
            return mods;
        }

        private static string ModsPath(string install, string? localAppData) => Load(ProfileFile(localAppData))?.Descendants("Game")
            .Where(g => (g.Element("InstallationPath")?.Value.Trim().TrimEnd('\\') ?? "").Equals(install.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            .Select(g => g.Element("ModsPath")?.Value.Trim()).FirstOrDefault(p => !string.IsNullOrEmpty(p) && Directory.Exists(p)) ?? install;

        private static XDocument? Load(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return XDocument.Load(stream);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException) { return null; }
        }

        /// <summary>Oyunda haksız üstünlük veren mod: adı, değer tabloları ya da makro dosyası gösterir.</summary>
        public static bool IsCheat(string name, string directory)
        {
            string plain = name.Replace('_', ' ').Replace("%20", " ");
            if (CheatName.IsMatch(plain) || CheatMark.IsMatch(plain)) return true;
            return Files(directory).Any(f =>
                f.EndsWith(".ahk", StringComparison.OrdinalIgnoreCase) || f.EndsWith("actorresponse.txt", StringComparison.OrdinalIgnoreCase) ||
                f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && f.Contains(@"\curvetables\", StringComparison.OrdinalIgnoreCase));
        }

        private static IEnumerable<string> Files(string directory)
        {
            try { return Directory.Exists(directory) ? Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).ToList() : Array.Empty<string>(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
        }

        private static bool IsGameTable(string path) => TableFile.IsMatch(path) &&
            (Path.GetFileName(path).StartsWith("seventysix", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).StartsWith("nw_", StringComparison.OrdinalIgnoreCase));

        private static bool IsText(string path) => (MenuFile.IsMatch(path) || TableFile.IsMatch(path)) && !IsGameTable(path);

        // Tuş adları, biçim etiketleri ve değişkenler ([E], <font …>, {0}) yazı sayılmaz.
        private static readonly Regex Code = new(@"\[[^\]]*\]|<[^>]*>|\{[^}]*\}|%\w", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static bool NeedsTurkish(string? text) => !string.IsNullOrWhiteSpace(text) && text[0] != '$' && Code.Replace(text, "").Count(char.IsLetter) > 1 &&
            text.IndexOfAny("çğışÇĞİŞ".ToCharArray()) < 0 && !TurkishTextHeuristics.LooksTurkish(text);

        /// <summary>Bir metin dosyasının satırları; dosya beklenen biçimde değilse boş.</summary>
        private static List<string> Lines(string path, byte[] bytes)
        {
            try
            {
                return MenuFile.IsMatch(path)
                    ? InterfaceTextCodec.Read(bytes).Lines.Where(l => l.Key != null).Select(l => l.Value ?? "").ToList()
                    : StringsFileCodec.Read(bytes, StringsFileCodec.DetectKind(path), Encoding.UTF8).Select(e => e.Text).ToList();
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException or IndexOutOfRangeException) { return new(); }
        }

        /// <summary>Moddaki çevrilebilir dosyalar: klasörde açık duranlar ve düz BA2 paketinin içindekiler.</summary>
        private static List<(string? Archive, string Path, byte[] Bytes)> Texts(string directory)
        {
            var found = new List<(string?, string, byte[])>();
            foreach (string f in Files(directory))
            {
                try
                {
                    if (IsText(f)) found.Add((null, f, File.ReadAllBytes(f)));
                    else if (IsPlainArchive(f))
                    {
                        using var archive = ArchiveFactory.Open(f);
                        foreach (var e in archive.Files.Where(e => IsText(e.VirtualPath))) found.Add((f, e.VirtualPath, archive.ReadFile(e.VirtualPath)));
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException) { }
            }
            return found;
        }

        private static bool IsPlainArchive(string file)
        {
            if (!file.EndsWith(".ba2", StringComparison.OrdinalIgnoreCase)) return false;
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[12];
            return stream.Read(head, 0, 12) == 12 && Encoding.ASCII.GetString(head, 0, 4) == "BTDX" && Encoding.ASCII.GetString(head, 8, 4) == "GNRL";
        }

        public static ModTranslationDecision Decide(string name, string directory)
        {
            static ModTranslationDecision Skip(string verdict, string reason, ModTextLanguage language = ModTextLanguage.NoText, int lines = 0) =>
                new() { Verdict = verdict, Reason = reason, Language = language, TextLines = lines };

            if (IsCheat(name, directory)) return Skip("HİLE — ÇEVRİLMEZ", "Hile modu; çevrilmez ve dosyalarına dokunulmaz.", ModTextLanguage.Unknown);
            var lines = Texts(directory).SelectMany(t => Lines(t.Path, t.Bytes)).Where(l => l.Any(char.IsLetter)).ToList();
            int english = lines.Count(NeedsTurkish);
            if (english > 0) return new() { ShouldTranslate = true, Verdict = "ÇEVRİLECEK", Language = ModTextLanguage.English, TextLines = english, Reason = $"Yardımcı mod; {english} İngilizce satırı Türkçeye çevrilir." };
            if (lines.Count > 0) return Skip("ZATEN TÜRKÇE", $"Yazıları zaten Türkçe ({lines.Count} satır).", ModTextLanguage.Turkish, lines.Count);
            var files = Files(directory).ToList();
            if (files.Any(IsGameTable)) return Skip("OYUN METNİ", "Oyunun kendi metin tablosunu değiştirir; Türkçesi oyun çevirisine aittir.", ModTextLanguage.Unknown);
            if (files.Any(f => f.EndsWith(".swf", StringComparison.OrdinalIgnoreCase)))
                return Skip("AYRI YAZISI YOK", "Yalnız oyunun menü ekranını değiştirir; çevrilecek yazı dosyası yok.");
            return Skip("YAZI YOK", files.Count == 0 ? "Mod klasöründe dosya yok." : "Yalnız model, doku ya da hareket dosyası var; oyunda görünen yazı yok.");
        }

        /// <summary>Çevrilmiş dosyaları çalışma klasörüne hazırlar; modun kendi dosyasına burada yazılmaz.</summary>
        public static async Task<(List<ModInPlaceTarget> Targets, int Lines)> PrepareAsync(ManagedMod mod, string work, TurkishGlossary glossary,
            Func<IReadOnlyList<string>, Task<List<string>>> translate, CancellationToken ct = default)
        {
            var targets = new List<ModInPlaceTarget>();
            if (IsCheat(mod.Name, mod.Directory)) return (targets, 0);
            var texts = Texts(mod.Directory);
            var turkish = new Dictionary<string, string>(StringComparer.Ordinal);
            var waiting = new List<string>();
            foreach (string line in texts.SelectMany(t => Lines(t.Path, t.Bytes)).Where(NeedsTurkish).Distinct(StringComparer.Ordinal))
                if (glossary.TryExactMatch(line, out string known)) turkish[line] = known; else waiting.Add(line);
            foreach (var part in waiting.Chunk(40))
            {
                ct.ThrowIfCancellationRequested();
                var answers = await translate(part).ConfigureAwait(false);
                for (int i = 0; i < part.Length && i < answers.Count; i++)
                    if (TranslationQualityGuard.Evaluate(part[i], answers[i], glossary, GameFamily.Fallout76, out string clean) != QualityVerdict.NeedsRetranslation && clean != part[i])
                        turkish[part[i]] = clean;
            }
            if (turkish.Count == 0) return (targets, 0);

            Directory.CreateDirectory(work);
            int written = 0;
            var changed = texts.Select(t => (t.Archive, t.Path, Bytes: Apply(t.Path, t.Bytes, turkish, ref written))).ToList();
            string Out(string path) => Path.Combine(work, $"{targets.Count:D3}_{Path.GetFileName(path)}");
            foreach (var t in changed.Where(t => t.Archive == null))
            {
                string output = Out(t.Path);
                File.WriteAllBytes(output, t.Bytes);
                targets.Add(new ModInPlaceTarget { OutputFile = output, TargetPath = t.Path, IsPluginText = MenuFile.IsMatch(t.Path) });
            }
            foreach (var pack in changed.Where(t => t.Archive != null).GroupBy(t => t.Archive!))
            {
                var renewed = pack.ToDictionary(t => t.Path, t => t.Bytes, StringComparer.OrdinalIgnoreCase);
                string output = Out(pack.Key);
                using (var archive = ArchiveFactory.Open(pack.Key))
                    File.WriteAllBytes(output, Ba2Writer.Write(archive.Files.Select(e => (e.VirtualPath, renewed.TryGetValue(e.VirtualPath, out var b) ? b : archive.ReadFile(e.VirtualPath))).ToList()));
                if (SamePack(pack.Key, output, renewed)) targets.Add(new ModInPlaceTarget { OutputFile = output, TargetPath = pack.Key });
            }
            return (targets, written);
        }

        private static byte[] Apply(string path, byte[] bytes, Dictionary<string, string> turkish, ref int written)
        {
            int count = 0;
            byte[] result = bytes;
            if (MenuFile.IsMatch(path))
            {
                if (Lines(path, bytes).Count == 0) return bytes;
                var doc = InterfaceTextCodec.Read(bytes);
                var map = doc.Lines.Where(l => l.Key != null && turkish.ContainsKey(l.Value ?? "")).ToDictionary(l => l.Index, l => turkish[l.Value!]);
                count = map.Count;
                if (count > 0) result = InterfaceTextCodec.Write(doc, map);
            }
            else if (Lines(path, bytes).Count > 0)
            {
                var kind = StringsFileCodec.DetectKind(path);
                var entries = StringsFileCodec.Read(bytes, kind, Encoding.UTF8);
                foreach (var e in entries)
                    if (turkish.TryGetValue(e.Text, out string? t)) { e.Text = t; count++; }
                if (count > 0) result = StringsFileCodec.Write(entries, kind, Encoding.UTF8);
            }
            written += count;
            return result;
        }

        /// <summary>Yeni paket açılıp denetlenir: metin dışındaki her dosya baytı baytına aynı olmalı.</summary>
        private static bool SamePack(string original, string renewed, Dictionary<string, byte[]> texts)
        {
            using var a = ArchiveFactory.Open(original);
            using var b = ArchiveFactory.Open(renewed);
            return a.Files.Count == b.Files.Count && a.Files.All(f => b.Contains(f.VirtualPath) &&
                b.ReadFile(f.VirtualPath).AsSpan().SequenceEqual(texts.TryGetValue(f.VirtualPath, out var t) ? t : a.ReadFile(f.VirtualPath)));
        }
    }
}
