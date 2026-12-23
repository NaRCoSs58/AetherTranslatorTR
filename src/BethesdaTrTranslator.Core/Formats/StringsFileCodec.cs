using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Formats
{
    public enum StringsFileKind
    {
        Strings,
        DlStrings,
        IlStrings
    }

    public sealed class StringsEntry
    {
        public uint Id { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    /// <summary>
    /// Reads and writes Bethesda binary .STRINGS, .DLSTRINGS, and .ILSTRINGS localization tables.
    /// </summary>
    public static class StringsFileCodec
    {
        public static StringsFileKind DetectKind(string fileNameOrPath)
        {
            string ext = Path.GetExtension(fileNameOrPath).ToUpperInvariant();
            return ext switch
            {
                ".DLSTRINGS" => StringsFileKind.DlStrings,
                ".ILSTRINGS" => StringsFileKind.IlStrings,
                _ => StringsFileKind.Strings
            };
        }

        public static List<StringsEntry> Read(byte[] rawBytes, StringsFileKind kind, Encoding encoding)
        {
            if (rawBytes == null || rawBytes.Length < 8)
                return new List<StringsEntry>();

            using var ms = new MemoryStream(rawBytes, writable: false);
            using var br = new BinaryReader(ms, encoding, leaveOpen: true);

            uint count = br.ReadUInt32();
            uint dataSize = br.ReadUInt32();

            if (count == 0)
                return new List<StringsEntry>();

            long dirEnd = 8L + count * 8L;
            if (dirEnd > rawBytes.Length)
                throw new InvalidDataException($"Invalid STRINGS directory size: count={count}, len={rawBytes.Length}");

            var directory = new (uint Id, uint Offset)[count];
            for (int i = 0; i < count; i++)
            {
                uint id = br.ReadUInt32();
                uint offset = br.ReadUInt32();
                directory[i] = (id, offset);
            }

            long dataStart = dirEnd;
            var entries = new List<StringsEntry>((int)count);

            foreach (var (id, relOffset) in directory)
            {
                long absOffset = dataStart + relOffset;
                if (absOffset < dataStart || absOffset >= rawBytes.Length)
                {
                    entries.Add(new StringsEntry { Id = id, Text = string.Empty });
                    continue;
                }

                string text;
                if (kind == StringsFileKind.Strings)
                {
                    int end = (int)absOffset;
                    while (end < rawBytes.Length && rawBytes[end] != 0)
                        end++;

                    int byteLen = end - (int)absOffset;
                    text = byteLen > 0 ? LenientUtf8.Decode(encoding, rawBytes, (int)absOffset, byteLen) : string.Empty;
                }
                else
                {
                    if (absOffset + 4 > rawBytes.Length)
                    {
                        entries.Add(new StringsEntry { Id = id, Text = string.Empty });
                        continue;
                    }

                    uint lengthWithNull = BitConverter.ToUInt32(rawBytes, (int)absOffset);
                    int strStart = (int)absOffset + 4;
                    int maxAvail = rawBytes.Length - strStart;
                    int safeLen = (int)Math.Min(lengthWithNull, (uint)Math.Max(0, maxAvail));
                    if (safeLen > 0 && rawBytes[strStart + safeLen - 1] == 0)
                        safeLen--;

                    text = safeLen > 0 ? LenientUtf8.Decode(encoding, rawBytes, strStart, safeLen) : string.Empty;
                }

                entries.Add(new StringsEntry { Id = id, Text = text });
            }

            return entries;
        }

        public static byte[] Write(IReadOnlyList<StringsEntry> entries, StringsFileKind kind, Encoding encoding)
        {
            using var dataStream = new MemoryStream();
            var dirOffsets = new (uint Id, uint Offset)[entries.Count];

            // Orijinal Bethesda tabloları aynı metni tek kez saklar ve birden çok kimlik aynı ofseti gösterir;
            // aynı düzeni üretiyoruz (oyun içi doğrulamada tekrarsız yazılan CC tabloları çökmeye yol açtı).
            var written = new Dictionary<string, uint>(StringComparer.Ordinal);

            for (int i = 0; i < entries.Count; i++)
            {
                string sanitized = (entries[i].Text ?? string.Empty).Replace("\0", string.Empty);
                if (written.TryGetValue(sanitized, out uint existing))
                {
                    dirOffsets[i] = (entries[i].Id, existing);
                    continue;
                }

                uint offset = (uint)dataStream.Position;
                written[sanitized] = offset;
                dirOffsets[i] = (entries[i].Id, offset);

                byte[] textBytes = encoding.GetBytes(sanitized);
                if (kind == StringsFileKind.Strings)
                {
                    dataStream.Write(textBytes, 0, textBytes.Length);
                    dataStream.WriteByte(0);
                }
                else
                {
                    uint lenWithNull = (uint)(textBytes.Length + 1);
                    byte[] lenBytes = BitConverter.GetBytes(lenWithNull);
                    dataStream.Write(lenBytes, 0, 4);
                    dataStream.Write(textBytes, 0, textBytes.Length);
                    dataStream.WriteByte(0);
                }
            }

            byte[] dataBlock = dataStream.ToArray();
            using var output = new MemoryStream(8 + entries.Count * 8 + dataBlock.Length);
            using var bw = new BinaryWriter(output, encoding, leaveOpen: true);

            bw.Write((uint)entries.Count);
            bw.Write((uint)dataBlock.Length);
            foreach (var (id, offset) in dirOffsets)
            {
                bw.Write(id);
                bw.Write(offset);
            }
            bw.Write(dataBlock);
            bw.Flush();

            byte[] result = output.ToArray();
            var verified = Read(result, kind, encoding);
            if (verified.Count != entries.Count)
                throw new InvalidDataException($"STRINGS doğrulama hatası: Beklenen {entries.Count}, okunan {verified.Count}.");

            return result;
        }
    }
}
