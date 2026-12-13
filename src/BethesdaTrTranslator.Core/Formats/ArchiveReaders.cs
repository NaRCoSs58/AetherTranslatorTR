using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using K4os.Compression.LZ4.Streams;

namespace BethesdaTrTranslator.Core.Formats
{
    public interface IArchiveReader : IDisposable
    {
        string ArchivePath { get; }
        IReadOnlyList<ArchiveFileEntry> Files { get; }
        bool Contains(string virtualPath);
        byte[] ReadFile(string virtualPath);
    }

    public sealed class ArchiveFileEntry
    {
        public string VirtualPath { get; init; } = string.Empty;
        public long DataOffset { get; init; }
        public uint RawSize { get; init; }
        public uint PackedSize { get; init; }
        public uint UnpackedSize { get; init; }
        public bool IsCompressed { get; init; }
    }

    /// <summary>
    /// Reads Bethesda .BSA archives (v103/v104 zlib and v105 SSE/AE LZ4 Frame).
    /// </summary>
    public sealed class BsaArchiveReader : IArchiveReader
    {
        private readonly FileStream _stream;
        private readonly uint _version;
        private readonly uint _archiveFlags;
        private readonly Dictionary<string, ArchiveFileEntry> _byPath = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<ArchiveFileEntry> _files = new();

        public string ArchivePath { get; }
        public IReadOnlyList<ArchiveFileEntry> Files => _files;

        private BsaArchiveReader(string path, FileStream stream, uint version, uint archiveFlags)
        {
            ArchivePath = path;
            _stream = stream;
            _version = version;
            _archiveFlags = archiveFlags;
        }

        public static BsaArchiveReader Open(string path)
        {
            var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                using var br = new BinaryReader(fs, Encoding.Latin1, leaveOpen: true);
                byte[] magic = br.ReadBytes(4);
                if (magic.Length < 4 || magic[0] != 'B' || magic[1] != 'S' || magic[2] != 'A' || magic[3] != 0)
                    throw new InvalidDataException($"Not a valid BSA archive: {path}");

                uint version = br.ReadUInt32();
                uint offset = br.ReadUInt32();
                uint archiveFlags = br.ReadUInt32();
                uint folderCount = br.ReadUInt32();
                uint fileCount = br.ReadUInt32();
                uint totalFolderNameLen = br.ReadUInt32();
                uint totalFileNameLen = br.ReadUInt32();
                uint fileFlags = br.ReadUInt32();

                fs.Position = offset;
                var folderCounts = new uint[folderCount];
                for (int i = 0; i < folderCount; i++)
                {
                    _ = br.ReadUInt64(); // hash
                    folderCounts[i] = br.ReadUInt32();
                    if (version >= 105)
                    {
                        _ = br.ReadUInt32(); // padding
                        _ = br.ReadUInt64(); // offset64
                    }
                    else
                    {
                        _ = br.ReadUInt32(); // offset32
                    }
                }

                bool hasDirNames = (archiveFlags & 0x0001) != 0;
                bool hasFileNames = (archiveFlags & 0x0002) != 0;
                bool defaultCompressed = (archiveFlags & 0x0004) != 0;

                var tempEntries = new List<(string Folder, uint SizeField, uint DataOffset)>((int)fileCount);
                for (int i = 0; i < folderCount; i++)
                {
                    string folderName = string.Empty;
                    if (hasDirNames)
                    {
                        byte len = br.ReadByte();
                        byte[] nameBytes = br.ReadBytes(len);
                        int actualLen = len > 0 && nameBytes[len - 1] == 0 ? len - 1 : len;
                        folderName = Encoding.Latin1.GetString(nameBytes, 0, actualLen);
                    }

                    for (uint j = 0; j < folderCounts[i]; j++)
                    {
                        _ = br.ReadUInt64(); // file hash
                        uint sizeField = br.ReadUInt32();
                        uint dataOffset = br.ReadUInt32();
                        tempEntries.Add((folderName, sizeField, dataOffset));
                    }
                }

                var fileNames = new string[tempEntries.Count];
                if (hasFileNames && totalFileNameLen > 0)
                {
                    byte[] nameBlock = br.ReadBytes((int)totalFileNameLen);
                    int cursor = 0;
                    for (int i = 0; i < tempEntries.Count; i++)
                    {
                        int start = cursor;
                        while (cursor < nameBlock.Length && nameBlock[cursor] != 0)
                            cursor++;
                        fileNames[i] = Encoding.Latin1.GetString(nameBlock, start, cursor - start);
                        if (cursor < nameBlock.Length) cursor++;
                    }
                }
                else
                {
                    for (int i = 0; i < tempEntries.Count; i++)
                        fileNames[i] = $"file_{i:D6}";
                }

                var reader = new BsaArchiveReader(path, fs, version, archiveFlags);
                for (int i = 0; i < tempEntries.Count; i++)
                {
                    var (folder, sizeField, dataOffset) = tempEntries[i];
                    bool toggleCompressed = (sizeField & 0x40000000) != 0;
                    bool isCompressed = defaultCompressed ^ toggleCompressed;
                    uint rawSize = sizeField & 0x3FFFFFFF;

                    string vpath = string.IsNullOrEmpty(folder)
                        ? fileNames[i]
                        : $"{folder}\\{fileNames[i]}";
                    vpath = NormalizePath(vpath);

                    var entry = new ArchiveFileEntry
                    {
                        VirtualPath = vpath,
                        DataOffset = dataOffset,
                        RawSize = rawSize,
                        IsCompressed = isCompressed
                    };
                    reader._files.Add(entry);
                    reader._byPath[vpath] = entry;
                }

                return reader;
            }
            catch
            {
                fs.Dispose();
                throw;
            }
        }

