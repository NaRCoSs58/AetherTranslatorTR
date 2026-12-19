using System;
using System.Collections.Generic;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Radio text guard for FO3/FNV/FO4. Radio text lives in ACTI/TACT:FULL (station/receiver names),
    /// DIAL:FULL, INFO:NAM1 (DJ subtitles) and MESG (help/display). Audio records and paths must never be translated.
    /// </summary>
    public static class RadioTextRules
    {
        private static readonly HashSet<string> AudioRecordTypes = new(StringComparer.Ordinal)
        {
            "SOUN", "SNDR", "MUST", "MUSC", "SOPM", "ASPC"
        };

        // RADR = radio receiver data (binary), never text.
        private static readonly HashSet<string> NonTextSubrecords = new(StringComparer.Ordinal)
        {
            "RADR", "SNDD", "SNAM", "FNAM", "ANAM", "CNAM"
        };

        public static bool IsAudioRecord(string recordType) => AudioRecordTypes.Contains(recordType);

        public static bool IsNonTextRadioSubrecord(string recordType, string subrecordType) =>
            subrecordType == "RADR" || (AudioRecordTypes.Contains(recordType) && NonTextSubrecords.Contains(subrecordType));

        /// <summary>True for strings that are sound/music file names or paths (wav/mp3/ogg/xwm/fuz/lip), not display text.</summary>
        public static bool LooksLikeAudioPath(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var t = text.Trim();
            string[] ext = { ".wav", ".mp3", ".ogg", ".xwm", ".fuz", ".lip", ".fxp" };
            foreach (var e in ext)
                if (t.EndsWith(e, StringComparison.OrdinalIgnoreCase)) return true;
            return t.StartsWith("Sound\\", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("Music\\", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("Data\\", StringComparison.OrdinalIgnoreCase);
        }
    }
}
