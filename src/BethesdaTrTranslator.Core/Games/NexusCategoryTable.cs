using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>
    /// Skyrim Special Edition Nexus category ids → names (taken from Vortex's own category table) and a Turkish label.
    /// Used only when Vortex/MO2 did not store the name. No network.
    /// </summary>
    public static class NexusCategoryTable
    {
        private static readonly Dictionary<int, (string En, string Tr)> SkyrimSe = new()
        {
            [20] = ("Skyrim Special Edition", "Genel"),
            [22] = ("Buildings", "Yapılar"),
            [24] = ("Gameplay", "Oynanış"),
            [25] = ("Guilds/Factions", "Loncalar/Gruplar"),
            [26] = ("Body, Face, and Hair", "Vücut, Yüz ve Saç"),
            [27] = ("Items and Objects - Player", "Eşyalar - Oyuncu"),
            [28] = ("Miscellaneous", "Çeşitli"),
            [29] = ("Models and Textures", "Modeller ve Dokular"),
            [33] = ("NPC", "NPC"),
            [34] = ("Races, Classes, and Birthsigns", "Irklar ve Sınıflar"),
            [35] = ("Quests and Adventures", "Görevler ve Maceralar"),
            [36] = ("Weapons and Armour", "Silah ve Zırh"),
            [39] = ("Utilities", "Araçlar"),
            [40] = ("Cheats and God items", "Hileler ve Tanrı Eşyaları"),
            [42] = ("User Interface", "Kullanıcı Arayüzü"),
            [43] = ("Save Games", "Kayıt Dosyaları"),
            [51] = ("Animation", "Animasyon"),
            [53] = ("Cities, Towns, Villages, and Hamlets", "Şehirler ve Köyler"),
            [54] = ("Armour", "Zırh"),
            [55] = ("Weapons", "Silahlar"),
            [60] = ("Clothing and Accessories", "Giysi ve Aksesuar"),
            [62] = ("Visuals and Graphics", "Görsel ve Grafik"),
            [65] = ("Followers & Companions - Creatures", "Yoldaşlar - Yaratıklar"),
            [67] = ("Player homes", "Oyuncu Evleri"),
            [73] = ("Skills and Leveling", "Yetenek ve Seviye"),
            [74] = ("Environmental", "Çevre"),
            [75] = ("Magic - Spells & Enchantments", "Büyü - Büyüler ve Efsunlar"),
            [76] = ("Stealth", "Gizlilik"),
            [77] = ("Combat", "Savaş"),
            [78] = ("Immersion", "Gerçekçilik"),
            [79] = ("Overhauls", "Kapsamlı Değişiklikler"),
            [82] = ("Modders Resources", "Modcu Kaynakları"),
            [83] = ("Creatures and Mounts", "Yaratıklar ve Binekler"),
            [84] = ("Patches", "Yamalar"),
            [85] = ("Items and Objects - World", "Eşyalar - Dünya"),
            [88] = ("Dungeons", "Zindanlar"),
            [89] = ("Locations -  New", "Yeni Mekânlar"),
            [90] = ("Locations - Vanilla", "Mevcut Mekânlar"),
            [92] = ("Collectables, Treasure Hunts, and Puzzles", "Koleksiyon ve Bulmacalar"),
            [93] = ("Magic - Gameplay", "Büyü - Oynanış"),
            [94] = ("Alchemy", "Simya"),
            [95] = ("Bug Fixes", "Hata Düzeltmeleri"),
            [96] = ("Followers & Companions", "Yoldaşlar"),
            [97] = ("Presets - ENB and ReShade", "ENB/ReShade Ayarları"),
            [100] = ("Crafting", "Üretim"),
            [103] = ("Armour - Shields", "Kalkanlar"),
            [104] = ("Shouts", "Bağırışlar"),
            [108] = ("VR", "VR"),
            [110] = ("Audio", "Ses"),
        };

        /// <summary>Categories whose mods never carry player-visible text (animations, ENB/ReShade presets, save files).</summary>
        private static readonly HashSet<int> NonTextIds = new() { 43, 51, 97 };

        private static readonly Regex NonTextNameRx = new(
            @"\b(save\s*games?|animations?|enb|reshade|skeletons?|presets?\s*-\s*enb)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // ---- Fallout 4 -----------------------------------------------------------------------------------------
        // Nexus' Fallout 4 category ids differ from Skyrim's and were not verified offline, so Fallout 4 never maps an
        // id to a name by id. The name comes from Vortex / MO2 (stored English name); only the Turkish label is looked
        // up here, by English name. Ids >= 9000 are our own keyword-guess ids (never real Nexus ids).

        /// <summary>True for the Vortex / Nexus domains of Fallout 4 ("fallout4", "fallout4vr").</summary>
        public static bool IsFallout4Domain(string? gameDomain) =>
            !string.IsNullOrEmpty(gameDomain) && gameDomain.StartsWith("fallout4", System.StringComparison.OrdinalIgnoreCase);

        private static readonly Dictionary<string, string> Fallout4NameTr = new(System.StringComparer.OrdinalIgnoreCase)
        {
            ["Fallout 4"] = "Genel",
            ["Armour"] = "Zırh", ["Armor"] = "Zırh",
            ["Weapons"] = "Silahlar",
            ["Weapons and Armour"] = "Silah ve Zırh", ["Weapons and Armor"] = "Silah ve Zırh",
            ["Power Armour"] = "Güç Zırhı", ["Power Armor"] = "Güç Zırhı",
            ["Settlements"] = "Yerleşimler",
            ["Quests and Adventures"] = "Görevler ve Maceralar",
            ["Companions"] = "Yoldaşlar", ["Followers & Companions"] = "Yoldaşlar", ["Followers and Companions"] = "Yoldaşlar",
            ["NPC"] = "NPC",
            ["Gameplay"] = "Oynanış", ["Gameplay Effects and Changes"] = "Oynanış Etkileri ve Değişiklikleri",
            ["Visuals and Graphics"] = "Görsel ve Grafik",
            ["Animation"] = "Animasyon", ["Animations"] = "Animasyon",
            ["Models and Textures"] = "Modeller ve Dokular",
            ["Sound FX"] = "Ses Efektleri", ["Music"] = "Müzik", ["Audio"] = "Ses", ["Music and Sound"] = "Müzik ve Ses",
            ["User Interface"] = "Kullanıcı Arayüzü",
            ["Utilities"] = "Araçlar",
            ["Modders Resources"] = "Modcu Kaynakları", ["Modder's Resources"] = "Modcu Kaynakları",
            ["Miscellaneous"] = "Çeşitli",
            ["Cheats"] = "Hileler", ["Cheats and God items"] = "Hileler ve Tanrı Eşyaları",
            ["Clothing"] = "Giysiler", ["Clothing and Accessories"] = "Giysi ve Aksesuar",
            ["Crafting"] = "Üretim",
            ["Creatures"] = "Yaratıklar", ["Creatures and Mounts"] = "Yaratıklar ve Binekler",
            ["Body, Face, and Hair"] = "Vücut, Yüz ve Saç", ["Hair and Face"] = "Saç ve Yüz",
            ["Locations"] = "Mekânlar", ["Locations - New"] = "Yeni Mekânlar", ["Locations - Vanilla"] = "Mevcut Mekânlar",
            ["Overhauls"] = "Kapsamlı Değişiklikler",
            ["Player Homes"] = "Oyuncu Evleri", ["Player homes"] = "Oyuncu Evleri",
            ["Vehicles"] = "Taşıtlar",
            ["Bug Fixes"] = "Hata Düzeltmeleri",
            ["Patches"] = "Yamalar",
            ["Save Games"] = "Kayıt Dosyaları", ["Saves"] = "Kayıt Dosyaları",
            ["Skins"] = "Görünümler",
            ["Items"] = "Eşyalar", ["Items and Objects - World"] = "Eşyalar - Dünya", ["Items and Objects - Player"] = "Eşyalar - Oyuncu",
            ["Buildings"] = "Yapılar",
            ["Presets - ENB and ReShade"] = "ENB/ReShade Ayarları",
            ["Skills and Leveling"] = "Yetenek ve Seviye",
            ["Collectables, Treasure Hunts, and Puzzles"] = "Koleksiyon ve Bulmacalar",
            ["VR"] = "VR",
        };

        // Own guess ids (>= 9000) for Fallout 4 mods without a stored category.
        private static readonly Dictionary<int, (string En, string Tr)> Fallout4Guess = new()
        {
            [9001] = ("Settlements", "Yerleşimler"),
            [9002] = ("Quests and Adventures", "Görevler ve Maceralar"),
            [9003] = ("Weapons", "Silahlar"),
            [9004] = ("Armour", "Zırh"),
            [9005] = ("Power Armour", "Güç Zırhı"),
            [9006] = ("Companions", "Yoldaşlar"),
            [9007] = ("User Interface", "Kullanıcı Arayüzü"),
            [9008] = ("Cheats", "Hileler"),
            [9009] = ("Crafting", "Üretim"),
            [9010] = ("Gameplay", "Oynanış"),
            [9011] = ("Bug Fixes", "Hata Düzeltmeleri"),
            [9012] = ("Player Homes", "Oyuncu Evleri"),
            [9013] = ("Creatures", "Yaratıklar"),
        };

        private static readonly (Regex Rx, int Id)[] Fallout4Guesses =
        {
            (new Regex(@"\b(settlements?|workshop|prefab\w*|build(ing)?\s*(kit|pack)|placeable|scrap\s*everything)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9001),
            (new Regex(@"\b(power\s*armou?r|x-?01|hellfire|raider\s*power)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9005),
            (new Regex(@"\b(quests?|adventure|story|expansion|dlc)s?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9002),
            (new Regex(@"\b(ui|hud|menu|pip-?boy|subtitles?|interface|mcm|looks\s*menu|font)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9007),
            (new Regex(@"\b(weapons?|guns?|rifles?|pistols?|shotguns?|lasers?|plasma|miniguns?|swords?|blades?|grenades?|ammo|crossbow)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9003),
            (new Regex(@"\b(armou?rs?|outfits?|clothes|clothing|helmets?|masks?|hats?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9004),
            (new Regex(@"\b(companions?|followers?|dogmeat|nick\s*valentine|piper|cait|curie|codsworth)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9006),
            (new Regex(@"\b(cheats?|god\s*mode|unlimited|infinite)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9008),
            (new Regex(@"\b(crafting|recipes?|workbench|chems?|cooking)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9009),
            (new Regex(@"\b(perks?|levell?ing|skills?|survival|needs|carry\s*weight)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9010),
            (new Regex(@"\b(fix(es)?|bugs?|unofficial\s*patch)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9011),
            (new Regex(@"\b(homes?|house|vault|apartment|penthouse|hideout)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9012),
            (new Regex(@"\b(creatures?|mutants?|deathclaws?|dogs?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 9013),
        };

        public static string EnglishName(int id, string? gameDomain = null)
        {
            if (Fallout4Guess.TryGetValue(id, out var g)) return g.En;
            if (IsFallout4Domain(gameDomain)) return string.Empty; // Skyrim ids mean something else in Fallout 4
            return SkyrimSe.TryGetValue(id, out var n) ? n.En : string.Empty;
        }

        public static string TurkishName(int id, string englishFallback = "", string? gameDomain = null)
        {
            if (Fallout4Guess.TryGetValue(id, out var g)) return g.Tr;
            if (IsFallout4Domain(gameDomain))
                return !string.IsNullOrWhiteSpace(englishFallback) && Fallout4NameTr.TryGetValue(englishFallback.Trim().TrimEnd(',').Trim(), out string? trName)
                    ? trName : englishFallback;
            if (SkyrimSe.TryGetValue(id, out var n)) return n.Tr;
            foreach (var v in SkyrimSe.Values)
                if (string.Equals(v.En, englishFallback, System.StringComparison.OrdinalIgnoreCase)) return v.Tr;
            return englishFallback;
        }

        public static bool IsNonTextCategory(int id, string name, string? gameDomain = null) =>
            (!IsFallout4Domain(gameDomain) && NonTextIds.Contains(id)) || (!string.IsNullOrWhiteSpace(name) && NonTextNameRx.IsMatch(name));

        // Keyword guesses for mods with no stored category (marked as "tahmin" in the UI).
        private static readonly (Regex Rx, int Id)[] Guesses =
        {
            (new Regex(@"\b(skse|script\s*extender|address\s*library|framework|engine\s*fixes|dll|plugin\s*loader|preloader|bees|imgui)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 82),
            (new Regex(@"\b(ui|hud|menu|mcm|subtitles?|skyui|interface)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 42),
            (new Regex(@"\b(quest|reward|adventure)s?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 35),
            (new Regex(@"\b(spell|enchant\w*|magic|aura|blessing|soul\s*gems?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 75),
            (new Regex(@"\b(shouts?|dragon\s*claws?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 104),
            (new Regex(@"\b(weapons?|swords?|bows?|crossbows?|arrows?|rod)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 55),
            (new Regex(@"\b(armou?r|shields?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 54),
            (new Regex(@"\b(home|house|residence|shack|castle)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 67),
            (new Regex(@"\b(cheat|god|unlimited|infinite|infinium|cost\s*zero|charge)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 40),
            (new Regex(@"\b(crafting|smithing|supplies)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 100),
            (new Regex(@"\b(training|skills?|perks?|level\w*|carry\s*weight)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 73),
            (new Regex(@"\b(follower|companion|cattle|summon)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 96),
            (new Regex(@"\b(bypass|fix(es)?)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 95),
            (new Regex(@"\b(fishing)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), 24),
        };

        /// <summary>Best-effort category id from name/description keywords; 0 if nothing matches.</summary>
        public static int Guess(string text, string? gameDomain = null)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            foreach (var (rx, id) in IsFallout4Domain(gameDomain) ? Fallout4Guesses : Guesses)
                if (rx.IsMatch(text)) return id;
            return 0;
        }
    }
}
