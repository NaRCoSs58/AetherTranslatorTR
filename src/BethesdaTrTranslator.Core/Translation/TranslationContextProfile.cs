using System.Linq;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation;

public static class TranslationContextProfile
{
    public enum LiteraryBookGenre
    {
        GeneralFantasy,
        HistoryOrChronicle,
        ReligionOrMyth,
        Poetry,
        DiaryOrLetter,
        MagicResearch
    }

    public static LiteraryBookGenre ClassifyLiteraryBook(string? source)
    {
        string text = (source ?? string.Empty).ToLowerInvariant();
        if (ContainsAny(text, "spell", "incantation", "arcane", "conjuration", "alchemy", "research", "experiment", "ritual"))
            return LiteraryBookGenre.MagicResearch;
        if (ContainsAny(text, "prayer", "temple", "divine", "worship", "prophet", "saint", "daedra", "aedra", "god"))
            return LiteraryBookGenre.ReligionOrMyth;
        if (ContainsAny(text, "dear", "my journal", "my diary", "today i", "yours sincerely", "dearest", "to my friend"))
            return LiteraryBookGenre.DiaryOrLetter;
        if (ContainsAny(text, "chronicle", "annals", "history of", "year of", "reign of", "emperor", "dynasty", "record of"))
            return LiteraryBookGenre.HistoryOrChronicle;
        if (ContainsAny(text, "verse", "rhyme", "poem", "poetry", "stanza", "ballad", "ode to", "song of"))
            return LiteraryBookGenre.Poetry;
        return LiteraryBookGenre.GeneralFantasy;
    }

    public static bool PreservesBookParagraphs(string source, string translated) =>
        CountBreaks(source) == CountBreaks(translated);

    public static bool IsLiteraryBookSupported(GameFamily family) => family is
        GameFamily.Skyrim or GameFamily.OblivionClassic or GameFamily.OblivionRemastered;

    public static bool IsFalloutNoteSupported(GameFamily family) => family is
        GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76;

    private static int CountBreaks(string text)
    {
        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                count++;
                if (i + 1 < text.Length && text[i + 1] == '\n') i++;
            }
            else if (text[i] == '\n') count++;
        }
        return count;
    }

    public static string Build(string? characterProfile, bool literaryBook, GameFamily family,
        LiteraryBookGenre genre = LiteraryBookGenre.GeneralFantasy, bool falloutNote = false)
    {
        string voice = characterProfile switch
        {
            "Heroic" when family is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76
                => "Use a resolute post-apocalyptic survivor voice, not fantasy diction.",
            "Heroic" => "Use a dignified, courageous setting-appropriate heroic voice.",
            "Formal" when family is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76
                => "Use measured military, technical, or administrative Turkish as the speaker requires.",
            "Formal" => "Use formal, measured, historically appropriate Turkish.",
            "Colloquial" when family is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76
                => "Use natural post-apocalyptic conversational Turkish and preserve each character's voice.",
            "Colloquial" => "Use natural, restrained conversational Turkish.",
            _ => string.Empty
        };
        bool useLiteraryProfile = literaryBook && IsLiteraryBookSupported(family);
        bool useFalloutNoteProfile = falloutNote && IsFalloutNoteSupported(family);
        string literature = useLiteraryProfile
            ? $"This is an in-game book. Preserve meaning, literary register, paragraph and line structure, and all markup; do not invent text. Keep this game's terminology consistent. {GenreInstruction(genre)}"
            : useFalloutNoteProfile
                ? "This is an in-game Fallout note, notepad, diary, holotape transcript, or terminal entry. Preserve personal or technical register, paragraph and line breaks, and formatting tags; do not invent text."
                : string.Empty;
        string game = family switch
        {
            GameFamily.Skyrim => "Context: The Elder Scrolls V: Skyrim. Use Skyrim-specific Tamrielic and Dovahzul lore terminology; preserve technical tags.",
            GameFamily.OblivionClassic => "Context: The Elder Scrolls IV: Oblivion Classic (2006), Cyrodiil and the TES4 era. Use its own terminology; do not assume Skyrim-specific wording.",
            GameFamily.OblivionRemastered => "Context: The Elder Scrolls IV: Oblivion Remastered (2025). Use Remastered terminology and preserve its separate game context.",
            GameFamily.Fallout3 => "Context: Fallout 3 and the Capital Wasteland. Use post-nuclear science-fiction, Vault-Tec, technology, weapon, robot, terminal, quest, and character terminology.",
            GameFamily.FalloutNV => "Context: Fallout: New Vegas and the Mojave. Use post-nuclear science-fiction, NCR, Legion, technology, weapon, robot, terminal, quest, and character terminology.",
            GameFamily.Fallout4 => "Context: Fallout 4 and the Commonwealth. Use post-nuclear science-fiction, technology, weapon, robot, terminal, quest, and character terminology.",
            GameFamily.Fallout76 => "Context: Fallout 76 and Appalachia. Use post-nuclear science-fiction, technology, weapon, robot, terminal, quest, and character terminology.",
            _ => "Translate into Turkish while preserving technical tags."
        };
        const string quality = "Translate the intended meaning into fluent, natural Turkish for this game's genre. Keep names and terminology consistent with this selected game. Preserve IDs, variables, tags, and formatting; do not omit meaning or invent lore.";
        return string.Join(" ", new[] { game, quality, literature, voice }.Where(part => part.Length > 0));
    }

    private static string GenreInstruction(LiteraryBookGenre genre) => genre switch
    {
        LiteraryBookGenre.HistoryOrChronicle => "Use a measured historical chronicle voice and preserve dates and names.",
        LiteraryBookGenre.ReligionOrMyth => "Use a solemn mythic or religious register without adding doctrine.",
        LiteraryBookGenre.Poetry => "Preserve poetic imagery, stanza breaks, and the source's degree of rhyme; do not invent lines.",
        LiteraryBookGenre.DiaryOrLetter => "Keep the personal first-person voice, intimacy, and letter or diary structure.",
        LiteraryBookGenre.MagicResearch => "Use precise scholarly language for magical research and preserve technical terms consistently.",
        _ => "Use a natural literary fantasy-narrative voice."
    };

    private static bool ContainsAny(string text, params string[] markers) =>
        markers.Any(marker => text.Contains(marker, StringComparison.Ordinal));

    public static string CacheScope(TranslationOptions options)
    {
        // Anlatım profili çeviriden sonra uygulanır (NarrationStyle); bu yüzden hafıza oyun başına tektir. Profil değiştirmek
        // her şeyi baştan çevirtmez. Eski profil kapsamlarındaki satırlar CacheScopePrefix ile yine bulunur.
        return $"{CacheScopePrefix(options)}character=Neutral|literaryBooks=False|falloutNotes={IsFalloutNoteSupported(options.TargetGameFamily)}";
    }

    public static string CacheScopePrefix(TranslationOptions options) =>
        $"game={options.TargetGameFamily}|{options.TargetLanguageCode}|";
}
