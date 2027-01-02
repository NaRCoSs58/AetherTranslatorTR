using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    public enum ModTextLanguage { Unknown, English, Turkish, NoText }

    /// <summary>Result of the per-mod "should this be translated?" decision, with a plain-Turkish reason for the UI.</summary>
    public sealed class ModTranslationDecision
    {
        public bool ShouldTranslate { get; init; }
        /// <summary>Short verdict for badges: "ÇEVRİLECEK", "ZATEN TÜRKÇE", "ÇERÇEVE — ÇEVRİLMEZ", ...</summary>
        public string Verdict { get; init; } = string.Empty;
        /// <summary>Why (shown to the user).</summary>
        public string Reason { get; init; } = string.Empty;
        public ModTextLanguage Language { get; init; }
        /// <summary>Visible text lines found in the mod's plugins (embedded + loose strings), 0 if unknown.</summary>
        public int TextLines { get; init; }
        public string LanguageLabel => Language switch
        {
            ModTextLanguage.English => "İngilizce",
            ModTextLanguage.Turkish => "Türkçe",
            ModTextLanguage.NoText => "Metin yok",
            _ => "Bilinmiyor"
        };
    }

    /// <summary>
    /// Decides per mod whether translation is wanted: only script extenders/frameworks, language packs, already-Turkish
    /// mods and mods with no text at all are skipped. The category never hides text: an ENB, skeleton, animation or
    /// "utility" mod whose plugin or menu file does contain English (item, spell, MCM names) is translated like the rest.
    /// Read-only.
    /// </summary>
    public static class ModTranslationAdvisor
    {
        /// <summary>Bethesda-shipped plugins that live in Data but are not mods (AE resource pack).</summary>
        public static readonly HashSet<string> OfficialNonModPlugins = new(StringComparer.OrdinalIgnoreCase) { "_ResourcePack.esl" };

        private const long MaxScanBytes = 96L * 1024 * 1024;

        /// <summary>Category ids for frameworks/tools (Modders Resources, Utilities): no player-facing text worth translating.</summary>
        private static readonly HashSet<int> FrameworkCategoryIds = new() { 39, 82 };

        private static readonly Regex FrameworkCategoryNameRx = new(
            @"^\s*(modders?'?s?\s*resources|utilities|script\s*extenders?)\s*,?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Çevrilip çevrilmeyeceği ve modun Türkçeyi hangi yolla kabul edeceği.</summary>
        public static ModTranslationDecision Decide(ModMetadata meta, IReadOnlyList<string>? pluginFiles = null, GameType? gameType = null)
        {
            var d = DecideText(meta, pluginFiles, gameType);
            if (!d.ShouldTranslate && d.Verdict != "EKLENTİ YOK") return d;
            var (kind, why) = TurkishRoute.Decide(meta.ModDirectory, gameType);
            if (kind == TurkishRouteKind.InPlace || !d.ShouldTranslate && kind != TurkishRouteKind.OwnLanguageFile) return d;
            return new ModTranslationDecision
            {
                ShouldTranslate = d.ShouldTranslate, Verdict = d.ShouldTranslate ? d.Verdict : "KENDİ DİL DOSYASI", Language = d.Language, TextLines = d.TextLines,
                Reason = d.ShouldTranslate ? d.Reason + " " + why : why
            };
        }

        private static ModTranslationDecision DecideText(ModMetadata meta, IReadOnlyList<string>? pluginFiles, GameType? gameType)
        {
            var plugins = (pluginFiles ?? meta.PluginFiles).ToList();
            if (plugins.Count > 0 && plugins.All(p => OfficialNonModPlugins.Contains(Path.GetFileName(p))))
                return Skip("RESMÎ DOSYA", "Bethesda'nın kendi dosyası (mod değil); oyun çevirisi kapsamında, mod çevirisinde dokunulmaz.");
            bool translationPack = meta.IsTranslationMod; // dil paketi: Türkçe değilse (başka dilin çevirisi) atlanır
            if (meta.IsFramework && !(meta.ModDirectory.Length > 0 && MenuJsonCodec.FindIn(meta.ModDirectory).Any()))
                return Skip("ÇERÇEVE — ÇEVRİLMEZ", $"Betik genişletici / altyapı modu ({meta.FrameworkReason}); metni yok, dokunulmaz.");
            // Fallout 4 category ids are not Skyrim's: match by the stored category name there (ids only for Skyrim).
            bool fo4 = NexusCategoryTable.IsFallout4Domain(meta.GameDomain) || gameType is GameType.Fallout4 or GameType.Fallout4VR;
            bool toolCategory = !meta.CategoryIsGuess &&
                ((!fo4 && FrameworkCategoryIds.Contains(meta.CategoryId)) ||
                 (meta.Category.Length > 0 && FrameworkCategoryNameRx.IsMatch(meta.Category)));
            bool looseMenuText = HasLooseMenuText(meta.ModDirectory);
            if (plugins.Count == 0 && looseMenuText && !translationPack)
                return new ModTranslationDecision
                {
                    ShouldTranslate = true, Verdict = "ÇEVRİLECEK", Language = ModTextLanguage.Unknown,
                    Reason = "Modda eklenti yok ama oyun içi menü metin dosyası var → menü yazıları çevrilir."
                };
            if (plugins.Count == 0)
                return Skip("EKLENTİ YOK", "Modda .esp/.esm/.esl yok (yalnızca DLL, doku, model, ses…); çevrilecek oyun metni yok.");

            var (lang, lines) = DetectLanguage(plugins, gameType);
            string cat = Cat(meta);
            if (translationPack && lang == ModTextLanguage.Turkish && !HasInterfaceTextSources(plugins))
                return Skip("ZATEN TÜRKÇE (ÇEVİRİ MODU)", $"Bu mod bir çeviri/dil paketi ({meta.Reason}) ve metinleri zaten Türkçe; tekrar çevrilmez.");
            // Modun yazısı İngilizce çeviri paketinden geliyorsa oyuncunun gördüğü metin odur; paket çevrilir (VIGILANT, 02.01).
            if (translationPack && lang != ModTextLanguage.Turkish && lang != ModTextLanguage.English)
                return Skip("ÇEVİRİ MODU — ATLANDI", $"Bu mod başka bir dilin çeviri/dil paketi ({meta.Reason}); asıl mod çevrilir, bu paket atlanır.");
            bool menuText = looseMenuText || HasInterfaceTextSources(plugins);
            if (lang == ModTextLanguage.NoText && !menuText && meta.IsNonTextCategory)
                return Skip("METİN YOK", $"Kategori ({Cat(meta)}): modun içi tarandı, oyunda görünen yazı bulunamadı; dokunulmaz.");
            if (lang == ModTextLanguage.NoText && !menuText && toolCategory)
                return Skip("ARAÇ / KAYNAK — ÇEVRİLMEZ", $"Kategori ({Cat(meta)}) modcu kaynağı / araç; içi tarandı, oyuncuya görünen yazı yok.");
            if (lang == ModTextLanguage.NoText && menuText)
                return new ModTranslationDecision
                {
                    ShouldTranslate = true, Verdict = "ÇEVRİLECEK", Language = ModTextLanguage.Unknown,
                    Reason = "Eklentide yazı yok ama modun arayüz/MCM çeviri dosyası veya arşivi (BSA) var → arayüz metinleri çevrilir."
                };
            // Plugin text is already Turkish but MCM/menu labels live in compiled scripts or interface files:
            // never skip the mod; only the untranslated menu text is processed (Turkish lines stay as they are).
            if (lang == ModTextLanguage.Turkish && menuText)
                return new ModTranslationDecision
                {
                    ShouldTranslate = true, Verdict = "ÇEVRİLECEK", Language = lang, TextLines = lines,
                    Reason = $"Eklenti metni Türkçe ({lines} satır) ama mod menü/MCM metinleri (betik / arayüz dosyaları) taranır; yalnızca İngilizce kalanlar çevrilir."
                };
            return lang switch
            {
                ModTextLanguage.Turkish => new ModTranslationDecision
                {
                    ShouldTranslate = false, Verdict = "ZATEN TÜRKÇE", Language = lang, TextLines = lines,
                    Reason = $"Metinleri zaten Türkçe ({lines} satır); tekrar çevrilmez."
                },
                ModTextLanguage.NoText => new ModTranslationDecision
                {
                    ShouldTranslate = false, Verdict = "METİN YOK", Language = lang, TextLines = 0,
                    Reason = "Eklentide oyuncunun göreceği yazı yok (yalnızca ayar/kayıt değişikliği); dokunulmaz."
                },
                _ => new ModTranslationDecision
                {
                    ShouldTranslate = true, Verdict = "ÇEVRİLECEK", Language = lang, TextLines = lines,
                    Reason = lang == ModTextLanguage.English
                        ? $"İngilizce oyun metni var ({lines} satır){(cat.Length > 0 ? $"; kategori: {cat}" : string.Empty)} → Türkçeye çevrilir."
                        : $"Metin dili okunamadı (büyük/arşivli eklenti){(cat.Length > 0 ? $"; kategori: {cat}" : string.Empty)} → çeviri denenir, zaten Türkçe satırlar atlanır."
                }
            };
        }

        /// <summary>Mod klasöründe, adı eklentiyle aynı olmasa bile İngilizce menü/MCM metin dosyası var mı?</summary>
        private static bool HasLooseMenuText(string modDirectory)
        {
            if (string.IsNullOrEmpty(modDirectory)) return false;
            try
            {
                foreach (string root in new[] { modDirectory, Path.Combine(modDirectory, "Data") })
                {
                    if (MenuJsonCodec.FindIn(root).Any()) return true;
                    foreach (string sub in new[] { @"Interface\Translations", @"F4SE\Plugins", @"SKSE\Plugins" })
                    {
                        string dir = Path.Combine(root, sub);
                        if (Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.txt").Any(f =>
                                f.EndsWith("_en.txt", StringComparison.OrdinalIgnoreCase) || f.EndsWith("_english.txt", StringComparison.OrdinalIgnoreCase)))
                            return true;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return false;
        }

        /// <summary>Loose Interface\Translations\&lt;plugin&gt;_*.txt or a same-named BSA/BA2 next to the plugin (may hold MCM text).</summary>
        private static bool HasInterfaceTextSources(IEnumerable<string> plugins)
        {
            foreach (string p in plugins)
            {
                try
                {
                    string dir = Path.GetDirectoryName(p) ?? string.Empty;
                    string b = Path.GetFileNameWithoutExtension(p);
                    string tr = Path.Combine(dir, "Interface", "Translations");
                    if (Directory.Exists(tr) && Directory.EnumerateFiles(tr, b + "_*.txt").Any()) return true;
                    // F4SE/SKSE eklenti arayüz metni (ör. B21_Teams.esp ↔ F4SE\Plugins\B21_Teams_en.txt).
                    foreach (string sub in new[] { "F4SE", "SKSE" })
                        if (File.Exists(Path.Combine(dir, sub, "Plugins", b + "_en.txt")) ||
                            File.Exists(Path.Combine(dir, sub, "Plugins", b + "_english.txt"))) return true;
                    // Aynı adlı BSA yalnızca içinde gerçekten metin (Strings\*, Interface\Translations\*.txt, betik) varsa sayılır.
                    foreach (string a in Directory.EnumerateFiles(dir, b + "*.bsa"))
                    {
                        string an = Path.GetFileNameWithoutExtension(a);
                        if (!an.Equals(b, StringComparison.OrdinalIgnoreCase) && !an.StartsWith(b + " - ", StringComparison.OrdinalIgnoreCase)) continue;
                        if (BsaHasTextFiles(a)) return true;
                    }
                    // Fallout 4 BA2s are mostly meshes/textures/sound ("<plugin> - Main.ba2"): count one only when it
                    // really carries loose text (Interface\Translations\*.txt or Strings\*). Unreadable archive => assume text.
                    foreach (string a in Directory.EnumerateFiles(dir, b + "*.ba2"))
                    {
                        string an = Path.GetFileNameWithoutExtension(a);
                        if (!an.Equals(b, StringComparison.OrdinalIgnoreCase) && !an.StartsWith(b + " - ", StringComparison.OrdinalIgnoreCase)) continue;
                        if (Ba2HasTextFiles(a)) return true;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
            }
            return false;
        }

        /// <summary>BSA için aynı kontrol (ArchiveFactory BSA'yı da açar; okunamazsa metin var sayılır).</summary>
        public static bool BsaHasTextFiles(string bsaPath) => Ba2HasTextFiles(bsaPath);

        /// <summary>True when a BA2 lists Interface\Translations\*.txt or Strings\* files (or cannot be read).</summary>
        public static bool Ba2HasTextFiles(string ba2Path)
        {
            try
            {
                using var ar = ArchiveFactory.Open(ba2Path); int scriptsChecked = 0;
                foreach (var f in ar.Files)
                {
                    string v = f.VirtualPath.Replace('/', '\\').TrimStart('\\');
                    if (v.StartsWith("interface\\translations\\", StringComparison.OrdinalIgnoreCase) && v.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) return true;
                    if (v.StartsWith("strings\\", StringComparison.OrdinalIgnoreCase)) return true;
                    // Derlenmiş betikte oyuncuya gösterilen (güvenle çevrilebilir) metin varsa o da kaynaktır (ör. bildirim mesajları).
                    if (v.StartsWith("scripts\\", StringComparison.OrdinalIgnoreCase) && v.EndsWith(".pex", StringComparison.OrdinalIgnoreCase) &&
                        scriptsChecked++ < 200)
                    {
                        try
                        {
                            var a = PexFileCodec.Analyze(PexFileCodec.Read(ar.ReadFile(f.VirtualPath)), System.Text.Encoding.UTF8);
                            if (a.Translatable.Count > 0) return true;
                        }
                        catch (Exception ex) when (ex is InvalidDataException or IOException) { }
                    }
                }
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
            {
                return true;
            }
        }

        private static string Cat(ModMetadata m) =>
            m.CategoryLabel.Length == 0 ? string.Empty : m.CategoryLabel + (m.CategoryIsGuess ? " (tahmin)" : string.Empty);

        private static ModTranslationDecision Skip(string verdict, string reason) =>
            new() { ShouldTranslate = false, Verdict = verdict, Reason = reason };

        // ------------------------------------------------------------------ language detection

        private static readonly Regex WordRx = new(@"\p{L}+", RegexOptions.Compiled);
        private static readonly HashSet<string> EnglishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "of", "and", "to", "you", "your", "with", "is", "for", "this", "that", "from", "are", "will", "it", "on", "be", "an", "by", "into", "when", "has", "have"
        };
        private static readonly HashSet<string> TurkishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "ve", "bir", "ile", "bu", "için", "icin", "olarak", "daha", "çok", "değil", "kılıç", "zırh", "büyü", "altın", "görev", "seni", "sen", "senin", "ben", "olan", "veya", "gibi"
        };

        /// <summary>Türkçede de geçen kısa sözcükler (on, it, an, be, by, to…) hariç: satırın kesin İngilizce olduğunu gösterir.</summary>
        private static readonly HashSet<string> CertainEnglishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "of", "and", "you", "your", "with", "this", "that", "from", "are", "will", "when", "has", "have", "into"
        };

        /// <summary>Language of the visible text in the given plugins (and their loose Strings files).</summary>
        public static (ModTextLanguage Language, int Lines) DetectLanguage(IEnumerable<string> pluginFiles, GameType? gameType)
        {
            var texts = new List<string>();
            bool unreadable = false;
            foreach (string plugin in pluginFiles)
            {
                try
                {
                    var fi = new FileInfo(plugin);
                    if (!fi.Exists) continue;
                    if (fi.Length > MaxScanBytes) { unreadable = true; continue; }
                    // Latin-1 keeps every byte as one char, so UTF-8 and CP1254 Turkish letters can both be recognised.
                    var result = PluginRecordCodec.Extract(plugin, Encoding.Latin1, gameType);
                    texts.AddRange(result.EmbeddedEntries.Where(e => e.SubrecordType != "VMAD").Select(e => e.OriginalText));
                    if (result.Header.IsLocalized)
                    {
                        bool any = false;
                        string stringsDir = Path.Combine(fi.DirectoryName!, "Strings");
                        string baseName = Path.GetFileNameWithoutExtension(plugin);
                        if (Directory.Exists(stringsDir))
                            foreach (string sf in Directory.GetFiles(stringsDir, baseName + "_*.*strings"))
                            {
                                if (!Regex.IsMatch(Path.GetFileName(sf), "_(english|turkish)\\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) continue;
                                any = true;
                                foreach (var e in StringsFileCodec.Read(File.ReadAllBytes(sf), StringsFileCodec.DetectKind(sf), Encoding.Latin1))
                                    texts.Add(e.Text);
                            }
                        if (!any) unreadable = true; // strings live inside a BSA
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or IndexOutOfRangeException or OverflowException)
                {
                    unreadable = true;
                }
            }
            return Classify(texts, unreadable);
        }

        /// <summary>Classifies Latin-1-decoded texts (exposed for tests).</summary>
        public static (ModTextLanguage Language, int Lines) Classify(IReadOnlyList<string> latin1Texts, bool partiallyUnreadable = false)
        {
            int lines = 0, turkish = 0, english = 0, certain = 0;
            foreach (string raw in latin1Texts)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string text = DecodeBest(raw);
                var words = WordRx.Matches(text).Select(m => m.Value).ToList();
                if (words.Count == 0) continue;
                lines++;
                bool tr = text.IndexOfAny(new[] { 'ı', 'İ', 'ş', 'Ş', 'ğ', 'Ğ' }) >= 0 || words.Any(TurkishWords.Contains);
                bool en = words.Any(EnglishWords.Contains);
                if (!tr && words.Any(CertainEnglishWords.Contains)) certain++;
                if (tr) turkish++;
                else if (en || words.All(w => w.All(c => c < 128))) english++;
            }
            if (lines == 0) return (partiallyUnreadable ? ModTextLanguage.Unknown : ModTextLanguage.NoText, 0);
            // Yarım çevrilmiş mod: Türkçe satırlar çoğunlukta olsa da kalan İngilizce satırlar atlanmaz.
            if (turkish > 0 && certain >= Math.Max(2, lines * 0.03)) return (ModTextLanguage.English, lines);
            if (turkish >= Math.Max(1, (int)Math.Ceiling(lines * 0.4))) return (ModTextLanguage.Turkish, lines);
            if (english > 0) return (ModTextLanguage.English, lines);
            return (ModTextLanguage.Unknown, lines);
        }

        /// <summary>Re-reads a Latin-1 decoded string as UTF-8 when valid, otherwise as Windows-1254 (Turkish).</summary>
        private static string DecodeBest(string latin1)
        {
            byte[] bytes = Encoding.Latin1.GetBytes(latin1);
            if (bytes.All(b => b < 128)) return latin1;
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { }
            try
            {
                return CodePagesReady() ? Encoding.GetEncoding(1254).GetString(bytes) : latin1;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { return latin1; }
        }

        private static bool _codePages;
        private static bool CodePagesReady()
        {
            if (_codePages) return true;
            try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); _codePages = true; }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { }
            return _codePages;
        }
    }
}
