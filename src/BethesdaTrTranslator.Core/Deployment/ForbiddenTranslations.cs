using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>Kurulumdan önceki son kapı: Fallout'ta "Commonwealth" özel addır; "İngiliz Milletler Topluluğu" diye çevrilmiş dosya oyuna yazılmaz.</summary>
    internal static class ForbiddenTranslations
    {
        private static readonly Regex Pattern = new(@"(?:ngiliz|NGİLİZ)\s+(?:Millet|MİLLET|Ulus|ULUS)|(?:Milletler|Uluslar)\s+Topluluğ|(?:MİLLETLER|ULUSLAR)\s+TOPLULUĞ",
            RegexOptions.Compiled);

        static ForbiddenTranslations() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        public static bool Found(byte[] file, GameType? game)
        {
            if (game is not (GameType.Fallout4 or GameType.Fallout76)) return false;
            if (Text(file)) return true;
            if (file.Length < 24 || !file.AsSpan(0, 4).SequenceEqual(Encoding.ASCII.GetBytes("TES4"))) return false;

            // Eklentilerde sıkıştırılmış kayıtların içi ham taramada görünmez.
            for (int i = 0; i + 24 <= file.Length;)
            {
                if (file.AsSpan(i, 4).SequenceEqual(Encoding.ASCII.GetBytes("GRUP"))) { i += 24; continue; }
                int size = BitConverter.ToInt32(file, i + 4);
                if (size < 0 || i + 24 + size > file.Length) break;
                if ((BitConverter.ToUInt32(file, i + 8) & 0x40000) != 0 && size > 4)
                {
                    using var z = new ZLibStream(new MemoryStream(file, i + 28, size - 4), CompressionMode.Decompress);
                    using var plain = new MemoryStream();
                    z.CopyTo(plain);
                    if (Text(plain.ToArray())) return true;
                }
                i += 24 + size;
            }
            return false;
        }

        private static bool Text(byte[] b) =>
            Pattern.IsMatch(Encoding.UTF8.GetString(b)) || Pattern.IsMatch(Encoding.GetEncoding(1254).GetString(b));
    }
}
