using System;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// Record-level rules for recognising unique character names in NPC_ records.
    /// Skyrim and Fallout 4 store a "Unique" bit (0x20) in the NPC_ ACBS flags.
    /// Fallout 3, New Vegas and Oblivion have no such bit, so a name used by exactly one NPC_
    /// record in the plugin is treated as a unique character instead (generic NPCs such as
    /// "Raider" are defined by many records).
    /// </summary>
    public static class CharacterNameRules
    {
        public const uint AcbsUniqueFlag = 0x00000020;

        public static bool GameHasUniqueActorFlag(GameType? gameType) => gameType switch
        {
            GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic => false,
            _ => true
        };

        public static bool IsNameSubrecord(string recordType, string subrecordType) =>
            recordType == "NPC_" && (subrecordType == "FULL" || subrecordType == "SHRT");

        public static bool HasUniqueFlag(byte[]? acbs) =>
            acbs != null && acbs.Length >= 4 && (BitConverter.ToUInt32(acbs, 0) & AcbsUniqueFlag) != 0;
    }
}
