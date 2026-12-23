using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Curated Turkish labels for short UI vocabulary used by third-party interface mods
    /// (SkyUI inventory columns, item categories, MCM menu words). Only applied to Interface\Translations
    /// files of external mods; never to the base game's Translate_ENGLISH.txt or plugin records.
    /// Generic glossary entries are wrong here ("ARM" = armor rating, "Spell" = Büyü, "Light" = light armor).
    /// </summary>
    public static class ModUiLabels
    {
        private static readonly CultureInfo Tr = new("tr-TR");

        // Key: English UI word (case-insensitive). Value: Turkish in Title case; ALL-CAPS sources are upper-cased automatically.
        private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ALL"] = "Tümü", ["V/W"] = "D/A", ["VALUE/WEIGHT"] = "Değer/Ağırlık",
            ["MAT"] = "Mlz", ["MAG"] = "Byk", ["DUR"] = "Sür", ["DAM"] = "Hsr", ["WGT"] = "Ağr", ["VAL"] = "Değ", ["ARM"] = "Zrh",
            ["MAGNITUDE"] = "Büyüklük", ["DURATION"] = "Süre", ["SCHOOL"] = "Ekol", ["EQUIPPED"] = "Kuşanıldı",
            ["GEAR"] = "Teçhizat", ["AID"] = "Destek", ["GROUP"] = "Grup", ["WEAPONS"] = "Silahlar", ["ARMOR"] = "Zırh", ["AMMO"] = "Cephane",
            ["Light"] = "Hafif", ["Heavy"] = "Ağır", ["Head"] = "Baş", ["Calves"] = "Baldır", ["Forearms"] = "Önkol",
            ["Back"] = "Çanta", ["Body"] = "Gövde", ["Feet"] = "Ayak", ["Hands"] = "Eller", ["Ears"] = "Kulak", ["Tail"] = "Kuyruk",
            ["Petty"] = "Küçücük", ["Lesser"] = "Küçük", ["Common"] = "Sıradan", ["Greater"] = "Büyük", ["Grand"] = "Muazzam",
            ["Spell"] = "Büyü", ["Drink"] = "İçecek", ["Artifact"] = "Eser", ["Recipe"] = "Tarif", ["Order"] = "Sıra",
            ["Top"] = "Üst", ["Bottom"] = "Alt", ["Orientation"] = "Yön", ["Unmap"] = "Eşlemeyi Kaldır", ["Remap"] = "Yeniden Eşle",
            ["Equip Mode"] = "Kuşanma Durumu", ["Item Card"] = "Öğe Kartı", ["Item List"] = "Öğe Listesi", ["3D Item"] = "3B Öğe",
            ["Active Effects HUD"] = "Etkin Etkiler HUD", ["Bug Jar"] = "Böcek Kavanozu", ["Horse Tack"] = "At Koşumu",
            ["Set Main Hand"] = "Ana Eli Ayarla", ["Magic Menu"] = "Büyü Menüsü", ["Netch Leather"] = "Netch Derisi",
            ["Quantity Menu Min. Count"] = "Adet Menüsü Min. Sayı", ["Amber"] = "Kehribar", ["Studded"] = "Çivili",
            ["Clutter"] = "Dekor", ["Enabled"] = "Etkin", ["Horizontal Anchor"] = "Yatay Sabitleme", ["Vertical Anchor"] = "Dikey Sabitleme",
            ["Column"] = "Sütun", ["Center"] = "Orta", ["Clothing"] = "Kıyafet", ["Aetherium"] = "Aetherium", ["Ordinator"] = "Ordinator",
            ["d"] = "g", ["h"] = "sa", ["m"] = "dk", ["s"] = "sn"
        };

        private static readonly HashSet<string> TimeUnits = new(StringComparer.Ordinal) { "d", "h", "m", "s" };

        /// <summary>True when the entry comes from an external mod's Interface\Translations file (not the base game's Translate_*.txt).</summary>
        public static bool IsModInterfaceEntry(TranslatableEntry entry)
        {
            if (entry.SourceKind != TextSourceKind.InterfaceText) return false;
            string name = Path.GetFileName(entry.StringsFilePathInOutput ?? string.Empty);
            if (string.IsNullOrEmpty(name)) return false;
            if (!name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) return false;
            return !name.StartsWith("translate_", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Single-letter time suffixes (d/h/m/s) are real UI text in mod translation files, not key glyphs.</summary>
        public static bool IsTimeUnit(TranslatableEntry entry) =>
            IsModInterfaceEntry(entry) && TimeUnits.Contains((entry.OriginalText ?? string.Empty).Trim());

        public static bool TryGet(TranslatableEntry entry, out string turkish)
        {
            turkish = string.Empty;
            if (TryGetScreenText(entry, out turkish)) return true;
            if (!IsModInterfaceEntry(entry)) return false;
            string src = (entry.OriginalText ?? string.Empty).Trim();
            if (src.Length == 0) return false;
            // Single letters are case-sensitive units; only exact lowercase letters count.
            if (src.Length == 1)
            {
                if (!TimeUnits.Contains(src)) return false;
                turkish = Labels[src];
                return true;
            }
            if (!Labels.TryGetValue(src, out string? tr)) return false;
            turkish = MirrorCase(src, tr);
            return true;
        }

        private static readonly Lazy<Dictionary<string, string>> ScriptTexts = new(LoadScriptTexts);

        /// <summary>
        /// Mod betiklerinin ekrana yazdığı metinler ve ileti kutusu düğmeleri için elle hazırlanmış Türkçe
        /// (dictionaries\betik_yazilari_tr.txt). Cümle parçaları ("has learned") tek başına makineyle doğru çevrilemez.
        /// </summary>
        public static bool TryGetScreenText(TranslatableEntry entry, out string turkish)
        {
            turkish = string.Empty;
            bool button = entry.RecordType == "MESG" && entry.SubrecordType == "ITXT" && ((entry.OriginalText ?? "").IndexOfAny(new[] { '/', '[' }) >= 0 || entry.OriginalText == "NPCsTracking");
            // Oyun içi mod menüsünde görünen mod adı ve başlıklar ("vmad:" satırları); aynı alandaki kod adlarına dokunulmaz.
            if (entry.SubrecordType == "VMAD") return ScriptTexts.Value.TryGetValue("vmad:" + (entry.OriginalText ?? string.Empty).Trim(), out turkish!);
            // "ad:" satırları: çeviri hizmetinin İngilizce geri verdiği eşya, kişi ve menü adları (kayıt metninin tamamı).
            if (entry.SourceKind != TextSourceKind.PapyrusScript && !IsModInterfaceEntry(entry) &&
                TryGetName((entry.OriginalText ?? string.Empty).Trim(), out turkish)) return true;
            return (entry.SourceKind == TextSourceKind.PapyrusScript || button) &&
                   ScriptTexts.Value.TryGetValue((entry.OriginalText ?? string.Empty).Replace("\r", "").Trim(), out turkish!);
        }

        // Büyünün kitabı ve parşömeni büyünün kendi adıyla aynı Türkçeyi taşır.
        internal static bool TryGetName(string text, out string turkish)
        {
            if (!FindName(text, out turkish)) return false;
            // Kayıttaki satır sonu düzeni korunur; yoksa çok satırlı karşılık güvenlik denetiminden geçmez.
            if (text.Contains("\r\n")) turkish = turkish.Replace("\n", "\r\n");
            return true;
        }

        private static bool FindName(string text, out string turkish)
        {
            if (text.Contains('\r')) text = text.Replace("\r", "");
            text = ScreenTextCleaner.PlainPunctuation(text);
            if (ScriptTexts.Value.TryGetValue("ad:" + text, out turkish!)) return true;
            if (text.StartsWith("Spell Tome: ", StringComparison.Ordinal) && ScriptTexts.Value.TryGetValue("ad:" + text[12..], out string? spell)) turkish = "Büyü Kitabı: " + spell;
            else if (text.StartsWith("Scroll of ", StringComparison.Ordinal) && ScriptTexts.Value.TryGetValue("ad:" + text[10..], out spell)) turkish = spell + " Parşömeni";
            else { turkish = string.Empty; return false; }
            return true;
        }

        internal static IReadOnlyDictionary<string, string> AllScriptTexts => ScriptTexts.Value;

        // "yama:İngilizcede geçen parça|yanlış Türkçe<TAB>doğrusu": uzun metinlerde yalnız hatalı parça düzeltilir.
        private static readonly Lazy<(string English, string Bad, string Good)[]> Patches = new(() => ScriptTexts.Value
            .Where(kv => kv.Key.StartsWith("yama:", StringComparison.Ordinal) && kv.Key.Contains('|'))
            .Select(kv => (kv.Key[5..kv.Key.IndexOf('|')], kv.Key[(kv.Key.IndexOf('|') + 1)..], kv.Value)).ToArray());

        internal static string ApplyPatches(string english, string turkish)
        {
            foreach (var (en, bad, good) in Patches.Value)
                if (turkish.Contains(bad, StringComparison.Ordinal) && english.Contains(en, StringComparison.Ordinal)) turkish = turkish.Replace(bad, good);
            return turkish;
        }

        private static Dictionary<string, string> LoadScriptTexts()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            using Stream? s = typeof(ModUiLabels).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.betik_yazilari_tr.txt");
            if (s == null) return d;
            using var r = new StreamReader(s, System.Text.Encoding.UTF8);
            while (r.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length != 2) continue;
                string key = p[0].Replace("\\n", "\n").Trim();
                d[key.StartsWith("ad:", StringComparison.Ordinal) ? ScreenTextCleaner.PlainPunctuation(key) : key] = p[1].Replace("\\n", "\n").Trim();
            }
            return d;
        }

        /// <summary>All-caps source → upper-case Turkish (İ/ı aware); otherwise the curated form.</summary>
        public static string MirrorCase(string source, string turkish)
        {
            bool hasLetter = source.Any(char.IsLetter);
            if (hasLetter && !source.Any(char.IsLower) && source.Count(char.IsLetter) > 1)
                return turkish.ToUpper(Tr);
            return turkish;
        }
    }
}
