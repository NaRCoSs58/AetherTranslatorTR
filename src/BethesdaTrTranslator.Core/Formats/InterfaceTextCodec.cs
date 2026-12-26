using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Formats
{
    public sealed record InterfaceTextLine(int Index, string RawLine, string? Key, string? Value);

    public sealed class InterfaceTextDocument
    {
        public IReadOnlyList<InterfaceTextLine> Lines { get; init; } = Array.Empty<InterfaceTextLine>();
        public string NewLine { get; init; } = "\r\n";
        public bool HasFinalNewLine { get; init; }
    }

    public static class InterfaceTextCodec
    {
        private static readonly UnicodeEncoding StrictUtf16Le = new(false, true, true);

        public static InterfaceTextDocument Read(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2 || (bytes.Length & 1) != 0 || bytes[0] != 0xFF || bytes[1] != 0xFE)
                throw new InvalidDataException("Interface Translate dosyası geçerli UTF-16 LE değil.");
            string text;
            try { text = StrictUtf16Le.GetString(bytes); }
            catch (DecoderFallbackException ex) { throw new InvalidDataException("Interface Translate UTF-16 LE olarak çözümlenemedi.", ex); }
            if (text.Length > 0 && text[0] == '\uFEFF') text = text[1..];

            string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            bool finalNewline = text.EndsWith("\n", StringComparison.Ordinal);
            var rawLines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).ToList();
            if (finalNewline && rawLines.Count > 0) rawLines.RemoveAt(rawLines.Count - 1);
            var lines = new List<InterfaceTextLine>(rawLines.Count);
            for (int i = 0; i < rawLines.Count; i++)
            {
                string line = rawLines[i];
                int tab = line.IndexOf('\t');
                if (tab > 0 && line[0] == '$')
                    lines.Add(new InterfaceTextLine(i, line[..(tab + 1)], line[..tab], line[(tab + 1)..]));
                else
                    lines.Add(new InterfaceTextLine(i, line, null, null));
            }
            return new InterfaceTextDocument { Lines = lines, NewLine = newline, HasFinalNewLine = finalNewline };
        }

        public static byte[] Write(
            InterfaceTextDocument document,
            IReadOnlyDictionary<int, string> translatedByLine,
            IReadOnlySet<int>? excludedLineIndices = null, Func<string, string, bool>? safe = null)
        {
            var lines = new List<string>(document.Lines.Count);
            foreach (var line in document.Lines)
            {
                if (excludedLineIndices?.Contains(line.Index) == true)
                    continue;
                if (line.Key != null && translatedByLine.TryGetValue(line.Index, out string? translated) && translated != null)
                {
                    string safeTranslated = SanitizeValue(translated);
                    lines.Add((safe ?? TagProtector.ValidateTagParity)(line.Value ?? string.Empty, safeTranslated) && SameSlots(line.Value ?? string.Empty, safeTranslated)
                        ? line.RawLine + safeTranslated
                        : line.RawLine + (line.Value ?? string.Empty));
                }
                else
                {
                    lines.Add(line.RawLine + (line.Value ?? string.Empty));
                }
            }
            string text = string.Join(document.NewLine, lines) + (document.HasFinalNewLine ? document.NewLine : string.Empty);
            byte[] body = StrictUtf16Le.GetBytes(text);
            byte[] result = new byte[body.Length + 2];
            result[0] = 0xFF; result[1] = 0xFE;
            Buffer.BlockCopy(body, 0, result, 2, body.Length);
            return result;
        }

        /// <summary>Modun oyunda doldurduğu {} alanlarının sayısı aynı mı? Eksik alan yazıyı yarım bırakır, fazlası modu çökertebilir.</summary>
        private static bool SameSlots(string english, string turkish) =>
            english.Count(c => c == '{') == turkish.Count(c => c == '{') && english.Count(c => c == '}') == turkish.Count(c => c == '}');

        private static string SanitizeValue(string value) =>
            value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }
}
