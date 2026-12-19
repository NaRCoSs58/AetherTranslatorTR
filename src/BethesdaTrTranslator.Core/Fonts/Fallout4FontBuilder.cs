using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Fonts
{
    public sealed class Fo4FontFile
    {
        /// <summary>Path relative to the game's Data folder, e.g. "Interface\fonts_en.swf".</summary>
        public string RelativePath { get; init; } = string.Empty;
        public byte[] Bytes { get; init; } = Array.Empty<byte>();
        public string Message { get; init; } = string.Empty;
    }

    /// <summary>
    /// Fallout 4 Turkish font support. FO4's main UI fonts (Roboto Condensed, Futura PT Cond, Brody) already ship
    /// every Turkish glyph; only Share-TechMono (terminals/Pip-Boy), Handwritten_Institute, Consolas/Arial (console)
    /// and the Pip-Boy holotape font lack Ğ ğ İ Ş ş (and console lacks all). We patch the game's own SWF fonts
    /// (read from its BA2, never modified in place) and emit them as LOOSE files, which override the archives.
    /// The fontconfig validNameChars/validBookChars lists are extended so names/books accept Turkish letters.
    /// </summary>
    public static class Fallout4FontBuilder
    {
        public const string TurkishExtraChars = "İıŞşĞğ";

        /// <summary>SWFs (path inside Fallout4 - Interface.ba2) that carry fonts we may patch.</summary>
        public static readonly string[] FontSwfPaths =
        {
            @"Interface\fonts_en.swf",
            @"Interface\fonts_console.swf",
            @"Programs\fonts_programs.swf",
        };

        public const string FontConfigPath = @"Interface\fontconfig.txt";

        private static readonly Regex CharLine = new(
            "^(valid(?:Name|Book)Chars\\s+\"[^\"\\r\\n]*?)\"[ \\t]*(?=\\r?$)",
            RegexOptions.Multiline | RegexOptions.Compiled);

        /// <summary>Appends missing Turkish letters to validNameChars / validBookChars; idempotent.</summary>
        public static string ExtendFontConfig(string original)
        {
            if (string.IsNullOrEmpty(original)) return original ?? string.Empty;
            return CharLine.Replace(original, m =>
            {
                string head = m.Groups[1].Value;
                var sb = new StringBuilder(head);
                foreach (char c in TurkishExtraChars)
                    if (head.IndexOf(c) < 0) sb.Append(c);
                return sb.Append('"').ToString();
            });
        }

        /// <summary>
        /// Builds every loose file needed for Turkish glyphs. <paramref name="readGameFile"/> returns the original
        /// bytes of a game-relative path (BA2 or loose), or null if unavailable.
        /// </summary>
        public static List<Fo4FontFile> Build(Func<string, byte[]?> readGameFile)
        {
            var result = new List<Fo4FontFile>();

            foreach (string path in FontSwfPaths)
            {
                byte[]? src = readGameFile(path);
                if (src == null || src.Length == 0) continue;
                var (patched, report) = SwfTurkishFontPatcher.PatchTurkishGlyphs(src);
                if (!report.WasModified) continue;
                result.Add(new Fo4FontFile { RelativePath = path, Bytes = patched, Message = report.Message });
            }

            byte[]? cfg = readGameFile(FontConfigPath);
            if (cfg != null && cfg.Length > 0)
            {
                string text = Encoding.UTF8.GetString(cfg);
                if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
                string extended = ExtendFontConfig(text);
                if (!string.Equals(text, extended, StringComparison.Ordinal))
                    result.Add(new Fo4FontFile
                    {
                        RelativePath = FontConfigPath,
                        Bytes = new UTF8Encoding(false).GetBytes(extended),
                        Message = "fontconfig: validNameChars/validBookChars Türkçe harflerle genişletildi."
                    });
            }

            return result;
        }
    }
}
