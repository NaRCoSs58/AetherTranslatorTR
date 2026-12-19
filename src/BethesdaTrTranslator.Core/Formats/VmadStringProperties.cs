using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>One String / String[] property value stored in a record's VMAD (attached script) block.</summary>
    public sealed class VmadStringProperty
    {
        public string Script { get; init; } = string.Empty;
        public string Property { get; init; } = string.Empty;
        /// <summary>-1 for a plain String property, otherwise the array element index.</summary>
        public int ArrayIndex { get; init; } = -1;
        public string Value { get; init; } = string.Empty;
        internal int Offset { get; init; }      // start of the 2-byte length prefix
        internal int ByteLength { get; init; }  // value bytes (without prefix)

        public string KeySuffix => ArrayIndex < 0 ? $"{Script}::{Property}" : $"{Script}::{Property}#{ArrayIndex}";
    }

    /// <summary>
    /// Reads and rewrites String properties of scripts attached to a Skyrim record (VMAD v4/v5). MCM quests keep their
    /// page / option labels there (SkyUI MCM scripts read them from properties). Only the characters of the string values
    /// change; every other byte of the block (object references, fragments, other properties) is copied untouched.
    /// Any structure the parser does not fully understand yields no properties (the block is then never touched).
    /// </summary>
    public static class VmadStringProperties
    {
        public static List<VmadStringProperty> Parse(byte[] vmad, Encoding encoding)
        {
            var result = new List<VmadStringProperty>();
            try
            {
                if (vmad.Length < 6) return new List<VmadStringProperty>();
                int pos = 0;
                short version = BitConverter.ToInt16(vmad, pos); pos += 2;
                short objFormat = BitConverter.ToInt16(vmad, pos); pos += 2;
                if (version is not (4 or 5) || objFormat is not (1 or 2)) return new List<VmadStringProperty>();
                int scriptCount = BitConverter.ToUInt16(vmad, pos); pos += 2;
                for (int s = 0; s < scriptCount; s++)
                {
                    string script = ReadWString(vmad, ref pos, encoding, out _, out _);
                    pos += 1; // status
                    int propCount = ReadU16(vmad, ref pos);
                    for (int p = 0; p < propCount; p++)
                    {
                        string name = ReadWString(vmad, ref pos, encoding, out _, out _);
                        byte type = vmad[pos++];
                        pos += 1; // status
                        switch (type)
                        {
                            case 0: break;
                            case 1: pos += 8; break;
                            case 2:
                            {
                                string v = ReadWString(vmad, ref pos, encoding, out int off, out int len);
                                result.Add(new VmadStringProperty { Script = script, Property = name, Value = v, Offset = off, ByteLength = len });
                                break;
                            }
                            case 3: case 4: pos += 4; break;
                            case 5: pos += 1; break;
                            case 11: pos += 8 * (int)ReadU32(vmad, ref pos, vmad.Length); break;
                            case 12:
                            {
                                uint n = ReadU32(vmad, ref pos, vmad.Length);
                                for (int i = 0; i < n; i++)
                                {
                                    string v = ReadWString(vmad, ref pos, encoding, out int off, out int len);
                                    result.Add(new VmadStringProperty { Script = script, Property = name, ArrayIndex = i, Value = v, Offset = off, ByteLength = len });
                                }
                                break;
                            }
                            case 13: case 14: pos += 4 * (int)ReadU32(vmad, ref pos, vmad.Length); break;
                            case 15: pos += (int)ReadU32(vmad, ref pos, vmad.Length); break;
                            default: return new List<VmadStringProperty>(); // unknown layout: never touch
                        }
                        if (pos > vmad.Length) return new List<VmadStringProperty>();
                    }
                }
                return result;
            }
            catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentException or OverflowException)
            {
                return new List<VmadStringProperty>();
            }
        }

        /// <summary>Returns the block with the given replacement texts applied (key = <see cref="VmadStringProperty"/> object).</summary>
        public static byte[] Apply(byte[] vmad, IReadOnlyList<VmadStringProperty> props, IReadOnlyDictionary<VmadStringProperty, string> replacements, Encoding encoding)
        {
            if (replacements.Count == 0) return vmad;
            using var ms = new MemoryStream();
            int last = 0;
            foreach (var p in props) // offsets ascending by construction
            {
                if (!replacements.TryGetValue(p, out string? text)) continue;
                byte[] nb = encoding.GetBytes(text);
                if (nb.Length > ushort.MaxValue) continue;
                ms.Write(vmad, last, p.Offset - last);
                ms.Write(BitConverter.GetBytes((ushort)nb.Length), 0, 2);
                ms.Write(nb, 0, nb.Length);
                last = p.Offset + 2 + p.ByteLength;
            }
            ms.Write(vmad, last, vmad.Length - last);
            return ms.ToArray();
        }

        private static int ReadU16(byte[] b, ref int pos) { int v = BitConverter.ToUInt16(b, pos); pos += 2; return v; }

        private static uint ReadU32(byte[] b, ref int pos, int limit)
        {
            uint v = BitConverter.ToUInt32(b, pos); pos += 4;
            if (v > (uint)limit) throw new OverflowException();
            return v;
        }

        private static string ReadWString(byte[] b, ref int pos, Encoding enc, out int offset, out int byteLength)
        {
            offset = pos;
            int len = BitConverter.ToUInt16(b, pos); pos += 2;
            if (pos + len > b.Length) throw new ArgumentException();
            byteLength = len;
            string s = enc.GetString(b, pos, len);
            pos += len;
            return s;
        }
    }
}
