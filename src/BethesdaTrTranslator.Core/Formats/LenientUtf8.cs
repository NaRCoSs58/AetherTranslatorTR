using System.Text;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// Bazı modlar UTF-8 dosyaya tek tük Windows-1252 baytı (kıvrık kesme ’, ä, é) yazar. Düz UTF-8 okuma bunları
    /// bozuk işarete çevirir ve satır çevrilmeden kalır; burada yalnız geçersiz baytlar 1252 olarak okunur.
    /// </summary>
    public static class LenientUtf8
    {
        private static readonly Encoding Utf8 = Encoding.GetEncoding("utf-8", EncoderFallback.ReplacementFallback, new Cp1252Fallback());

        public static string Decode(Encoding encoding, byte[] data, int offset, int count)
        {
            string s = encoding.GetString(data, offset, count);
            return encoding.CodePage == 65001 && s.IndexOf('\uFFFD') >= 0 ? Utf8.GetString(data, offset, count) : s;
        }

        private const string High = "\u20AC\u0081\u201A\u0192\u201E\u2026\u2020\u2021\u02C6\u2030\u0160\u2039\u0152\u008D\u017D\u008F" +
                                    "\u0090\u2018\u2019\u201C\u201D\u2022\u2013\u2014\u02DC\u2122\u0161\u203A\u0153\u009D\u017E\u0178";

        private sealed class Cp1252Fallback : DecoderFallback
        {
            public override int MaxCharCount => 4;
            public override DecoderFallbackBuffer CreateFallbackBuffer() => new Buffer();
        }

        private sealed class Buffer : DecoderFallbackBuffer
        {
            private string _text = string.Empty;
            private int _pos;
            public override int Remaining => _text.Length - _pos;

            public override bool Fallback(byte[] bytesUnknown, int index)
            {
                var sb = new StringBuilder(bytesUnknown.Length);
                foreach (byte b in bytesUnknown) sb.Append(b is >= 0x80 and < 0xA0 ? High[b - 0x80] : (char)b);
                _text = sb.ToString();
                _pos = 0;
                return _text.Length > 0;
            }

            public override char GetNextChar() => _pos < _text.Length ? _text[_pos++] : '\0';
            public override bool MovePrevious() { if (_pos == 0) return false; _pos--; return true; }
            public override void Reset() { _text = string.Empty; _pos = 0; }
        }
    }
}