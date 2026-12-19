using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>Minimal Snappy (raw block format) decompressor — used for LevelDB table blocks.</summary>
    public static class SnappyDecoder
    {
        public static byte[] Decompress(ReadOnlySpan<byte> src)
        {
            int pos = 0;
            ulong len = ReadVarint(src, ref pos);
            if (len > int.MaxValue) throw new InvalidDataException("Snappy: length too large.");
            var dst = new byte[(int)len];
            int op = 0;
            while (pos < src.Length)
            {
                byte tag = src[pos++];
                int kind = tag & 3;
                if (kind == 0)
                {
                    int l = tag >> 2;
                    if (l >= 60)
                    {
                        int extra = l - 59;
                        if (pos + extra > src.Length) throw new InvalidDataException("Snappy: truncated literal length.");
                        l = 0;
                        for (int i = 0; i < extra; i++) l |= src[pos + i] << (8 * i);
                        pos += extra;
                    }
                    l += 1;
                    if (l <= 0 || pos + l > src.Length || op + l > dst.Length) throw new InvalidDataException("Snappy: literal out of range.");
                    src.Slice(pos, l).CopyTo(dst.AsSpan(op));
                    pos += l; op += l;
                    continue;
                }
                int length, offset;
                if (kind == 1)
                {
                    if (pos >= src.Length) throw new InvalidDataException("Snappy: truncated copy.");
                    length = ((tag >> 2) & 7) + 4;
                    offset = ((tag >> 5) << 8) | src[pos++];
                }
                else if (kind == 2)
                {
                    if (pos + 2 > src.Length) throw new InvalidDataException("Snappy: truncated copy.");
                    length = (tag >> 2) + 1;
                    offset = src[pos] | (src[pos + 1] << 8);
                    pos += 2;
                }
                else
                {
                    if (pos + 4 > src.Length) throw new InvalidDataException("Snappy: truncated copy.");
                    length = (tag >> 2) + 1;
                    offset = (int)BitConverter.ToUInt32(src.Slice(pos, 4));
                    pos += 4;
                }
                if (offset <= 0 || offset > op || op + length > dst.Length) throw new InvalidDataException("Snappy: bad copy.");
                for (int i = 0; i < length; i++) dst[op + i] = dst[op - offset + i]; // may overlap
                op += length;
            }
            if (op != dst.Length) throw new InvalidDataException("Snappy: output size mismatch.");
            return dst;
        }

        internal static ulong ReadVarint(ReadOnlySpan<byte> s, ref int pos)
        {
            ulong result = 0;
            for (int shift = 0; shift <= 63; shift += 7)
            {
                if (pos >= s.Length) throw new InvalidDataException("Varint truncated.");
                byte b = s[pos++];
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
            }
            throw new InvalidDataException("Varint too long.");
        }
    }

    /// <summary>
    /// Read-only LevelDB reader (table files .ldb/.sst + write-ahead .log). Enough to read Vortex's state.v2 database.
    /// Never writes; locked files are opened with full sharing, and copied to temp as a fallback.
    /// The newest sequence number for a key wins; deletions remove the key.
    /// </summary>
    public static class LevelDbReader
    {
        private const ulong TableMagic = 0xdb4775248b80fb57UL;

        public static Dictionary<string, string> ReadAll(string dbDirectory, Func<string, bool>? keyFilter = null)
        {
            var best = new Dictionary<string, (ulong Seq, byte[]? Value)>(StringComparer.Ordinal);
            void Put(byte[] key, ulong seq, byte[]? value)
            {
                string k = Encoding.UTF8.GetString(key);
                if (keyFilter != null && !keyFilter(k)) return;
                if (!best.TryGetValue(k, out var cur) || seq >= cur.Seq) best[k] = (seq, value);
            }

            if (!Directory.Exists(dbDirectory)) return new Dictionary<string, string>();
            foreach (string f in Directory.GetFiles(dbDirectory))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext is not (".ldb" or ".sst" or ".log")) continue;
                byte[]? bytes = ReadShared(f);
                if (bytes == null || bytes.Length == 0) continue;
                try
                {
                    if (ext == ".log") ParseLog(bytes, Put);
                    else ParseTable(bytes, Put);
                }
                catch (InvalidDataException) { }   // one damaged file must not hide the rest
                catch (ArgumentException) { }
                catch (IndexOutOfRangeException) { }
            }
            return best.Where(kv => kv.Value.Value != null)
                .ToDictionary(kv => kv.Key, kv => Encoding.UTF8.GetString(kv.Value.Value!), StringComparer.Ordinal);
        }

        private static byte[]? ReadShared(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var ms = new MemoryStream();
                fs.CopyTo(ms);
                return ms.ToArray();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                string tmp = Path.Combine(Path.GetTempPath(), "aether_ldb_" + Guid.NewGuid().ToString("N"));
                try { File.Copy(path, tmp); return File.ReadAllBytes(tmp); }
                catch (Exception ex2) when (ex2 is IOException or UnauthorizedAccessException) { return null; }
                finally { try { File.Delete(tmp); } catch (Exception ex3) when (ex3 is IOException or UnauthorizedAccessException) { } }
            }
        }

        // ------------------------------------------------------------ table (.ldb / .sst)

        internal static void ParseTable(byte[] file, Action<byte[], ulong, byte[]?> put)
        {
            if (file.Length < 48) throw new InvalidDataException("Table too small.");
            if (BitConverter.ToUInt64(file, file.Length - 8) != TableMagic) throw new InvalidDataException("Not a LevelDB table.");
            int p = file.Length - 48;
            ReadOnlySpan<byte> footer = file;
            SnappyDecoder.ReadVarint(footer, ref p); SnappyDecoder.ReadVarint(footer, ref p); // metaindex handle
            int idxOff = checked((int)SnappyDecoder.ReadVarint(footer, ref p));
            int idxSize = checked((int)SnappyDecoder.ReadVarint(footer, ref p));
            byte[] index = ReadBlock(file, idxOff, idxSize);
            foreach (var (_, handle) in IterateBlock(index))
            {
                int hp = 0;
                int off = checked((int)SnappyDecoder.ReadVarint(handle, ref hp));
                int size = checked((int)SnappyDecoder.ReadVarint(handle, ref hp));
                byte[] data = ReadBlock(file, off, size);
                foreach (var (ikey, value) in IterateBlock(data))
                {
                    if (ikey.Length < 8) continue;
                    ulong tag = BitConverter.ToUInt64(ikey, ikey.Length - 8);
                    byte type = (byte)(tag & 0xFF);
                    ulong seq = tag >> 8;
                    byte[] userKey = ikey.AsSpan(0, ikey.Length - 8).ToArray();
                    put(userKey, seq, type == 1 ? value : null);
                }
            }
        }

        private static byte[] ReadBlock(byte[] file, int offset, int size)
        {
            if (offset < 0 || size < 0 || offset + size + 5 > file.Length) throw new InvalidDataException("Block out of range.");
            byte compression = file[offset + size];
            var raw = new ReadOnlySpan<byte>(file, offset, size);
            return compression switch
            {
                0 => raw.ToArray(),
                1 => SnappyDecoder.Decompress(raw),
                _ => throw new InvalidDataException("Unsupported block compression " + compression)
            };
        }

        internal static IEnumerable<(byte[] Key, byte[] Value)> IterateBlock(byte[] block)
        {
            if (block.Length < 4) yield break;
            int numRestarts = (int)BitConverter.ToUInt32(block, block.Length - 4);
            int limit = block.Length - 4 - numRestarts * 4;
            if (limit < 0) throw new InvalidDataException("Bad restart array.");
            int p = 0;
            byte[] lastKey = Array.Empty<byte>();
            while (p < limit)
            {
                int shared = checked((int)SnappyDecoder.ReadVarint(block, ref p));
                int nonShared = checked((int)SnappyDecoder.ReadVarint(block, ref p));
                int valueLen = checked((int)SnappyDecoder.ReadVarint(block, ref p));
                if (shared > lastKey.Length || p + nonShared + valueLen > limit) throw new InvalidDataException("Bad block entry.");
                var key = new byte[shared + nonShared];
                Buffer.BlockCopy(lastKey, 0, key, 0, shared);
                Buffer.BlockCopy(block, p, key, shared, nonShared);
                p += nonShared;
                var value = new byte[valueLen];
                Buffer.BlockCopy(block, p, value, 0, valueLen);
                p += valueLen;
                lastKey = key;
                yield return (key, value);
            }
        }

        // ------------------------------------------------------------ write-ahead log (.log)

        internal static void ParseLog(byte[] file, Action<byte[], ulong, byte[]?> put)
        {
            const int BlockSize = 32768;
            var pending = new MemoryStream();
            int pos = 0;
            while (pos + 7 <= file.Length)
            {
                int blockLeft = BlockSize - (pos % BlockSize);
                if (blockLeft < 7) { pos += blockLeft; continue; }
                int length = file[pos + 4] | (file[pos + 5] << 8);
                byte type = file[pos + 6];
                if (type == 0 && length == 0) { pos += blockLeft; continue; } // zero padding / preallocated
                if (pos + 7 + length > file.Length) break;
                var payload = new ReadOnlySpan<byte>(file, pos + 7, length);
                pos += 7 + length;
                switch (type)
                {
                    case 1: ApplyBatch(payload.ToArray(), put); pending.SetLength(0); break;      // FULL
                    case 2: pending.SetLength(0); pending.Write(payload); break;                    // FIRST
                    case 3: pending.Write(payload); break;                                          // MIDDLE
                    case 4: pending.Write(payload); ApplyBatch(pending.ToArray(), put); pending.SetLength(0); break; // LAST
                    default: pending.SetLength(0); break;
                }
            }
        }

        private static void ApplyBatch(byte[] batch, Action<byte[], ulong, byte[]?> put)
        {
            if (batch.Length < 12) return;
            ulong seq = BitConverter.ToUInt64(batch, 0);
            int count = (int)BitConverter.ToUInt32(batch, 8);
            int p = 12;
            for (int i = 0; i < count && p < batch.Length; i++)
            {
                byte type = batch[p++];
                int kl = checked((int)SnappyDecoder.ReadVarint(batch, ref p));
                if (p + kl > batch.Length) return;
                byte[] key = batch.AsSpan(p, kl).ToArray(); p += kl;
                if (type == 1)
                {
                    int vl = checked((int)SnappyDecoder.ReadVarint(batch, ref p));
                    if (p + vl > batch.Length) return;
                    put(key, seq + (ulong)i, batch.AsSpan(p, vl).ToArray()); p += vl;
                }
                else put(key, seq + (ulong)i, null);
            }
        }
    }
}
