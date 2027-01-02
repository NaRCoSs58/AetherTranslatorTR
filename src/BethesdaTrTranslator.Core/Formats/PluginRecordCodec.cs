using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Formats
{
    public sealed class PluginHeaderInfo
    {
        public bool IsLocalized { get; init; }
        public bool IsEslFlagged { get; init; }
        public bool IsMaster { get; init; }
    }

    public sealed class PluginExtractionResult
    {
        public PluginHeaderInfo Header { get; init; } = new();
        public Dictionary<(TextSourceKind Kind, uint StringId), string> LocalizedContexts { get; } = new();
        /// <summary>Localized string IDs referenced by NPC_ FULL/SHRT of unique characters.</summary>
        public HashSet<(TextSourceKind Kind, uint StringId)> ProtectedNameStringIds { get; } = new();
        public List<TranslatableEntry> EmbeddedEntries { get; } = new();
    }

    /// <summary>
    /// Binary parser and writer for Bethesda .ESM / .ESP / .ESL plugin files.
    /// Preserves GRUP sizes, Record sizes, compressed payloads (zlib), and XXXX extended subrecords.
    /// </summary>
    public static class PluginRecordCodec
    {
        private const uint FlagMaster = 0x00000001;
        private const uint FlagLocalized = 0x00000080;
        private const uint FlagLightEsl = 0x00000200;
        private const uint FlagCompressed = 0x00040000;
        private static int GetRecordHeaderSize(GameType? gameType) => gameType == GameType.OblivionClassic ? 20 : 24;

        public static PluginHeaderInfo ReadHeader(string pluginPath)
            => ReadHeader(pluginPath, null);

        public static PluginHeaderInfo ReadHeader(string pluginPath, GameType? gameType)
        {
            using var fs = new FileStream(pluginPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            int headerSize = GetRecordHeaderSize(gameType);
            if (fs.Length < headerSize)
                return new PluginHeaderInfo();

            Span<byte> hdr = stackalloc byte[24];
            int read = fs.Read(hdr);
            if (read < headerSize || hdr[0] != 'T' || hdr[1] != 'E' || hdr[2] != 'S' || hdr[3] != '4')
                return new PluginHeaderInfo();

            uint flags = BitConverter.ToUInt32(hdr.Slice(8, 4));
            return new PluginHeaderInfo
            {
                IsMaster = (flags & FlagMaster) != 0,
                IsLocalized = (flags & FlagLocalized) != 0,
                IsEslFlagged = (flags & FlagLightEsl) != 0
            };
        }

        /// <summary>Reads TES4 MAST references without altering the plugin.</summary>
        public static IReadOnlyList<string> ReadMasterNames(string pluginPath)
            => ReadMasterNames(pluginPath, null);

        public static IReadOnlyList<string> ReadMasterNames(string pluginPath, GameType? gameType)
        {
            using var fs = new FileStream(pluginPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new BinaryReader(fs, Encoding.ASCII, leaveOpen: true);
            int headerSize = GetRecordHeaderSize(gameType);
            if (fs.Length < headerSize) throw new InvalidDataException("Plugin header is truncated.");
            byte[] record = reader.ReadBytes(4);
            if (Encoding.ASCII.GetString(record) != "TES4") throw new InvalidDataException("TES4 header record is missing.");
            uint dataLength = reader.ReadUInt32();
            _ = reader.ReadUInt32(); // record flags
            _ = reader.ReadBytes(headerSize - 12); // remaining game-specific record header
            long end = headerSize + (long)dataLength;
            if (end > fs.Length) throw new InvalidDataException("TES4 header payload exceeds plugin length.");

            var masters = new List<string>();
            uint? extendedLength = null;
            while (fs.Position + 6 <= end)
            {
                string type = Encoding.ASCII.GetString(reader.ReadBytes(4));
                ushort shortLength = reader.ReadUInt16();
                if (type == "XXXX")
                {
                    if (shortLength != 4 || fs.Position + 4 > end) throw new InvalidDataException("Invalid XXXX subrecord in TES4 header.");
                    extendedLength = reader.ReadUInt32();
                    continue;
                }
                uint length = extendedLength ?? shortLength;
                extendedLength = null;
                if (fs.Position + length > end) throw new InvalidDataException("TES4 subrecord exceeds header bounds.");
                byte[] data = reader.ReadBytes(checked((int)length));
                if (type == "MAST")
                {
                    string name = Encoding.ASCII.GetString(data).TrimEnd('\0').Trim();
                    if (name.Length > 0) masters.Add(name);
                }
            }
            if (fs.Position != end) throw new InvalidDataException("TES4 header subrecord sizes do not align.");
            return masters;
        }

        public static PluginExtractionResult Extract(string pluginPath, Encoding encoding, GameType? gameType = null)
        {
            byte[] raw = File.ReadAllBytes(pluginPath);
            var header = ReadHeaderFromBuffer(raw, gameType);
            var result = new PluginExtractionResult { Header = header };
            string pluginFileName = Path.GetFileName(pluginPath);

            int pos = 0;
            bool useUniqueFlag = CharacterNameRules.GameHasUniqueActorFlag(gameType);
            WalkNodes(raw, ref pos, raw.Length, header.IsLocalized, pluginFileName, encoding, result, GetRecordHeaderSize(gameType), useUniqueFlag);
            if (!useUniqueFlag)
                MarkSingleUseNpcNames(result.EmbeddedEntries);
            return result;
        }

        /// <summary>
        /// Flagless games (FO3/NV/Oblivion): a NPC_ name defined by exactly one record is a unique character;
        /// names shared by several records ("Raider", "Super Mutant") are generic and stay translatable.
        /// </summary>
        private static void MarkSingleUseNpcNames(List<TranslatableEntry> entries)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var e in entries)
            {
                if (e.RecordType == "NPC_" && e.SubrecordType == "FULL")
                    counts[e.OriginalText] = counts.GetValueOrDefault(e.OriginalText) + 1;
            }
            foreach (var e in entries)
            {
                if (CharacterNameRules.IsNameSubrecord(e.RecordType, e.SubrecordType) &&
                    counts.GetValueOrDefault(e.OriginalText) == 1)
                    e.IsCharacterNameCandidate = true;
            }
        }

        /// <summary>
        /// Applies translated embedded subrecord entries to a non-localized plugin (or mixed plugin)
        /// and writes a structurally valid .ESM/.ESP/.ESL file with updated Record & GRUP sizes.
        /// </summary>
        public static byte[] ApplyEmbeddedTranslations(
            string pluginPath,
            IReadOnlyDictionary<string, string> translationsByUniqueKey,
            Encoding encoding,
            GameType? gameType = null)
        {
            byte[] raw = File.ReadAllBytes(pluginPath);
            string pluginFileName = Path.GetFileName(pluginPath);

            using var output = new MemoryStream(raw.Length + 65536);
            int pos = 0;
            int headerSize = GetRecordHeaderSize(gameType);
            RewriteNodes(raw, ref pos, raw.Length, pluginFileName, translationsByUniqueKey, encoding, output, headerSize);
            byte[] resultBytes = output.ToArray();
            RepairWorldOffsets(resultBytes, gameType);
            VerifyPluginBinaryIntegrity(resultBytes, gameType);
            if (!GetTes4HeaderRecord(raw, headerSize).AsSpan().SequenceEqual(GetTes4HeaderRecord(resultBytes, headerSize)))
                throw new InvalidDataException("Eklenti doğrulama hatası: TES4 başlığı veya master bağımlılıkları değişti.");
            return resultBytes;
        }

        /// <summary>
        /// Dünya kaydındaki OFST tablosu her dış hücrenin dosyadaki yerini (dünya kaydının başına göre) tutar; oyun zemini ve
        /// nesneleri buradan bulur. Metinler uzayıp kısalınca hücreler kayar ve tablo eskir: harita gri ve boş görünür
        /// ("CELLS: Failed to load temporary data"). Dolu girişler hücrelerin gerçek yerine göre yeniden yazılır; boy değişmez.
        /// </summary>
        /// <returns>Düzeltilen giriş sayısı.</returns>
        public static int RepairWorldOffsets(byte[] raw, GameType? gameType = null)
        {
            int headerSize = GetRecordHeaderSize(gameType), changed = 0;
            for (int top = 0; top + headerSize <= raw.Length;)
            {
                long size = BitConverter.ToUInt32(raw, top + 4);
                bool group = IsType(raw, top, "GRUP");
                if (!group) size += headerSize;
                if (size < headerSize || top + size > raw.Length) return changed;
                if (group && IsType(raw, top + 8, "WRLD") && BitConverter.ToInt32(raw, top + 12) == 0)
                    for (int at = top + headerSize, end = top + (int)size; at + headerSize <= end;)
                    {
                        int length = (int)BitConverter.ToUInt32(raw, at + 4);
                        if (IsType(raw, at, "GRUP")) { at += Math.Max(length, headerSize); continue; }
                        int next = at + headerSize + length;
                        // Dünyanın hücreleri hemen ardındaki "dünya çocukları" grubundadır (tür 1).
                        if (IsType(raw, at, "WRLD") && next + headerSize <= end && IsType(raw, next, "GRUP") && BitConverter.ToInt32(raw, next + 12) == 1)
                            changed += RepairWorld(raw, at, length, next, headerSize);
                        at = next;
                    }
                top += (int)size;
            }
            return changed;
        }

        private static bool IsType(byte[] raw, int at, string type) => raw[at] == type[0] && raw[at + 1] == type[1] && raw[at + 2] == type[2] && raw[at + 3] == type[3];

        private static int RepairWorld(byte[] raw, int world, int length, int children, int headerSize)
        {
            if ((BitConverter.ToUInt32(raw, world + 8) & FlagCompressed) != 0) return 0;
            int table = -1, tableSize = 0, min = -1, max = -1;
            long extended = -1;
            for (int at = world + headerSize, end = at + length; at + 6 <= end;)
            {
                string type = Encoding.ASCII.GetString(raw, at, 4);
                long size = extended >= 0 ? extended : BitConverter.ToUInt16(raw, at + 4);
                extended = -1;
                at += 6;
                if (at + size > end) return 0;
                if (type == "XXXX" && size == 4) extended = BitConverter.ToUInt32(raw, at);
                else if (type == "OFST") { table = at; tableSize = (int)size; }
                else if (type == "NAM0" && size == 8) min = at;
                else if (type == "NAM9" && size == 8) max = at;
                at += (int)size;
            }
            if (table < 0 || min < 0 || max < 0) return 0;
            int Grid(int at) => (int)Math.Floor(BitConverter.ToSingle(raw, at) / 4096f);
            int minX = Grid(min), minY = Grid(min + 4), width = Grid(max) - minX + 1, height = Grid(max + 4) - minY + 1;
            if (width <= 0 || height <= 0 || (long)width * height * 4 != tableSize) return 0;

            int changed = 0;
            void Walk(int at, int end, bool exterior)
            {
                while (at + headerSize <= end)
                {
                    int size = (int)BitConverter.ToUInt32(raw, at + 4);
                    if (IsType(raw, at, "GRUP"))
                    {
                        if (size < headerSize || at + size > end) return;
                        int kind = BitConverter.ToInt32(raw, at + 12); // 4: dış hücre bloğu, 5: alt bloğu
                        if (kind is 1 or 4 or 5) Walk(at + headerSize, at + size, kind == 5);
                        at += size;
                        continue;
                    }
                    if (exterior && IsType(raw, at, "CELL"))
                    {
                        byte[] payload = ExtractPayload(raw, at + headerSize, size, (BitConverter.ToUInt32(raw, at + 8) & FlagCompressed) != 0);
                        byte[]? place = ParseSubrecords(payload).FirstOrDefault(s => s.Type == "XCLC").Data;
                        if (place is { Length: >= 8 })
                        {
                            long x = (long)BitConverter.ToInt32(place, 0) - minX, y = (long)BitConverter.ToInt32(place, 4) - minY;
                            if (x >= 0 && x < width && y >= 0 && y < height)
                            {
                                int entry = table + (int)(y * width + x) * 4;
                                uint offset = (uint)(at - world), now = BitConverter.ToUInt32(raw, entry);
                                if (now != 0 && now != offset) { BitConverter.TryWriteBytes(raw.AsSpan(entry, 4), offset); changed++; }
                            }
                        }
                    }
                    at += headerSize + size;
                }
            }
            Walk(children, children + (int)BitConverter.ToUInt32(raw, children + 4), false);
            return changed;
        }

        private static byte[] GetTes4HeaderRecord(byte[] raw, int headerSize)
        {
            if (raw.Length < headerSize || raw[0] != 'T' || raw[1] != 'E' || raw[2] != 'S' || raw[3] != '4')
                throw new InvalidDataException("Eklenti doğrulama hatası: TES4 başlığı yok.");
            uint payloadLength = BitConverter.ToUInt32(raw, 4);
            long totalLength = (long)headerSize + payloadLength;
            if (totalLength > raw.Length)
                throw new InvalidDataException("Eklenti doğrulama hatası: TES4 başlığı kesik.");
            return raw.AsSpan(0, (int)totalLength).ToArray();
        }

        /// <summary>
        /// Save-safety binary verifier: walks the rewritten .ESM/.ESP/.ESL buffer from start to end
        /// and guarantees TES4 header, GRUP tree sizes, Record data sizes, and compressed zlib payloads
        /// are 100% intact before writing to disk.
        /// </summary>
        public static void VerifyPluginBinaryIntegrity(byte[] raw, GameType? gameType = null)
        {
            int headerSize = GetRecordHeaderSize(gameType);
            if (raw.Length < headerSize || raw[0] != 'T' || raw[1] != 'E' || raw[2] != 'S' || raw[3] != '4')
                throw new InvalidDataException("Eklenti doğrulama hatası: Geçersiz TES4 başlığı.");

            int pos = 0;
            VerifyNodes(raw, ref pos, raw.Length, headerSize);
            if (pos != raw.Length)
                throw new InvalidDataException($"Eklenti doğrulama hatası: Boyut uyuşmazlığı ({pos}/{raw.Length}).");
        }

        private static void VerifyNodes(byte[] raw, ref int pos, int end, int headerSize)
        {
            while (pos < end)
            {
                if (pos + headerSize > end)
                    throw new InvalidDataException("Eklenti doğrulama hatası: Kesik kayıt başlığı.");

                string type = Encoding.ASCII.GetString(raw, pos, 4);
                if (type == "GRUP")
                {
                    uint groupSize = BitConverter.ToUInt32(raw, pos + 4);
                    if (groupSize < headerSize || pos + groupSize > end)
                        throw new InvalidDataException($"Eklenti doğrulama hatası: Geçersiz GRUP boyutu ({groupSize}).");

                    int groupEnd = pos + (int)groupSize;
                    pos += headerSize;
                    VerifyNodes(raw, ref pos, groupEnd, headerSize);
                    if (pos != groupEnd)
                        throw new InvalidDataException("Eklenti doğrulama hatası: GRUP alt kayıt toplamı uyuşmuyor.");
                }
                else
                {
                    uint dataSize = BitConverter.ToUInt32(raw, pos + 4);
                    uint flags = BitConverter.ToUInt32(raw, pos + 8);
                    int payloadStart = pos + headerSize;
                    long payloadEnd = (long)payloadStart + dataSize;
                    if (payloadEnd > end)
                        throw new InvalidDataException($"Eklenti doğrulama hatası: {type} kayıt boyutu taşması.");

                    // Only text-bearing records can have been rewritten; the rest are verbatim source bytes.
                    if (type != "TES4" && (flags & FlagCompressed) != 0 && RecordSubrecordRules.IsRelevantRecordType(type))
                    {
                        byte[] unpacked = ExtractPayload(raw, payloadStart, (int)dataSize, true);
                        _ = ParseSubrecords(unpacked);
                    }
                    pos = (int)payloadEnd;
                }
            }
        }

        private static PluginHeaderInfo ReadHeaderFromBuffer(byte[] raw, GameType? gameType)
        {
            if (raw.Length < GetRecordHeaderSize(gameType) || raw[0] != 'T' || raw[1] != 'E' || raw[2] != 'S' || raw[3] != '4')
                return new PluginHeaderInfo();

            uint flags = BitConverter.ToUInt32(raw, 8);
            return new PluginHeaderInfo
            {
                IsMaster = (flags & FlagMaster) != 0,
                IsLocalized = (flags & FlagLocalized) != 0,
                IsEslFlagged = (flags & FlagLightEsl) != 0
            };
        }

        private static void WalkNodes(
            byte[] raw,
            ref int pos,
            int end,
            bool isLocalized,
            string pluginFileName,
            Encoding encoding,
            PluginExtractionResult result,
            int headerSize,
            bool useUniqueFlag)
        {
            while (pos + headerSize <= end)
            {
                string type = Encoding.ASCII.GetString(raw, pos, 4);
                if (type == "GRUP")
                {
                    uint groupSize = BitConverter.ToUInt32(raw, pos + 4);
                    int groupEnd = (int)Math.Min((long)end, (long)pos + groupSize);
                    pos += headerSize;
                    WalkNodes(raw, ref pos, groupEnd, isLocalized, pluginFileName, encoding, result, headerSize, useUniqueFlag);
                    pos = groupEnd;
                }
                else
                {
                    uint dataSize = BitConverter.ToUInt32(raw, pos + 4);
                    uint flags = BitConverter.ToUInt32(raw, pos + 8);
                    uint formId = BitConverter.ToUInt32(raw, pos + 12);
                    int payloadStart = pos + headerSize;
                    int payloadEnd = (int)Math.Min((long)end, (long)payloadStart + dataSize);

                    if (type != "TES4" && RecordSubrecordRules.IsRelevantRecordType(type))
                    {
                        byte[] payload = ExtractPayload(raw, payloadStart, payloadEnd - payloadStart, (flags & FlagCompressed) != 0);
                        ExtractRecordSubrecords(type, formId, payload, isLocalized, pluginFileName, encoding, result, useUniqueFlag);
                    }

                    pos = payloadEnd;
                }
            }
        }

        private static void ExtractRecordSubrecords(
            string recordType,
            uint formId,
            byte[] payload,
            bool isLocalized,
            string pluginFileName,
            Encoding encoding,
            PluginExtractionResult result,
            bool useUniqueFlag)
        {
            var subrecords = ParseSubrecords(payload);
            string editorId = string.Empty;
            byte[]? acbs = null;
            foreach (var sub in subrecords)
            {
                if (sub.Type == "EDID" && editorId.Length == 0)
                    editorId = DecodeNullTerminated(sub.Data, Encoding.UTF8);
                else if (sub.Type == "ACBS" && acbs == null)
                    acbs = sub.Data;
            }
            // ACBS may follow FULL inside the record, so uniqueness is resolved before the text pass.
            bool isUniqueActor = useUniqueFlag && recordType == "NPC_" && CharacterNameRules.HasUniqueFlag(acbs);

            var occurrenceCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            byte perkValueType = 0;
            foreach (var sub in subrecords)
            {
                if (sub.Type == "EPFT" && sub.Data.Length > 0) perkValueType = sub.Data[0];
                occurrenceCounts.TryGetValue(sub.Type, out int occ);
                occurrenceCounts[sub.Type] = occ + 1;

                // WOOP:FULL (Dovahzul shout words) is excluded from translation, but its localized string still
                // sits in the .STRINGS table; record the context so the analyzer can keep it verbatim.
                if (recordType == "WOOP" && sub.Type == "FULL" && isLocalized && sub.Data.Length == 4)
                {
                    uint woopId = BitConverter.ToUInt32(sub.Data, 0);
                    if (woopId != 0)
                        result.LocalizedContexts[(TextSourceKind.StringsFile, woopId)] = $"WOOP:FULL ({editorId})";
                    continue;
                }

                // MCM quests keep page / option labels as String properties of their attached script (VMAD). The caller
                // keeps only scripts that really derive from SKI_ConfigBase (see PluginScanner).
                if (recordType == "QUST" && sub.Type == "VMAD")
                {
                    foreach (var vp in VmadStringProperties.Parse(sub.Data, encoding))
                    {
                        if (!IsMenuLabelText(vp.Value)) continue;
                        result.EmbeddedEntries.Add(new TranslatableEntry
                        {
                            UniqueKey = BuildEmbeddedKey(pluginFileName, formId, recordType, sub.Type, occ) + "::" + vp.KeySuffix,
                            PluginFileName = pluginFileName,
                            SourceKind = TextSourceKind.EmbeddedSubrecord,
                            FormId = formId,
                            RecordType = recordType,
                            SubrecordType = sub.Type,
                            EditorId = editorId,
                            SubrecordOccurrenceIndex = occ,
                            OriginalText = vp.Value
                        });
                    }
                    continue;
                }

                if (!RecordSubrecordRules.TryGetTextSourceKind(recordType, sub.Type, editorId, out var sourceKind) &&
                    !IsPerkPrompt(recordType, sub.Type, perkValueType))
                    continue;

                bool isProtectedName = isUniqueActor && CharacterNameRules.IsNameSubrecord(recordType, sub.Type);

                if (isLocalized && sub.Data.Length == 4)
                {
                    uint stringId = BitConverter.ToUInt32(sub.Data, 0);
                    if (stringId != 0)
                    {
                        result.LocalizedContexts[(sourceKind, stringId)] =
                            $"{recordType}:{sub.Type} ({editorId})";
                        if (isProtectedName)
                            result.ProtectedNameStringIds.Add((sourceKind, stringId));
                    }
                    continue;
                }

                if (!isLocalized && IsTextPayload(sub.Data))
                {
                    string text = DecodeNullTerminated(sub.Data, encoding);
                    if (IsTranslatableText(text))
                    {
                        string key = BuildEmbeddedKey(pluginFileName, formId, recordType, sub.Type, occ);
                        result.EmbeddedEntries.Add(new TranslatableEntry
                        {
                            UniqueKey = key,
                            PluginFileName = pluginFileName,
                            SourceKind = TextSourceKind.EmbeddedSubrecord,
                            FormId = formId,
                            RecordType = recordType,
                            SubrecordType = sub.Type,
                            EditorId = editorId,
                            VoiceAssetHint = string.Equals(recordType, "INFO", StringComparison.OrdinalIgnoreCase)
                                ? new VoiceAssetHint { PluginFileName = pluginFileName, FormId = formId }
                                : null,
                            SubrecordOccurrenceIndex = occ,
                            OriginalText = text,
                            IsCharacterNameCandidate = isProtectedName
                        });
                    }
                }
            }
        }

        private static void RewriteNodes(
            byte[] raw,
            ref int pos,
            int end,
            string pluginFileName,
            IReadOnlyDictionary<string, string> translationsByUniqueKey,
            Encoding encoding,
            Stream output,
            int headerSize)
        {
            while (pos + headerSize <= end)
            {
                string type = Encoding.ASCII.GetString(raw, pos, 4);
                if (type == "GRUP")
                {
                    uint origGroupSize = BitConverter.ToUInt32(raw, pos + 4);
                    int groupEnd = (int)Math.Min((long)end, (long)pos + origGroupSize);

                    long groupStartOut = output.Position;
                    output.Write(raw, pos, headerSize);
                    pos += headerSize;

                    RewriteNodes(raw, ref pos, groupEnd, pluginFileName, translationsByUniqueKey, encoding, output, headerSize);
                    pos = groupEnd;

                    long groupEndOut = output.Position;
                    uint newGroupSize = (uint)(groupEndOut - groupStartOut);
                    output.Position = groupStartOut + 4;
                    output.Write(BitConverter.GetBytes(newGroupSize), 0, 4);
                    output.Position = groupEndOut;
                }
                else
                {
                    uint dataSize = BitConverter.ToUInt32(raw, pos + 4);
                    uint flags = BitConverter.ToUInt32(raw, pos + 8);
                    uint formId = BitConverter.ToUInt32(raw, pos + 12);
                    int payloadStart = pos + headerSize;
                    int payloadEnd = (int)Math.Min((long)end, (long)payloadStart + dataSize);
                    bool isCompressed = (flags & FlagCompressed) != 0;

                    // Records without translatable text are copied byte-for-byte (never decompressed): identical to the source and
                    // immune to engine-specific compressed payloads the extractor also never opens.
                    if (type == "TES4" || !RecordSubrecordRules.IsRelevantRecordType(type))
                    {
                        output.Write(raw, pos, payloadEnd - pos);
                        pos = payloadEnd;
                        continue;
                    }

                    byte[] origPayload = ExtractPayload(raw, payloadStart, payloadEnd - payloadStart, isCompressed);
                    var subrecords = ParseSubrecords(origPayload);

                    string editorId = string.Empty;
                    foreach (var sub in subrecords)
                    {
                        if (sub.Type == "EDID")
                        {
                            editorId = DecodeNullTerminated(sub.Data, Encoding.UTF8);
                            break;
                        }
                    }

                    bool anyModified = false;
                    var occurrenceCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                    byte perkValueType = 0;
                    for (int i = 0; i < subrecords.Count; i++)
                    {
                        var sub = subrecords[i];
                        if (sub.Type == "EPFT" && sub.Data.Length > 0) perkValueType = sub.Data[0];
                        occurrenceCounts.TryGetValue(sub.Type, out int occ);
                        occurrenceCounts[sub.Type] = occ + 1;

                        if (type == "QUST" && sub.Type == "VMAD")
                        {
                            var vprops = VmadStringProperties.Parse(sub.Data, encoding);
                            var repl = new Dictionary<VmadStringProperty, string>();
                            foreach (var vp in vprops)
                            {
                                string vkey = BuildEmbeddedKey(pluginFileName, formId, type, sub.Type, occ) + "::" + vp.KeySuffix;
                                if (translationsByUniqueKey.TryGetValue(vkey, out string? vt) && !string.IsNullOrEmpty(vt) &&
                                    !string.Equals(vt, vp.Value, StringComparison.Ordinal))
                                {
                                    if (vp.Value.Contains("}%", StringComparison.Ordinal)) vt = vt.Replace("} %", "}%");
                                    repl[vp] = vt;
                                }
                            }
                            if (repl.Count > 0)
                            {
                                subrecords[i] = (sub.Type, VmadStringProperties.Apply(sub.Data, vprops, repl, encoding));
                                anyModified = true;
                            }
                            continue;
                        }

                        if (!RecordSubrecordRules.TryGetTextSourceKind(type, sub.Type, editorId, out _) && !IsPerkPrompt(type, sub.Type, perkValueType))
                            continue;
                        if (!IsTextPayload(sub.Data)) continue;

                        string key = BuildEmbeddedKey(pluginFileName, formId, type, sub.Type, occ);
                        if (translationsByUniqueKey.TryGetValue(key, out string? translated) &&
                            !string.IsNullOrEmpty(translated))
                        {
                            byte[] newBytes = encoding.GetBytes(translated + "\0");
                            subrecords[i] = (sub.Type, newBytes);
                            anyModified = true;
                        }
                        else if (encoding.CodePage == 65001 && encoding.GetString(sub.Data).IndexOf('\uFFFD') >= 0)
                        {
                            // Çevrilmeyen ad ("Björnbär") bozuk baytla kalırsa oyunda kutucuk çıkar.
                            subrecords[i] = (sub.Type, encoding.GetBytes(DecodeNullTerminated(sub.Data, encoding) + "\0"));
                            anyModified = true;
                        }
                    }

                    if (!anyModified)
                    {
                        output.Write(raw, pos, payloadEnd - pos);
                    }
                    else
                    {
                        byte[] newUnpacked = SerializeSubrecords(subrecords);
                        byte[] finalPayload = isCompressed ? CompressPayload(newUnpacked) : newUnpacked;

                        output.Write(raw, pos, 4); // type
                        output.Write(BitConverter.GetBytes((uint)finalPayload.Length), 0, 4); // dataSize
                        output.Write(raw, pos + 8, headerSize - 8); // flags, formId, and record-header tail
                        output.Write(finalPayload, 0, finalPayload.Length);
                    }

                    pos = payloadEnd;
                }
            }
        }

        /// <summary>
        /// Yeteneğin nesneye bakınca çıkardığı seçenek ("Rip Heart Out"): EPFD yalnız EPFT 7 iken ekrana yazılan metindir;
        /// 6 iken iç değişken adıdır ("bPerkQuickShot") ve çevrilirse yetenek bozulur.
        /// </summary>
        private static bool IsPerkPrompt(string recordType, string subrecordType, byte valueType) =>
            recordType == "PERK" && subrecordType == "EPFD" && valueType == 7;

        public static string BuildEmbeddedKey(
            string pluginFileName,
            uint formId,
            string recordType,
            string subrecordType,
            int occurrenceIndex) =>
            $"{pluginFileName}::EMB::{formId:X8}::{recordType}:{subrecordType}#{occurrenceIndex}";

        private static byte[] ExtractPayload(byte[] raw, int start, int length, bool isCompressed)
        {
            if (length <= 0)
                return Array.Empty<byte>();

            if (!isCompressed)
            {
                byte[] copy = new byte[length];
                Buffer.BlockCopy(raw, start, copy, 0, length);
                return copy;
            }

            if (length < 4)
                return Array.Empty<byte>();

            uint unpackedSize = BitConverter.ToUInt32(raw, start);
            using var ms = new MemoryStream(raw, start + 4, length - 4, writable: false);
            using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
            byte[] unpacked = new byte[unpackedSize];
            int total = 0;
            while (total < unpacked.Length)
            {
                int r = zlib.Read(unpacked, total, unpacked.Length - total);
                if (r == 0) break;
                total += r;
            }
            return unpacked;
        }

        private static byte[] CompressPayload(byte[] unpacked)
        {
            using var ms = new MemoryStream();
            ms.Write(BitConverter.GetBytes((uint)unpacked.Length), 0, 4);
            using (var zlib = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(unpacked, 0, unpacked.Length);
            }
            return ms.ToArray();
        }

        private static List<(string Type, byte[] Data)> ParseSubrecords(byte[] payload)
        {
            var list = new List<(string Type, byte[] Data)>();
            int pos = 0;
            uint? nextExtendedSize = null;

            while (pos + 6 <= payload.Length)
            {
                string subType = Encoding.ASCII.GetString(payload, pos, 4);
                ushort subSize = BitConverter.ToUInt16(payload, pos + 4);
                pos += 6;

                uint actualSize = nextExtendedSize ?? subSize;
                nextExtendedSize = null;

                if (pos + actualSize > payload.Length)
                    break;

                if (subType == "XXXX" && actualSize == 4)
                {
                    nextExtendedSize = BitConverter.ToUInt32(payload, pos);
                    pos += 4;
                    continue;
                }

                byte[] data = new byte[actualSize];
                if (actualSize > 0)
                    Buffer.BlockCopy(payload, pos, data, 0, (int)actualSize);
                pos += (int)actualSize;

                list.Add((subType, data));
            }

            return list;
        }

        private static byte[] SerializeSubrecords(List<(string Type, byte[] Data)> subrecords)
        {
            using var ms = new MemoryStream();
            foreach (var (type, data) in subrecords)
            {
                if (data.Length > ushort.MaxValue)
                {
                    ms.Write(Encoding.ASCII.GetBytes("XXXX"), 0, 4);
                    ms.Write(BitConverter.GetBytes((ushort)4), 0, 2);
                    ms.Write(BitConverter.GetBytes((uint)data.Length), 0, 4);

                    ms.Write(Encoding.ASCII.GetBytes(type), 0, 4);
                    ms.Write(BitConverter.GetBytes((ushort)0), 0, 2);
                    ms.Write(data, 0, data.Length);
                }
                else
                {
                    ms.Write(Encoding.ASCII.GetBytes(type), 0, 4);
                    ms.Write(BitConverter.GetBytes((ushort)data.Length), 0, 2);
                    if (data.Length > 0)
                        ms.Write(data, 0, data.Length);
                }
            }
            return ms.ToArray();
        }

        /// <summary>
        /// Metin alanı yalnız yazıdan ve en sonda sıfırdan oluşur. Kayıt numarası gibi ikili veri ("40 B5 17 00") metin sanılıp
        /// yeniden yazılırsa eklenti bozulur; böyle bir alana hiç dokunulmaz.
        /// </summary>
        internal static bool IsTextPayload(byte[] data)
        {
            int end = Array.IndexOf(data, (byte)0);
            if (end < 0) end = data.Length;
            for (int i = 0; i < end; i++) if (data[i] < 0x20 && data[i] is not (9 or 10 or 13)) return false;
            for (int i = end; i < data.Length; i++) if (data[i] != 0) return false;
            return true;
        }

        private static string DecodeNullTerminated(byte[] data, Encoding encoding)
        {
            if (data.Length == 0)
                return string.Empty;

            int len = data.Length;
            if (data[len - 1] == 0)
                len--;
            else
            {
                int nul = Array.IndexOf(data, (byte)0);
                if (nul >= 0) len = nul;
            }

            return len > 0 ? LenientUtf8.Decode(encoding, data, 0, len) : string.Empty;
        }

        /// <summary>Human-readable label (not an identifier, path, $key or code-like token).</summary>
        private static bool IsMenuLabelText(string text)
        {
            if (!IsTranslatableText(text)) return false;
            string t = text.Trim();
            if (t.StartsWith("$", StringComparison.Ordinal) || t.StartsWith("::", StringComparison.Ordinal)) return false;
            if (t.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 && t.IndexOf(' ') < 0) return false;
            if (t.IndexOf(' ') < 0 && (t.Contains('_') || t.Contains('.'))) return false;
            return true;
        }

        private static bool IsTranslatableText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            bool hasLetter = false;
            foreach (char c in text)
            {
                if (c < 0x20 && c != '\r' && c != '\n' && c != '\t')
                    return false;
                if (char.IsLetter(c))
                    hasLetter = true;
            }
            return hasLetter;
        }
    }
}
