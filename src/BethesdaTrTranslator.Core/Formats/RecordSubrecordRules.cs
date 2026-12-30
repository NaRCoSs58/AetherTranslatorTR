using System;
using System.Collections.Generic;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// Strict context-aware whitelist of Bethesda record/subrecord pairs based on xTranslator
    /// SkyrimSE / Fallout4 _recorddefs.txt. Excludes EDID, mesh paths, binary fields, and WOOP:FULL (Dovahzul).
    /// </summary>
    public static class RecordSubrecordRules
    {
        private static readonly HashSet<string> SafeUniversalFullTypes = new(StringComparer.Ordinal)
        {
            "ACTI", "ALCH", "AMMO", "APPA", "ARMO", "AVIF", "BOOK", "BPTD", "BSGN",
            "CELL", "CLAS", "CLOT", "CONT", "CREA", "DIAL", "DOOR", "ENCH", "EXPL", "EYES",
            "FACT", "FLOR", "FURN", "HAZD", "HDPT", "INGR", "KEYM", "LIGH", "LCTN", "CMPO", "OMOD",
            "LSCR", "LVLI", "MESG", "MGEF", "MISC", "MSTT", "NOTE", "NPC_", "PERK", "PROJ",
            "QUST", "RACE", "REFR", "REGN", "SCRL", "SGST", "SHOU", "SLGM", "SNCT",
            "SPEL", "STAT", "TACT", "TERM", "TREE", "WATR", "WEAP", "WRLD",
            // Oblivion / Fallout 3 / New Vegas hair names and New Vegas-only records (challenges, weapon mods, recipes,
            // reputations, caravan cards/decks, casino chips/currency, ammo effects).
            "HAIR", "CHAL", "IMOD", "RCPE", "RCCT", "REPU", "CMNY", "CCRD", "CDCK", "CSNO", "CHIP", "AMEF",
            // Fallout 4: CLFM = paint/settlement color names (FULL lstrings verified in Fallout4.esm).
            "CLFM",
            // Fallout 4: keyword (mod slot / workshop filter), form list and static collection names shown in the workbench menus.
            "KYWD", "FLST", "SCOL"
            // NOTE: WOOP:FULL is intentionally excluded because it holds Dovahzul Dragon Shout words (e.g. Fus, Ro, Dah).
            // WOOP:TNAM holds the English meaning ("Force") and IS translated below.
        };

        private static readonly HashSet<string> SafeDescTypes = new(StringComparer.Ordinal)
        {
            "ALCH", "AMMO", "ARMO", "AVIF", "BOOK", "BSGN", "CLAS", "CLOT", "ENCH",
            "FACT", "LSCR", "MESG", "MGEF", "MISC", "OMOD", "PERK", "QUST", "RACE",
            "SCRL", "SHOU", "SKIL", "SPEL", "WEAP", "WOOP", "TERM", "CHAL", "IMOD",
            // Fallout 4: workshop recipe (COBJ) description shown in the build menu.
            "COBJ"
        };

        private static readonly HashSet<string> SafeRnamTypes = new(StringComparer.Ordinal)
        {
            // RACE:RNAM metin değil, zırh ırkının kayıt numarasıdır; yazılırsa ırk bozulur.
            "ACTI", "DOOR", "FLOR", "TERM"
        };

        private static readonly HashSet<string> AllRelevantRecordTypes = new(StringComparer.Ordinal)
        {
            "ACTI", "ALCH", "AMMO", "APPA", "ARMO", "AVIF", "BOOK", "BPTD", "BSGN",
            "CELL", "CLAS", "CLOT", "CONT", "CREA", "DIAL", "DOOR", "ENCH", "EXPL", "EYES",
            "FACT", "FLOR", "FURN", "GMST", "HAZD", "HDPT", "INFO", "INGR", "INNR",
            "KEYM", "LIGH", "LCTN", "CMPO", "OMOD", "LSCR", "LVLI", "MESG", "MGEF", "MISC", "MSTT", "NOTE", "NPC_", "PERK",
            "PROJ", "QUST", "RACE", "REFR", "REGN", "SCRL", "SGST", "SHOU", "SKIL", "SLGM", "SNCT",
            "SPEL", "STAT", "TACT", "TERM", "TREE", "WATR", "WEAP", "WOOP", "WRLD",
            "HAIR", "CHAL", "IMOD", "RCPE", "RCCT", "REPU", "CMNY", "CCRD", "CDCK", "CSNO", "CHIP", "AMEF", "CLFM", "COBJ",
            "KYWD", "FLST", "SCOL", "ACHR", "ACRE"
        };

        public static bool IsRelevantRecordType(string recordType) =>
            AllRelevantRecordTypes.Contains(recordType);

        public static bool TryGetTextSourceKind(
            string recordType,
            string subrecordType,
            string? editorId,
            out TextSourceKind sourceKind)
        {
            sourceKind = TextSourceKind.StringsFile;

            if (subrecordType == "EDID" || subrecordType == "MODL" || subrecordType == "ICON" ||
                subrecordType == "MICO" || subrecordType == "VMAD" || subrecordType == "SCTX")
                return false;

            // Never translate Dovahzul Dragon Word of Power (WOOP:FULL)
            if (recordType == "WOOP" && subrecordType == "FULL")
                return false;

            if (subrecordType == "FULL" && SafeUniversalFullTypes.Contains(recordType))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "ATTX")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            // New Vegas: activation prompt ("Search Corpse"), VATS special attack name and the "dumb" (low skill) dialogue prompt.
            if ((subrecordType == "XATO" && recordType is "REFR" or "ACTI" or "ACHR" or "ACRE") ||
                (subrecordType == "VANM" && recordType == "WEAP") ||
                (subrecordType == "QNAM" && recordType == "AMMO") || // sayaçtaki kısa cephane adı ("Bulk", "Opt.")
                (subrecordType == "TDUM" && recordType == "DIAL"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "SHRT" && (recordType == "NPC_" || recordType == "FACT" || recordType == "MESG"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "ITXT" && (recordType == "MESG" || recordType == "TERM"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "NNAM" && (recordType == "QUST" || recordType == "MESG"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "TNAM" && (recordType == "WOOP" || recordType == "NOTE") /* LSCR:TNAM kayıt numarasıdır */)
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "RDMP" && recordType == "REGN")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "BPTN" && recordType == "BPTD")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if ((subrecordType == "MNAM" || subrecordType == "FNAM") && recordType == "FACT")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "EPF2" && recordType == "PERK")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "RNAM" && SafeRnamTypes.Contains(recordType))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "RNAM" && recordType == "INFO")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "NAM1" && recordType == "INFO")
            {
                sourceKind = TextSourceKind.IlStringsFile;
                return true;
            }

            if (subrecordType == "DESC" && recordType == "LSCR")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "DESC" && SafeDescTypes.Contains(recordType))
            {
                sourceKind = TextSourceKind.DlStringsFile;
                return true;
            }

            if (subrecordType == "CNAM" && (recordType == "BOOK" || recordType == "QUST"))
            {
                sourceKind = TextSourceKind.DlStringsFile;
                return true;
            }

            if (subrecordType == "CNAM" && recordType == "DOOR")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "DNAM" && (recordType == "MGEF" || recordType == "ALCH"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            // Fallout 4 Terminal & Race & Ammo/Door/Avif subrecords
            if (recordType == "TERM" && (subrecordType == "BTXT" || subrecordType == "UNAM" || subrecordType == "WNAM" || subrecordType == "NAM0"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (recordType == "RACE" && (subrecordType == "FMRN" || subrecordType == "TTGP" || subrecordType == "MPPN"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "ONAM" && (recordType == "AMMO" || recordType == "LVLI" || recordType == "DOOR"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (recordType == "SKIL" && (subrecordType == "ANAM" || subrecordType == "JNAM" || subrecordType == "ENAM" || subrecordType == "MNAM"))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "ANAM" && recordType == "AVIF")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "WNAM" && recordType == "INNR")
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            if (subrecordType == "DATA" && recordType == "GMST" &&
                !string.IsNullOrEmpty(editorId) &&
                (editorId[0] == 's' || editorId[0] == 'S'))
            {
                sourceKind = TextSourceKind.StringsFile;
                return true;
            }

            return false;
        }
    }
}
