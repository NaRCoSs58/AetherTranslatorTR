using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Decides whether a unique character's name stays in its original form.
    /// A candidate (see <see cref="Formats.CharacterNameRules"/>) is kept only when it contains at least one
    /// proper-name token. Names built solely from generic role/title words ("Imperial Captain",
    /// "Bandit Chief", "Old Woman") are titles, not names, and are translated.
    /// </summary>
    public static class CharacterNameGuard
    {
        private static readonly Regex WordRx = new(@"[\p{L}][\p{L}'\-]*", RegexOptions.Compiled);

        private static readonly HashSet<string> GenericTitleWords = new(StringComparer.OrdinalIgnoreCase)
        {
            // articles / connectors
            "the", "of", "a", "an", "and", "in", "at", "from",
            // descriptors
            "old", "young", "elder", "little", "big", "great", "greater", "lesser", "high", "low", "dark",
            "wood", "mad", "drunk", "lost", "unknown", "mysterious", "hooded", "masked", "wounded", "dead",
            "frightened", "scared", "angry", "strange", "first", "second", "third", "new", "former",
            // people
            "man", "woman", "boy", "girl", "child", "kid", "person", "stranger", "voice", "citizen", "villager",
            "townsperson", "resident", "refugee", "survivor", "settler", "traveler", "traveller", "pilgrim",
            "beggar", "farmer", "farmhand", "miner", "lumberjack", "fisherman", "hunter", "huntress", "trapper",
            "merchant", "trader", "vendor", "shopkeeper", "innkeeper", "bartender", "barkeep", "cook", "servant",
            "maid", "steward", "housecarl", "courier", "messenger", "bard", "smith", "blacksmith", "apprentice",
            "adept", "expert", "master", "student", "scholar", "scribe", "priest", "priestess", "monk", "acolyte",
            "initiate", "cultist", "worshipper", "prisoner", "captive", "slave", "thrall", "guest", "patron",
            "doctor", "scientist", "engineer", "mechanic", "worker", "laborer", "caravan", "guide", "patient",
            // ranks / roles
            "jarl", "thane", "lord", "lady", "king", "queen", "prince", "princess", "emperor", "empress",
            "general", "legate", "captain", "commander", "lieutenant", "sergeant", "corporal", "officer",
            "soldier", "legionnaire", "legionary", "guard", "guardsman", "sentry", "sentinel", "watchman",
            "scout", "warrior", "fighter", "knight", "paladin", "champion", "chief", "chieftain", "leader",
            "boss", "warlord", "elite", "veteran", "recruit", "trooper", "ranger", "mercenary", "sellsword",
            "bodyguard", "assassin", "thief", "bandit", "outlaw", "thug", "marauder", "plunderer", "highwayman",
            "raider", "gunner", "scavenger", "slaver", "mage", "wizard", "sorcerer", "sorceress", "witch",
            "warlock", "necromancer", "conjurer", "illusionist", "spellsword", "battlemage", "nightblade",
            "agent", "spy", "overseer", "mayor", "sheriff", "deputy", "judge", "warden", "keeper", "custodian",
            "minuteman", "minutemen", "regulator",
            // factions / races / peoples used as generic labels
            "imperial", "stormcloak", "thalmor", "forsworn", "nord", "breton", "redguard", "orc", "orcish",
            "khajiit", "argonian", "altmer", "bosmer", "dunmer", "elf", "elven", "dwarf", "dwarven", "human",
            "legion", "brotherhood", "enclave", "institute", "railroad", "vault", "dweller", "wastelander",
            "silver", "hand", "vigilant", "dawnguard", "volkihar", "companion", "companions", "guild",
            // creatures / monsters used as NPC_ names
            "dragon", "draugr", "skeleton", "zombie", "ghost", "spirit", "shade", "wraith", "vampire",
            "werewolf", "werebear", "troll", "giant", "spider", "wolf", "bear", "skeever", "falmer", "spriggan",
            "hagraven", "atronach", "dremora", "daedra", "ghoul", "feral", "mutant", "super", "synth",
            "deathclaw", "robot", "protectron", "assaultron", "eyebot", "mister", "handy", "gutsy",
            "dog", "hound", "horse", "chicken", "cow", "goat",
            // descriptors / creature words seen on unique actors in the real game data
            "armored", "ghostly", "apparition", "sphere", "centurion", "animunculus", "mudcrab", "guardian",
            "reclamation", "demented", "manic", "foul", "relentless", "putrid", "laborer"
        };

        public static bool ContainsProperNameToken(string text) => ContainsProperNameToken(text, null);

        /// <summary>
        /// A token is generic when it is a known role/creature word or when the glossary translates it to something
        /// different (so "Mudcrab" is a creature while "Hadvar" → "Hadvar" stays a name).
        /// </summary>
        public static bool ContainsProperNameToken(string text, TurkishGlossary? glossary)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            if (IsTranslatedByGlossary(text.Trim(), glossary))
                return false;

            foreach (Match m in WordRx.Matches(text))
            {
                string w = m.Value.Trim('\'', '-');
                if (w.Length == 0) continue;
                if (w.Contains('\'')) return true;              // J'zargo, M'aiq
                if (w.Contains('-'))
                {
                    foreach (string part in w.Split('-', StringSplitOptions.RemoveEmptyEntries))
                        if (!IsGenericToken(part, glossary)) return true;
                    continue;
                }
                if (!IsGenericToken(w, glossary)) return true;
            }
            return false;
        }

        private static bool IsGenericToken(string token, TurkishGlossary? glossary) =>
            GenericTitleWords.Contains(token) || IsTranslatedByGlossary(token, glossary);

        private static bool IsTranslatedByGlossary(string term, TurkishGlossary? glossary) =>
            glossary != null &&
            glossary.TryExactMatch(term, out string tr) &&
            !string.Equals(tr?.Trim(), term, StringComparison.OrdinalIgnoreCase);

        public static bool ShouldKeepOriginal(TranslatableEntry entry, TranslationOptions options, TurkishGlossary? glossary = null) =>
            options.ProtectCharacterNames &&
            entry.IsCharacterNameCandidate &&
            ContainsProperNameToken(entry.OriginalText, glossary);
    }
}
