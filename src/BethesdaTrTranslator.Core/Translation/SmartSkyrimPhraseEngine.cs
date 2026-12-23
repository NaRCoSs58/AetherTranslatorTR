using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// High-speed deterministic, game-family-aware RPG phrase translator.
    /// Skyrim templates and Fallout compound rules are routed separately; Oblivion uses its own glossary
    /// and does not inherit either game's templates. Full sentences and dialogues are not split word-by-word.
    /// </summary>
    public static class SmartSkyrimPhraseEngine
    {
        private static readonly Dictionary<string, string> Materials = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Iron"] = "Demir",
            ["Banded Iron"] = "Şeritli Demir",
            ["Steel"] = "Çelik",
            ["Steel Plate"] = "Çelik Plaka",
            ["Elven"] = "Elf",
            ["Elven Gilded"] = "Yaldızlı Elf",
            ["Dwarven"] = "Dwemer",
            ["Orcish"] = "Ork",
            ["Glass"] = "Kristal",
            ["Ebony"] = "Abanoz",
            ["Daedric"] = "Daedra",
            ["Dragonbone"] = "Ejderkemiği",
            ["Dragonscale"] = "Ejderha Pulu",
            ["Dragonplate"] = "Ejderha Plaka",
            ["Stalhrim"] = "Stalhrim",
            ["Nordic"] = "Nord",
            ["Ancient Nord"] = "Kadim Nord",
            ["Imperial"] = "İmparatorluk",
            ["Imperial Light"] = "Hafif İmparatorluk",
            ["Imperial Heavy"] = "Ağır İmparatorluk",
            ["Stormcloak"] = "Fırtınapelerin",
            ["Silver"] = "Gümüş",
            ["Gold"] = "Altın",
            ["Leather"] = "Deri",
            ["Hide"] = "Post",
            ["Fur"] = "Kürk",
            ["Studded"] = "Çivili",
            ["Scaled"] = "Pullu",
            ["Chitin"] = "Kitin",
            ["Bonemold"] = "Kemik Kalıp",
            ["Amber"] = "Kehribar",
            ["Madness"] = "Delilik",
            ["Falmer"] = "Yitikelf",
            ["Forsworn"] = "Yeminli",
            ["Nightingale"] = "Bülbül",
            ["Dawnguard"] = "Şafakmuhafızı",
            ["Vampire"] = "Vampir",
            ["Wooden"] = "Ahşap",
            ["Fine"] = "Kaliteli",
            ["Exquisite"] = "Enfes",
            ["Flawless"] = "Kusursuz",
            ["Epic"] = "Destansı",
            ["Legendary"] = "Efsanevi",
            ["Rusty"] = "Paslı",
            ["Honed"] = "Bilenmiş",
            ["Supple"] = "Esnek",
            ["Draugr"] = "Metfun",
            ["Thieves Guild"] = "Hırsızlar Loncası",
            ["Dark Brotherhood"] = "Karanlık Kardeşlik",
            ["Shrouded"] = "Kefenli",
            ["College"] = "Kolej",
            ["Novice"] = "Acemi",
            ["Apprentice"] = "Çırak",
            ["Adept"] = "Kalfa",
            ["Expert"] = "Usta",
            ["Master"] = "Üstat"
        };

        private static readonly Dictionary<string, string> Items = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Sword"] = "Kılıç",
            ["Greatsword"] = "Büyük Kılıç",
            ["Dagger"] = "Hançer",
            ["War Axe"] = "Savaş Baltası",
            ["Battleaxe"] = "Cenkbaltası",
            ["Mace"] = "Gürz",
            ["Warhammer"] = "Savaşbalyozu",
            ["Bow"] = "Yay",
            ["Crossbow"] = "Arbalet",
            ["Arrow"] = "Ok",
            ["Arrows"] = "Oklar",
            ["Bolt"] = "Kısa Ok",
            ["Bolts"] = "Kısa Oklar",
            ["Shield"] = "Kalkan",
            ["Helmet"] = "Miğfer",
            ["Helm"] = "Miğfer",
            ["Armor"] = "Zırh",
            ["Cuirass"] = "Göğüslük",
            ["Boots"] = "Çizmeler",
            ["Gauntlets"] = "Eldiven",
            ["Bracers"] = "Bileklik",
            ["Gloves"] = "Eldiven",
            ["Shoes"] = "Ayakkabı",
            ["Ring"] = "Yüzük",
            ["Amulet"] = "Muska",
            ["Necklace"] = "Kolye",
            ["Circlet"] = "Taç",
            ["Crown"] = "Taç",
            ["Robes"] = "Cübbe",
            ["Robe"] = "Cübbe",
            ["Hood"] = "Kukuleta",
            ["Cloak"] = "Pelerin",
            ["Cape"] = "Pelerin",
            ["Key"] = "Anahtar",
            ["Journal"] = "Günlük",
            ["Note"] = "Not",
            ["Letter"] = "Mektup",
            ["Diary"] = "Günce",
            ["Scroll"] = "Tomar",
            ["Staff"] = "Asa",
            ["Ingot"] = "Külçe",
            ["Ore"] = "Cevher",
            ["Pelt"] = "Post",
            ["Hide"] = "Post",
            ["Leather"] = "Deri",
            ["Leather Strips"] = "Deri Şeritler",
            ["Hammer"] = "Çekiç",
            ["Axe"] = "Balta",
            ["Pickaxe"] = "Kazma",
            ["Woodcutter's Axe"] = "Oduncu Baltası"
        };

        private static readonly Dictionary<string, string> FalloutArmorPrefixes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["T-45"] = "T-45",
            ["T-45d"] = "T-45d",
            ["T-51"] = "T-51",
            ["T-51b"] = "T-51b",
            ["T-60"] = "T-60",
            ["T-65"] = "T-65",
            ["X-01"] = "X-01",
            ["X-02"] = "X-02",
            ["Hellfire"] = "Hellfire",
            ["Excavator"] = "Kazıcı",
            ["Ultracite"] = "Ultrasit",
            ["Raider Power"] = "Akıncı Güç Zırhı",
            ["Combat Armor"] = "Savaş Zırhı",
            ["Heavy Combat Armor"] = "Ağır Savaş Zırhı",
            ["Sturdy Combat Armor"] = "Sağlam Savaş Zırhı",
            ["Leather Armor"] = "Deri Zırh",
            ["Metal Armor"] = "Metal Zırh",
            ["Raider Armor"] = "Akıncı Zırhı",
            ["Synth Armor"] = "Sentetik Zırh",
            ["Marine Armor"] = "Denizci Zırhı",
            ["Secret Service"] = "Gizli Servis"
        };

        private static readonly Dictionary<string, string> FalloutArmorParts = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Helmet"] = "Miğferi",
            ["Torso"] = "Gövde Zırhı",
            ["Chest Piece"] = "Göğüs Zırhı",
            ["Left Arm"] = "Sol Kol",
            ["Right Arm"] = "Sağ Kol",
            ["Left Leg"] = "Sol Bacak",
            ["Right Leg"] = "Sağ Bacak"
        };

        private static readonly Dictionary<string, string> Enchantments = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Fire"] = "Ateş",
            ["Burning"] = "Yakıcı Ateş",
            ["Scorching"] = "Kavurucu Ateş",
            ["Inferno"] = "Cehennem Ateşi",
            ["Flames"] = "Alev",
            ["Frost"] = "Buz",
            ["Chills"] = "Ayaz",
            ["Freezing"] = "Dondurucu Buz",
            ["Blizzard"] = "Tipi",
            ["Shock"] = "Şok",
            ["Sparks"] = "Kıvılcım",
            ["Arcing"] = "Kavisli Şok",
            ["Thunderbolts"] = "Yıldırım",
            ["Lightning"] = "Yıldırım",
            ["Smithing"] = "Demircilik",
            ["Alchemy"] = "Simya",
            ["Enchanting"] = "Tılsımlama",
            ["Destruction"] = "Yıkım",
            ["Restoration"] = "Yenilenme",
            ["Conjuration"] = "Çağrı",
            ["Illusion"] = "Yanılsama",
            ["Alteration"] = "Başkalaşım",
            ["Sneaking"] = "Gizlilik",
            ["Sneak"] = "Gizlilik",
            ["Lockpicking"] = "Kilit Açma",
            ["Pickpocketing"] = "Yankesicilik",
            ["Archery"] = "Okçuluk",
            ["One-Handed"] = "Tek El",
            ["Two-Handed"] = "Çift El",
            ["Heavy Armor"] = "Ağır Zırh",
            ["Light Armor"] = "Hafif Zırh",
            ["Blocking"] = "Engelleme",
            ["Health"] = "Sağlık",
            ["Magicka"] = "Efsun",
            ["Stamina"] = "Kuvvet",
            ["Carry Weight"] = "Taşıma Kapasitesi",
            ["Waterbreathing"] = "Su Altında Nefes",
            ["Muffling"] = "Sessiz Adım",
            ["Haggling"] = "Pazarlık",
            ["Barter"] = "Pazarlık",
            ["Resist Fire"] = "Ateş Direnci",
            ["Resist Frost"] = "Buz Direnci",
            ["Resist Shock"] = "Şok Direnci",
            ["Resist Magic"] = "Büyü Direnci",
            ["Resist Poison"] = "Zehir Direnci",
            ["Resist Disease"] = "Hastalık Direnci",
            ["Soul Snares"] = "Ruh Kapanı",
            ["Soul Stealing"] = "Ruh Çalma",
            ["Soul Trap"] = "Ruh Kapanı",
            ["Turning"] = "Hortlak Püskürtme",
            ["Fear"] = "Korku",
            ["Absorption"] = "Emilim",
            ["Leeching"] = "Sağlık Emme",
            ["Draining"] = "Tüketim",
            ["Healing"] = "İyileşme",
            ["Minor Healing"] = "Küçük İyileşme",
            ["Plentiful Healing"] = "Bol İyileşme",
            ["Vigorous Healing"] = "Güçlü İyileşme",
            ["Extreme Healing"] = "Üstün İyileşme",
            ["Ultimate Healing"] = "Nihai İyileşme",
            ["Minor Magicka"] = "Küçük Efsun",
            ["Plentiful Magicka"] = "Bol Efsun",
            ["Vigorous Magicka"] = "Güçlü Efsun",
            ["Extreme Magicka"] = "Üstün Efsun",
            ["Ultimate Magicka"] = "Nihai Efsun",
            ["Minor Stamina"] = "Küçük Kuvvet",
            ["Plentiful Stamina"] = "Bol Kuvvet",
            ["Vigorous Stamina"] = "Güçlü Kuvvet",
            ["Extreme Stamina"] = "Üstün Kuvvet",
            ["Ultimate Stamina"] = "Nihai Kuvvet",
            ["Invisibility"] = "Görünmezlik",
            ["Paralysis"] = "Felç",
            ["True Shot"] = "Keskin Nişancılık",
            ["Sure Grip"] = "Sağlam Kavrayış",
            ["Knighthood"] = "Şövalyelik",
            ["Peerless"] = "Eşsiz",
            ["Eminent"] = "Seçkin"
        };

        private static readonly Dictionary<string, string> Tiers = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Minor"] = "Küçük",
            ["Lesser"] = "Düşük",
            ["Major"] = "Büyük",
            ["Eminent"] = "Seçkin",
            ["Extreme"] = "Üstün",
            ["Peerless"] = "Eşsiz",
            ["Ultimate"] = "Nihai",
            ["Vigorous"] = "Güçlü",
            ["Plentiful"] = "Bol"
        };

        private static readonly Regex SpellTomeRx = new(@"^Spell Tome:\s*(.+)$", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex PotionRx = new(@"^(Potion|Philter|Draught|Elixir|Solution|Poison) of (.+)$", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex ScrollStaffRx = new(@"^(Scroll|Staff) of (.+)$", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex OfSuffixRx = new(@"^(.+?)\s+of\s+(.+)$", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex FalloutPrefixItemRx = new(@"^(Plan|Recipe|Note|Holotape|Holodisk):\s*(.+)$", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex KeySuffixRx = new(@"^(.+?)\s+Key$", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled);

        public static bool TryTranslate(TranslatableEntry entry, TurkishGlossary glossary, GameFamily family, out string turkish)
        {
            if (glossary.TryContextualMatch(entry, family, out turkish))
                return true;

            if (family is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76)
            {
                if (TryTranslateFalloutCompound(entry.OriginalText, glossary, out turkish))
                    return true;
                turkish = string.Empty;
                return false;
            }

            if (family is GameFamily.OblivionClassic or GameFamily.OblivionRemastered)
            {
                turkish = string.Empty;
                return false;
            }

            if (family == GameFamily.Skyrim)
                return TryTranslate(entry.OriginalText, glossary, out turkish);

            turkish = string.Empty;
            return false;
        }

        public static bool TryTranslate(string source, TurkishGlossary glossary, out string turkish)
        {
            turkish = string.Empty;
            if (string.IsNullOrWhiteSpace(source))
                return false;

            string s = source.Trim();

            if (glossary.TryExactMatch(s, out turkish))
                return true;

            var mTome = SpellTomeRx.Match(s);
            if (mTome.Success)
            {
                string spell = mTome.Groups[1].Value.Trim();
                if (glossary.TryExactMatch(spell, out string trSpell))
                {
                    turkish = $"Büyü Kitabı: {trSpell}";
                    return true;
                }
            }

            var mPot = PotionRx.Match(s);
            if (mPot.Success)
            {
                string containerWord = mPot.Groups[1].Value.ToLowerInvariant() switch
                {
                    "poison" => "Zehri",
                    "elixir" => "Özütü",
                    "philter" => "Şurubu",
                    "draught" => "Karışımı",
                    "solution" => "Solüsyonu",
                    _ => "İksiri"
                };
                string effect = mPot.Groups[2].Value.Trim();
                if (TryTranslateEnchantOrEffect(effect, glossary, out string trEffect))
                {
                    turkish = $"{trEffect} {containerWord}";
                    return true;
                }
            }

            var mScroll = ScrollStaffRx.Match(s);
            if (mScroll.Success)
            {
                string noun = mScroll.Groups[1].Value.Equals("Staff", StringComparison.OrdinalIgnoreCase)
                    ? "Asası"
                    : "Tomarı";
                string inner = mScroll.Groups[2].Value.Trim();
                if (glossary.TryExactMatch(inner, out string trInner) ||
                    TryTranslateEnchantOrEffect(inner, glossary, out trInner))
                {
                    turkish = $"{trInner} {noun}";
                    return true;
                }
            }

            var mOf = OfSuffixRx.Match(s);
            if (mOf.Success)
            {
                string left = mOf.Groups[1].Value.Trim();
                string right = mOf.Groups[2].Value.Trim();
                if (TryTranslateMaterialItem(left, out string trLeft) &&
                    TryTranslateEnchantOrEffect(right, glossary, out string trRight))
                {
                    // "Kıvılcımlar — Dwemer Kılıç" yerine tamlama: "Kıvılcımlar Dwemer Kılıcı".
                    int cut = trLeft.LastIndexOf(' ') + 1;
                    string noun = trLeft[cut..];
                    bool possessed = noun is "Cenkbaltası" or "Baltası" or "Savaşbalyozu" or "Göğüslük";
                    turkish = $"{trRight} {trLeft[..cut]}{(possessed ? noun : TurkishInflector.Transfer(noun, noun, noun, true, true) ?? noun)}";
                    return true;
                }
            }

            var mKey = KeySuffixRx.Match(s);
            if (mKey.Success)
            {
                string place = mKey.Groups[1].Value.Trim();
                if (glossary.TryExactMatch(place, out string trPlace) || Materials.TryGetValue(place, out trPlace!))
                {
                    turkish = $"{trPlace} Anahtarı";
                    return true;
                }
            }

            if (TryTranslateMaterialItem(s, out string trMatItem))
            {
                turkish = trMatItem;
                return true;
            }

            return false;
        }

        private static readonly KeyValuePair<string, string>[] OrderedFalloutPrefixes =
            FalloutArmorPrefixes.OrderByDescending(k => k.Key.Length).ToArray();

        private static readonly KeyValuePair<string, string>[] OrderedFalloutParts =
            FalloutArmorParts.OrderByDescending(k => k.Key.Length).ToArray();

        private static bool TryTranslateFalloutCompound(string source, TurkishGlossary glossary, out string turkish)
        {
            turkish = string.Empty;
            if (string.IsNullOrWhiteSpace(source))
                return false;

            string s = source.Trim();

            var mPrefix = FalloutPrefixItemRx.Match(s);
            if (mPrefix.Success)
            {
                string label = mPrefix.Groups[1].Value.ToLowerInvariant() switch
                {
                    "plan" => "Plan",
                    "recipe" => "Tarif",
                    "note" => "Not",
                    _ => "Kayıt Kaseti"
                };
                string inner = mPrefix.Groups[2].Value.Trim();
                if (glossary.TryExactMatch(inner, out string trInner))
                {
                    turkish = $"{label}: {trInner}";
                    return true;
                }
            }

            foreach (var pref in OrderedFalloutPrefixes)
            {
                if (!s.StartsWith(pref.Key + " ", StringComparison.OrdinalIgnoreCase))
                    continue;

                string rest = s[(pref.Key.Length + 1)..].Trim();
                foreach (var part in OrderedFalloutParts)
                {
                    if (string.Equals(rest, part.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        turkish = $"{pref.Value} {part.Value}";
                        return true;
                    }
                }
            }

            return false;
        }

        private static readonly KeyValuePair<string, string>[] OrderedMaterials =
            Materials.OrderByDescending(k => k.Key.Length).ToArray();

        private static readonly KeyValuePair<string, string>[] OrderedTiers =
            Tiers.OrderByDescending(k => k.Key.Length).ToArray();

        private static bool TryTranslateMaterialItem(string phrase, out string tr)
        {
            tr = string.Empty;
            if (Items.TryGetValue(phrase, out string? singleItem))
            {
                tr = singleItem;
                return true;
            }

            foreach (var mat in OrderedMaterials)
            {
                if (phrase.StartsWith(mat.Key + " ", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = phrase[(mat.Key.Length + 1)..].Trim();
                    if (Items.TryGetValue(rest, out string? itemTr))
                    {
                        tr = $"{mat.Value} {itemTr}";
                        return true;
                    }
                    if (TryTranslateMaterialItem(rest, out string innerTr))
                    {
                        tr = $"{mat.Value} {innerTr}";
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryTranslateEnchantOrEffect(string phrase, TurkishGlossary glossary, out string tr)
        {
            if (glossary.TryExactMatch(phrase, out tr))
                return true;

            if (Enchantments.TryGetValue(phrase, out string? ench))
            {
                tr = ench;
                return true;
            }

            foreach (var tier in OrderedTiers)
            {
                if (phrase.StartsWith(tier.Key + " ", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = phrase[(tier.Key.Length + 1)..].Trim();
                    if (glossary.TryExactMatch(rest, out string restTr) ||
                        Enchantments.TryGetValue(rest, out restTr!))
                    {
                        tr = $"{tier.Value} {restTr}";
                        return true;
                    }
                }
            }

            tr = string.Empty;
            return false;
        }
    }
}