        public bool Contains(string virtualPath) => _byPath.ContainsKey(NormalizePath(virtualPath));

        public byte[] ReadFile(string virtualPath)
        {
            if (!_byPath.TryGetValue(NormalizePath(virtualPath), out var entry))
                throw new FileNotFoundException($"File not found in BSA: {virtualPath}", virtualPath);

            lock (_stream)
            {
                _stream.Position = entry.DataOffset;
                uint remaining = entry.RawSize;

                if (_version >= 104 && (_archiveFlags & 0x0100) != 0)
                {
                    int nameLen = _stream.ReadByte();
                    if (nameLen < 0) throw new EndOfStreamException();
                    _stream.Position += nameLen;
                    remaining -= (uint)(1 + nameLen);
                }

                if (!entry.IsCompressed)
                {
                    byte[] raw = new byte[remaining];
                    ReadExact(_stream, raw, 0, raw.Length);
                    return raw;
                }

                if (remaining < 4)
                    return Array.Empty<byte>();

                Span<byte> lenBuf = stackalloc byte[4];
                ReadExact(_stream, lenBuf);
                uint uncompressedSize = BitConverter.ToUInt32(lenBuf);

                byte[] compressed = new byte[remaining - 4];
                ReadExact(_stream, compressed, 0, compressed.Length);

                using var cms = new MemoryStream(compressed, writable: false);
                byte[] output = new byte[uncompressedSize];

                if (_version >= 105)
                {
                    using var lz4 = LZ4Stream.Decode(cms, leaveOpen: true);
                    ReadExact(lz4, output, 0, output.Length);
                }
                else
                {
                    using var zlib = new ZLibStream(cms, CompressionMode.Decompress, leaveOpen: true);
                    ReadExact(zlib, output, 0, output.Length);
                }

                return output;
            }
        }

        private static string NormalizePath(string p) =>
            p.Replace('/', '\\').TrimStart('\\');

        private static void ReadExact(Stream s, byte[] buffer, int offset, int count)
        {
            int readTotal = 0;
            while (readTotal < count)
            {
                int r = s.Read(buffer, offset + readTotal, count - readTotal);
                if (r == 0)
                    throw new EndOfStreamException($"Unexpected EOF after {readTotal}/{count} bytes.");
                readTotal += r;
            }
        }

        private static void ReadExact(Stream s, Span<byte> buffer)
        {
            int readTotal = 0;
            while (readTotal < buffer.Length)
            {
                int r = s.Read(buffer.Slice(readTotal));
                if (r == 0)
                    throw new EndOfStreamException($"Unexpected EOF after {readTotal}/{buffer.Length} bytes.");
                readTotal += r;
            }
        }

