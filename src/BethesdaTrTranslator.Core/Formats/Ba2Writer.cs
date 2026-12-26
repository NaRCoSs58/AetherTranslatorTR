using System.IO.Compression;
using System.Text;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>Genel (GNRL, sürüm 1) BA2 arşivi yazar: Fallout 4 ve Fallout 76 yazı tipi ve menü yazısı paketleri için.</summary>
    public static class Ba2Writer
    {
        private const int EntrySize = 36;
        private static readonly uint[] Crc = Enumerable.Range(0, 256).Select(i =>
        {
            uint c = (uint)i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();

        /// <summary>Oyunun dosyayı bulduğu özet: küçük harf, ters bölü, başlangıcı ve sonu sıfır olan CRC32.</summary>
        public static uint Hash(string text)
        {
            uint c = 0;
            foreach (byte b in Encoding.ASCII.GetBytes(text.Replace('/', '\\').ToLowerInvariant())) c = Crc[(c ^ b) & 0xFF] ^ (c >> 8);
            return c;
        }

        public static byte[] Write(IReadOnlyList<(string Path, byte[] Bytes)> files)
        {
            using var body = new MemoryStream();
            using var head = new MemoryStream();
            using var w = new BinaryWriter(head);
            long start = 24 + (long)files.Count * EntrySize;
            foreach (var (path, bytes) in files)
            {
                string p = path.Replace('/', '\\').TrimStart('\\');
                string ext = Path.GetExtension(p).TrimStart('.').ToLowerInvariant();
                byte[] packed = Pack(bytes);
                bool zip = packed.Length < bytes.Length;
                w.Write(Hash(Path.GetFileNameWithoutExtension(p)));
                w.Write(Encoding.ASCII.GetBytes(ext.PadRight(4, '\0')[..4]));
                w.Write(Hash(Path.GetDirectoryName(p) ?? string.Empty));
                w.Write(0x00100100u);
                w.Write((ulong)(start + body.Length));
                w.Write(zip ? (uint)packed.Length : 0u);
                w.Write((uint)bytes.Length);
                w.Write(0xBAADF00Du);
                body.Write(zip ? packed : bytes);
            }
            using var all = new MemoryStream();
            using var o = new BinaryWriter(all);
            o.Write(Encoding.ASCII.GetBytes("BTDX")); o.Write(1u); o.Write(Encoding.ASCII.GetBytes("GNRL")); o.Write((uint)files.Count); o.Write((ulong)(start + body.Length));
            o.Write(head.ToArray());
            o.Write(body.ToArray());
            foreach (var (path, _) in files)
            {
                byte[] name = Encoding.UTF8.GetBytes(path.Replace('\\', '/').TrimStart('/'));
                o.Write((ushort)name.Length); o.Write(name);
            }
            o.Flush();
            return all.ToArray();
        }

        private static byte[] Pack(byte[] bytes)
        {
            using var ms = new MemoryStream();
            using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(bytes);
            return ms.ToArray();
        }
    }
}
