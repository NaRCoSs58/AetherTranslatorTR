using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Çeviri sitelerinin oyunu bilmediği için yanlış anladığı kelimeler: "Staff of Panic" → "Panik Personeli",
    /// "Grand Ward" → "Büyük Koğuş", "V.A.T.S." → "KDV". İngilizcedeki kelime tanığıyla doğrusu, eki bozulmadan yazılır.
    /// Terimler oyunun Türkçe yamasındaki karşılıklarla aynıdır.
    /// </summary>
    public static class SenseRepair
    {
        private sealed record Rule(Regex Source, string[] Bad, string Good, bool GoodPossessed = false, bool BadPossessed = false, Regex? Unless = null, bool AnyLength = false);

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static Regex Rx(string p) => new(p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Rule[] Skyrim =
        {
            new(Rx(@"\bquarterstaff\b"), new[] { "çeyrek personel", "yardımcı personel", "malzeme personel", "personel", "çeyrek asa" }, "değnek"),
            new(Rx(@"\bsta(ff|ves)\b"), new[] { "personel", "kadro" }, "asa", Unless: Rx(@"\bstaff (members?|only|room|quarters)|\b(support|kitchen|inn|medical|household|office|our|hire\w*) staff|\bstaffed")),
            new(Rx(@"\bwards?\b"), new[] { "koğuş" }, "himaye", Unless: Rx(@"hospital|asylum|orphan|sanitarium")),
            new(Rx(@"\bspells?\b"), new[] { "yazım" }, "büyü", Unless: Rx(@"\bspell(ed|ing) (it|out|your)|misspell")),
            new(Rx(@"\bquivers?\b"), new[] { "titreme" }, "sadak"),
            new(Rx(@"\bjarls?\b"), new[] { "kavanoz", "jarl" }, "mevkibey", GoodPossessed: true, AnyLength: true),
            new(Rx(@"\bdwar(ven|f|ves)\b"), new[] { "cüce" }, "Dwemer", Unless: Rx(@"\bdwemer\b"), AnyLength: true),
            new(Rx(@"\bshouts?\b"), new[] { "bağırış" }, "nida"),
            new(Rx(@"\b(a|the|your|my|this|of|each|new|true|power|dragon|dovah\w*)\s+(\w+\s+)?shouts?\b"), new[] { "bağırma" }, "nida"),
            new(Rx(@"\bmagicka\b"), new[] { "magicka", "magika" }, "efsun", AnyLength: true),
            new(Rx(@"\bmagicka\b"), new[] { "büyü güc" }, "efsun", BadPossessed: true, AnyLength: true),
            new(Rx(@"\bmagicka\b"), new[] { "büyü puan" }, "efsun puan", AnyLength: true),
            new(Rx(@"\bstamina\b"), new[] { "dayanıklılık" }, "kuvvet", AnyLength: true),
            new(Rx(@"\bstamina\b"), new[] { "dayanma güc" }, "kuvvet", BadPossessed: true, AnyLength: true),
            new(Rx(@"\bperks?\b"), new[] { "avantaj", "ayrıcalık", "perk" }, "kazanım", Unless: Rx(@"\bperks? (of (being|having|a |the job)|to being)")),
            new(Rx(@"\bforges?\b(?! ahead)"), new[] { "dövme" }, "demirci ocak", GoodPossessed: true, Unless: Rx(@"\b(to|can|could|will|i|we|you|and) forge\b")),
            new(Rx(@"\brace\b"), new[] { "yarış" }, "ırk", Unless: Rx(@"\b(horse|foot|boat|win|won|lost|start|finish|the) race\b|\bracing|\brace (against|track|day|to)\b|\braced")),
            new(Rx(@"\bsoul[- ]?trap"), new[] { "ruh tuzağ", "ruh tuzak" }, "ruh kapan"),
            new(Rx(@"\bblock(s|ing|ed)?\b"), new[] { "blok", "bloklama" }, "engelleme", Unless: Rx(@"\bblocks? of\b|\b(ice|stone|wood\w*|clay|marble|snow|city) blocks?\b|chopping block")),
            new(Rx(@"\bbash(es|ing)?\b"), new[] { "bash", "bashı" }, "darbe"),
            new(Rx(@"\bdrain(s|ing|ed)?\b"), new[] { "drenaj", "tahliye" }, "emme"),
            new(Rx(@"\bdraugrs?\b"), new[] { "draugr" }, "metfun", AnyLength: true),
            new(Rx(@"\bfalmers?\b"), new[] { "falmer", "yitikelf" }, "Yitikelf", AnyLength: true),
            new(Rx(@"\bthanes?\b"), new[] { "thane" }, "fedai", AnyLength: true),
            new(Rx(@"\bhousecarls?\b"), new[] { "housecarl", "huscarl" }, "yaver", AnyLength: true),
            new(Rx(@"\bconjurations?\b"), new[] { "çağrışım" }, "çağrı", AnyLength: true),
            new(Rx(@"(?-i:\bAlteration\b|\bALTERATION\b)"), new[] { "değişiklik", "değişim" }, "başkalaşım"),
            new(Rx(@"(?-i:\bRestoration\b|\bRESTORATION\b)"), new[] { "restorasyon" }, "yenilenme"),
            new(Rx(@"(?-i:\bIllusion\b|\bILLUSION\b)"), new[] { "illüzyon" }, "yanılsama"),
            new(Rx(@"\barrows?\b.*\bbolts?\b|\bbolts?\b.*\barrows?\b"), new[] { "cıvata" }, "kısa ok"),
            new(Rx(@"\bbolts?\b"), new[] { "cıvata" }, "ok", Unless: Rx(@"\b(nuts|screws?|door|rust\w*|locks?|tumblers?|lightning|thunder)\b")),
            // Eski sözlüğümüzün oyunun kendi Türkçesinden ayrıldığı özel adlar ve terimler.
            new(Rx(@"\bdragonborn\b"), new[] { "ejderdoğmuş", "ejderha doğmuş", "ejder doğmuş", "dragonborn" }, "Ejderdoğan", AnyLength: true),
            new(Rx(@"\bsoul gems?\b"), new[] { "ruh taş" }, "ruh cevher", AnyLength: true),
            new(Rx(@"\briften\b"), new[] { "vadiyurt" }, "Vadikent", AnyLength: true),
            new(Rx(@"\bdawnstar\b"), new[] { "şafakyıldız" }, "Seheryıldız", AnyLength: true),
            new(Rx(@"\bblackreach\b"), new[] { "karaengin" }, "Karamenzil", AnyLength: true),
            new(Rx(@"\bhigh hrothgar\b"), new[] { "yüksek hrothgar" }, "Ulu Hrothgar", AnyLength: true),
            new(Rx(@"\bgr[ea]ybeards?\b"), new[] { "kır sakallı", "gri sakal", "gri sakallı", "grisakal" }, "Kırsakal", AnyLength: true),
            new(Rx(@"\bstormcloaks?\b"), new[] { "fırtınapelerinli" }, "Fırtınapelerin", AnyLength: true),
            new(Rx(@"\belder scrolls?\b"), new[] { "kadim parşömen" }, "Kadim Tomar", AnyLength: true),
            new(Rx(@"\bapocrypha\b"), new[] { "apocrypha" }, "Apokrif", AnyLength: true),
            new(Rx(@"\batronachs?\b"), new[] { "atronach" }, "ifrit", AnyLength: true),
            new(Rx(@"\bskeevers?\b"), new[] { "skeever" }, "sıçan", AnyLength: true),
            new(Rx(@"\bchaurus\b"), new[] { "chaurus" }, "çıyan", AnyLength: true),
            new(Rx(@"\bnetch(es)?\b"), new[] { "çıban" }, "Netch", AnyLength: true), // yaratık adı; "çıban" deri yarasıdır
            new(Rx(@"\bsprigg?ans?\b"), new[] { "spriggan" }, "ağaçperisi", AnyLength: true),
            new(Rx(@"\bhagravens?\b"), new[] { "hagraven" }, "ucube", AnyLength: true),
            new(Rx(@"(?-i:\bGlass (Armor|Sword|War ?axe|Battleaxe|Greatsword|Dagger|Mace|Warhammer|Bow|Arrow|Shield|Boots|Gauntlets|Helmet|Bolt|Crossbow))"), new[] { "cam" }, "kristal"),
            new(Rx(@"\btoken\b.*\bfollower|\bfollowers?\b"), new[] { "follower" }, "takipçi"),
        };

        private static readonly Regex GunRx = Rx(@"\b(drum|quick|eject\w*|extended|round|rounds|ammo|large|small|medium|standard|piercing|stinging|suppress\w*|pistol|rifle|gun|smg|caliber|reload\w*|clip|stick|capacity|armor)\b|\.\d\d|\dmm");

        private static readonly Rule[] Fallout =
        {
            new(Rx(@"(?-i:\b(Vaults?|VAULTS?)\b)|\bvault (dweller|suit|door|security|jumpsuit)"), new[] { "kasa", "tonoz" }, "sığınak", Unless: Rx(@"\b(bank|money|gold|safe|securitrons?|treasur\w*|vault[- ]?boy|vault[- ]?girl)\b")),
            new(Rx(@"\bcaps?\b"), new[] { "büyük harf" }, "kapak", Unless: Rx(@"\bcaps lock|\ball caps|capital|upper ?case")),
            new(Rx(@"\bscopes?\b"), new[] { "kapsam" }, "dürbün", Unless: Rx(@"\bscope of\b|\bthe scope\b.*(work|project|this)")),
            new(Rx(@"(?-i:\bStocks?\b)|\bstock\b.*\b(recoil|barrel|alumin\w*|shoulder)\b"), new[] { "stok" }, "dipçik", Unless: Rx(@"\b(no|your|my|our|their|low on|scavenged|no more|in|out of|shop|vendor|store|re)[- ]?stock|\bstocks? (up|of|room|pile|market)|stockpil|stocked|merchant|inventory")),
            new(Rx(@"(?-i:\bGrips?\b)"), new[] { "kavrama", "tutuş", "tutacak" }, "kabza", Unless: Rx(@"\bgrip (on|of)\b|\bget a grip|\bgrips? (me|you|him|her)")),
            new(Rx(@"\braiders?\b"), new[] { "baskıncı", "akıncı", "raider" }, "yağmacı", AnyLength: true),
            new(Rx(@"(?-i:\bJunk\b)"), new[] { "önemsiz eşya", "önemsiz" }, "hurda"),
            new(Rx(@"\bsynths?\b"), new[] { "sentez", "synth", "sint" }, "sentetik", AnyLength: true),
            new(Rx(@"\bcompanions?\b"), new[] { "tamamlayıcı", "refakatçi", "companion" }, "yoldaş"),
            new(Rx(@"\bbash(es|ing)?\b"), new[] { "bash" }, "darbe"),
            new(Rx(@"\bchest ?piece\b"), new[] { "sandığ", "sandık", "sandığı" }, "göğüslük"),
            new(Rx(@"\bcrossbow\b.*\bbolts?\b|\bbolts?\b.*\bcrossbow|\b(encased|explosive|cryo|incendiary|steel) bolts?\b"), new[] { "cıvata" }, "ok"),
        };

        private static readonly Rule Magazine = new(Rx(@"\b(mags?|magazines?)\b"), new[] { "dergi" }, "şarjör");
        private static readonly Regex VatRx = Rx(@"(?<!\p{L})KDV(?!\p{L})");
        private static readonly Regex VatsRx = Rx(@"\bvats\b|\bv\.a\.t\.s");
        private static readonly Regex SightRx = Rx(@"\b(iron |glow |reflex |rear |front |combat |standard |night |marksman'?s? )?sights?\b");
        private static readonly Regex SightWordRx = Rx(@"(?<!\p{L})manzara(lar)?ı?(?!\p{L})");
        private static readonly Regex HideNameRx = Rx(@"^hide (armor|helmet|boots|bracers|gauntlets|shield|cuirass)( of .+)?$");
        private static readonly Regex HideEndRx = Rx(@"^(.+?)(n[ıiuü])? Gizle$");
        private static readonly Regex DualCastRx = Rx(@"\bdual[- ]?cast(ing)?\b");
        private static readonly Regex DualCastBadRx = Rx(@"(?<!\p{L})(ikili|çift|çifte) (oyuncular\p{L}*|oyunculu|oyuncu( seçimi)?|döküm\p{L}*|dökme)(?!\p{L})");
        private static readonly Dictionary<string, string> OldStems = new() { ["efsun"] = "magicka", ["metfun"] = "draugr", ["yitikelf"] = "falmer", ["nida"] = "thu'um" };
        private static readonly Regex LeftoverSuffixRx = Rx(@"(?<!\p{L})(efsun|metfun|yitikelf|nida)['’](\p{L}+)");
        private static readonly Regex PossessedNameRx = new(@"(Seheryıldızı|İvar Köyü|Rorik Köyü|Dour Kalesi)['’](a|e|ı|i|ü|da|de|dan|den|ın|in|ün)(?!\p{L})", RegexOptions.Compiled);
        private static readonly Regex GenitiveRx = Rx(@"(['’]?n?[ıiuü]n|ların|lerin)\s*$");
        private static readonly Dictionary<string, Regex> StemRx = new();

        public static string Apply(string english, string turkish, GameFamily family)
        {
            if (string.IsNullOrWhiteSpace(english) || string.IsNullOrWhiteSpace(turkish)) return turkish;
            bool fallout = family is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76;
            if (family != GameFamily.Skyrim && !fallout) return turkish;
            // "{Companion Reaction}" gibi seslendirme notları ekranda görünmez; olduğu gibi kalır.
            if (turkish.Contains('{'))
                return Regex.Replace(turkish, @"\{[^{}]*\}|[^{}]+", m => m.Value[0] == '{' ? m.Value : ApplyPlain(english, m.Value, family));
            return ApplyPlain(english, turkish, family);
        }

        // Çeviri servisinin araya koyduğu görünmez karakterler (sıfır genişlikli boşluk, yumuşak tire...) oyunda kutucuk çıkar.
        private static readonly Regex InvisibleRx = new("[\\u200B-\\u200F\\u2060\\uFEFF\\u00AD]", RegexOptions.Compiled);

        public static void ApplyAll(IEnumerable<TranslatableEntry> entries, GameFamily family) =>
            System.Threading.Tasks.Parallel.ForEach(entries, e =>
            {
                if (string.IsNullOrWhiteSpace(e.TranslatedText) || e.TranslatedText == e.OriginalText) return;
                string text = Apply(e.OriginalText, InvisibleRx.Replace(e.TranslatedText, ""), family);
                if (text != e.TranslatedText && TagProtector.IsEngineSafe(e.TranslatedText, text)) e.TranslatedText = text;
            });

        private static string ApplyPlain(string english, string text, GameFamily family)
        {
            if (family == GameFamily.Skyrim)
            {
                // "Hide Helmet of X": "hide" burada emir değil malzemedir (post).
                if (HideNameRx.IsMatch(english.Trim()) && HideEndRx.Match(text.Trim()) is { Success: true } hide)
                    text = "Post " + hide.Groups[1].Value;
                if (DualCastRx.IsMatch(english)) text = DualCastBadRx.Replace(text, m => char.IsUpper(m.Value[0]) ? "Çifte Büyü" : "çifte büyü");
                foreach (Rule rule in Skyrim) text = Run(rule, english, text);
                // "Efsun'yı", "metfun'ı": eski kelimenin ekiyle kalmış terim. Ek, eski kelimeye göre çözülüp yenisine uydurulur.
                text = LeftoverSuffixRx.Replace(text, m =>
                {
                    string term = m.Groups[1].Value.ToLower(Tr), old = OldStems[term];
                    string? done = TurkishInflector.Transfer((char.IsUpper(m.Value[0]) ? char.ToUpperInvariant(old[0]) + old[1..] : old) + m.Groups[2].Value, old, term, false)
                                ?? TurkishInflector.Transfer(m.Groups[1].Value + m.Groups[2].Value, term, term, false);
                    if (done != null && m.Groups[1].Value.All(char.IsUpper) && m.Groups[2].Value.All(char.IsLower)) done = term == "metfun" ? done.ToLower(Tr) : done;
                    return done ?? m.Value;
                });
                if (english.Contains("Riften", StringComparison.OrdinalIgnoreCase))
                    text = Regex.Replace(text, @"Vadiyurt(['’])d([ea]n?)(?!\p{L})", "Vadikent$1t$2");
                if (english.StartsWith("Does ", StringComparison.Ordinal) && !english.Contains('?')) text = Regex.Replace(text, @"\s+m[iıuü]\?\s*$", ".");
                // "Seheryıldızı'a", "Fırtınapelerinler'a": iyelikli ya da çoğul ada takılmış yanlış ek.
                text = PossessedNameRx.Replace(text, m => m.Groups[1].Value + "'n" + m.Groups[2].Value);
                text = text.Replace("Fırtınapelerinler'a", "Fırtınapelerinlere").Replace("Fırtınapelerinler'ın", "Fırtınapelerinlerin").Replace("Fırtınapelerinler'ı", "Fırtınapelerinleri");
            }
            else
            {
                if (VatsRx.IsMatch(english)) text = VatRx.Replace(text, "V.A.T.S.");
                if (english.Length < 60 && SightRx.IsMatch(english)) text = SightWordRx.Replace(text, m => char.IsUpper(m.Value[0]) ? "Nişangah" : "nişangah");
                foreach (Rule rule in Fallout) text = Run(rule, english, text);
                if (GunRx.IsMatch(english)) text = Run(Magazine, english, text);
            }
            return text;
        }

        private static string Run(Rule rule, string english, string text)
        {
            // Kitap ve uzun notlarda kelimenin hangi anlamda geçtiği tek tanıkla bilinemez; yalnız oyuna özgü terimler düzeltilir.
            if (english.Length > 300 && !rule.AnyLength) return text;
            foreach (string bad in rule.Bad)
            {
                if (!Holds(text, bad)) continue;
                if (!rule.Source.IsMatch(english) || rule.Unless?.IsMatch(english) == true) return text;
                text = Swap(text, bad, rule.Good, NameLike(english), rule.GoodPossessed, rule.BadPossessed);
            }
            return text;
        }

        private static bool Holds(string text, string bad) =>
            text.Contains(bad, StringComparison.OrdinalIgnoreCase) || text.Contains(bad.ToUpper(Tr), StringComparison.Ordinal);

        /// <summary>Metindeki <paramref name="bad"/> gövdesini, ekiyle birlikte, <paramref name="good"/> ile değiştirir. Eki çözülemeyen kelimeye dokunmaz.</summary>
        internal static string Swap(string text, string bad, string good, bool nameLike, bool goodPossessed = false, bool badPossessed = false)
        {
            Regex rx;
            lock (StemRx)
                if (!StemRx.TryGetValue(bad, out rx!))
                    StemRx[bad] = rx = new Regex($@"(?<![\p{{L}}<=_/\\$])(?:{Regex.Escape(bad.ToLower(Tr))}|{Regex.Escape(char.ToUpper(bad[0], Tr) + bad[1..])}|{Regex.Escape(bad.ToUpper(Tr))}|{Regex.Escape(string.Join(" ", bad.Split(' ').Select(w => char.ToUpper(w[0], Tr) + w[1..])))})(?:['’]?\p{{L}}+)?(?![\p{{L}}_=>])", RegexOptions.Compiled);
            return rx.Replace(text, m =>
            {
                bool compound = nameLike && m.Index > 0 || GenitiveRx.IsMatch(text[..m.Index]);
                return TurkishInflector.Transfer(m.Value, bad, good, compound, goodPossessed, badPossessed) ?? m.Value;
            });
        }

        private static bool NameLike(string english)
        {
            string s = english.Trim();
            return s.Length > 0 && s.Length <= 60 && ".?!,".IndexOf(s[^1]) < 0 && s.Count(char.IsWhiteSpace) < 8;
        }
    }
}