        public void Dispose() => _stream.Dispose();
    }

    /// <summary>
    /// Reads Fallout 4 / Fallout 76 .BA2 (BTDX GNRL) archives.
    /// </summary>
    public sealed class Ba2ArchiveReader : IArchiveReader
    {
        private readonly FileStream _stream;
        private readonly Dictionary<string, ArchiveFileEntry> _byPath = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<ArchiveFileEntry> _files = new();

        public string ArchivePath { get; }
        public IReadOnlyList<ArchiveFileEntry> Files => _files;

        private Ba2ArchiveReader(string path, FileStream stream)
        {
            ArchivePath = path;
            _stream = stream;
        }

        public static Ba2ArchiveReader Open(string path)
        {
            var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true);
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "BTDX")
                    throw new InvalidDataException($"Not a valid BA2 archive: {path}");

                _ = br.ReadUInt32(); // version
                string type = Encoding.ASCII.GetString(br.ReadBytes(4));
                uint fileCount = br.ReadUInt32();
                ulong nameTableOffset = br.ReadUInt64();

                var reader = new Ba2ArchiveReader(path, fs);
                if (type != "GNRL")
                {
                    // DX10 texture archives do not contain Strings or SWF interface files.
                    return reader;
                }

                var rawMeta = new (ulong Offset, uint Packed, uint Unpacked)[fileCount];
                for (int i = 0; i < fileCount; i++)
                {
                    _ = br.ReadUInt32(); // nameHash
                    _ = br.ReadBytes(4); // ext
                    _ = br.ReadUInt32(); // dirHash
                    _ = br.ReadUInt32(); // flags
                    ulong offset = br.ReadUInt64();
                    uint packed = br.ReadUInt32();
                    uint unpacked = br.ReadUInt32();
                    _ = br.ReadUInt32(); // align
                    rawMeta[i] = (offset, packed, unpacked);
                }

                fs.Position = (long)nameTableOffset;
                for (int i = 0; i < fileCount; i++)
                {
                    ushort len = br.ReadUInt16();
                    byte[] nameBytes = br.ReadBytes(len);
                    string vpath = Encoding.UTF8.GetString(nameBytes).Replace('/', '\\').TrimStart('\\');

                    var entry = new ArchiveFileEntry
                    {
                        VirtualPath = vpath,
                        DataOffset = (long)rawMeta[i].Offset,
                        PackedSize = rawMeta[i].Packed,
                        UnpackedSize = rawMeta[i].Unpacked,
                        IsCompressed = rawMeta[i].Packed > 0
                    };
                    reader._files.Add(entry);
                    reader._byPath[vpath] = entry;
                }

                return reader;
            }
            catch
            {
                fs.Dispose();
                throw;
            }
        }

        public bool Contains(string virtualPath) =>
            _byPath.ContainsKey(virtualPath.Replace('/', '\\').TrimStart('\\'));

        public byte[] ReadFile(string virtualPath)
        {
            string key = virtualPath.Replace('/', '\\').TrimStart('\\');
            if (!_byPath.TryGetValue(key, out var entry))
                throw new FileNotFoundException($"File not found in BA2: {virtualPath}", virtualPath);

            lock (_stream)
            {
                _stream.Position = entry.DataOffset;
                if (!entry.IsCompressed)
                {
                    byte[] raw = new byte[entry.UnpackedSize];
                    int total = 0;
                    while (total < raw.Length)
                    {
                        int r = _stream.Read(raw, total, raw.Length - total);
                        if (r == 0) throw new EndOfStreamException();
                        total += r;
                    }
                    return raw;
                }

                byte[] packed = new byte[entry.PackedSize];
                int pTotal = 0;
                while (pTotal < packed.Length)
                {
                    int r = _stream.Read(packed, pTotal, packed.Length - pTotal);
                    if (r == 0) throw new EndOfStreamException();
                    pTotal += r;
                }

                using var ms = new MemoryStream(packed, writable: false);
                using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
                byte[] unpacked = new byte[entry.UnpackedSize];
                int uTotal = 0;
                while (uTotal < unpacked.Length)
                {
                    int r = zlib.Read(unpacked, uTotal, unpacked.Length - uTotal);
                    if (r == 0) break;
                    uTotal += r;
                }
                return unpacked;
            }
        }

        public void Dispose() => _stream.Dispose();
    }

    public static class ArchiveFactory
    {
        public static IArchiveReader Open(string path)
        {
            string ext = Path.GetExtension(path).ToUpperInvariant();
            return ext == ".BA2" ? Ba2ArchiveReader.Open(path) : BsaArchiveReader.Open(path);
        }
    }
}
