using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace BethesdaTrTranslator.Core.Fonts
{
    public sealed class SwfPatchReport
    {
        public bool WasModified { get; set; }
        public int FontsInspected { get; set; }
        public int FontsPatched { get; set; }
        public int GlyphsInjected { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Surgically patches Bethesda Scaleform/Flash fonts_en.swf (DefineFont2 / DefineFont3)
    /// to add missing Turkish glyphs (ğ, Ğ, ı, İ, ş, Ş) using the font's own original vector outlines
    /// without adding any external font or altering the game's original font style.
    /// </summary>
    public static class SwfTurkishFontPatcher
    {
        private static readonly ushort[] TurkishCodes =
        {
            0x011E, // Ğ
            0x011F, // ğ
            0x0130, // İ
            0x0131, // ı
            0x015E, // Ş
            0x015F  // ş
        };

        // Batı Avrupa fontlarında hazır gelir; Fallout 76'nın etiket fontu (Berlin Sans) gibi yalnız İngilizce çizilmiş fontlarda yoktur
        // ve "SÜRE" ekranda "S RE" okunuyordu. Fontta olana dokunulmaz.
        private static readonly ushort[] SharedLatinCodes = { 0x00C7, 0x00D6, 0x00DC, 0x00E7, 0x00F6, 0x00FC };

        private static char BaseLetter(ushort code) => code switch
        {
            0x011E => 'G', 0x011F => 'g', 0x0130 => 'I', 0x0131 => 'i', 0x015E => 'S', 0x015F => 's',
            0x00C7 => 'C', 0x00D6 => 'O', 0x00DC => 'U', 0x00E7 => 'c', 0x00F6 => 'o', 0x00FC => 'u',
            _ => '\0'
        };

        // Makes the hook of "J" read clearly as a J (not as a plain I) by raising the hook's tip; runs once (guarded by tip height).
        private static byte[] DeepenJHook(byte[] shape, int coordScale)
        {
            try
            {
                var contours = SwfShapeCodec.DecodeContours(shape);
                if (contours.Count != 1) return shape;
                var c = contours[0];
                var xs = new List<int> { c.StartX }; xs.AddRange(c.Segments.Select(s => s.Ax));
                var ys = new List<int> { c.StartY }; ys.AddRange(c.Segments.Select(s => s.Ay));
                int minY = ys.Min();
                if (minY > -1000) return shape;
                int upperLeft = int.MaxValue;
                for (int i = 0; i < xs.Count; i++)
                    if (ys[i] < minY / 2) upperLeft = Math.Min(upperLeft, xs[i]);
                int raise = Math.Abs(minY) / 12;
                // Hook tip = points left of the stem in the lower part; skip if already raised.
                int tipTop = int.MinValue;
                for (int i = 0; i < xs.Count; i++)
                    if (xs[i] < upperLeft && ys[i] > minY / 2) tipTop = Math.Max(tipTop, -ys[i]);
                int highest = int.MaxValue;
                for (int i = 0; i < xs.Count; i++)
                    if (xs[i] < upperLeft && ys[i] > minY / 2) highest = Math.Min(highest, ys[i]);
                if (highest == int.MaxValue || highest < -raise * 2) return shape;

                void Fix(ref int x, ref int y)
                {
                    if (x < upperLeft && y > minY / 2 && y < -raise / 2) y -= raise;
                }
                int sx = c.StartX, sy = c.StartY; Fix(ref sx, ref sy); c.StartX = sx; c.StartY = sy;
                foreach (var seg in c.Segments)
                {
                    int ax = seg.Ax, ay = seg.Ay; Fix(ref ax, ref ay); seg.Ax = ax; seg.Ay = ay;
                    if (seg.IsCurve) { int cx = seg.Cx, cy = seg.Cy; Fix(ref cx, ref cy); seg.Cx = cx; seg.Cy = cy; }
                }
                return SwfShapeCodec.EncodeContours(contours);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or IndexOutOfRangeException or InvalidOperationException)
            {
                return shape;
            }
        }

        public static bool ValidateStructure(byte[]? swfBytes)
        {
            try
            {
                if (swfBytes == null || swfBytes.Length < 12) return false;
                string signature = Encoding.ASCII.GetString(swfBytes, 0, 3);
                if (signature is not "FWS" and not "CWS") return false;
                uint expectedLength = BitConverter.ToUInt32(swfBytes, 4);
                if (expectedLength < 12 || expectedLength > 256 * 1024 * 1024) return false;
                byte[] body;
                if (signature == "FWS")
                {
                    if (expectedLength != swfBytes.Length) return false;
                    body = swfBytes[8..];
                }
                else
                {
                    using var input = new MemoryStream(swfBytes, 8, swfBytes.Length - 8, writable: false);
                    using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                    using var output = new MemoryStream();
                    zlib.CopyTo(output);
                    body = output.ToArray();
                    if (body.LongLength + 8 != expectedLength) return false;
                }

                var reader = new SwfBitReader(body);
                reader.ReadRect();
                reader.AlignToByte();
                int position = reader.BytePosition + 4;
                if (position > body.Length) return false;
                while (position + 2 <= body.Length)
                {
                    ushort tagHeader = BitConverter.ToUInt16(body, position);
                    int tagType = tagHeader >> 6;
                    int tagLength = tagHeader & 0x3F;
                    int headerLength = 2;
                    if (tagLength == 0x3F)
                    {
                        if (position + 6 > body.Length) return false;
                        int longLength = BitConverter.ToInt32(body, position + 2);
                        if (longLength < 0) return false;
                        tagLength = longLength;
                        headerLength = 6;
                    }
                    long end = (long)position + headerLength + tagLength;
                    if (end > body.Length) return false;
                    position = (int)end;
                    if (tagType == 0) return tagLength == 0;
                }
                return false;
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or IndexOutOfRangeException or OverflowException)
            {
                return false;
            }
        }

        public static (byte[] PatchedBytes, SwfPatchReport Report) PatchTurkishGlyphs(byte[] swfBytes, bool regenerate = false)
        {
            try { return PatchTurkishGlyphsCore(swfBytes, regenerate); }
            catch (Exception ex) when (ex is IOException or ArgumentException or IndexOutOfRangeException or OverflowException)
            {
                return (swfBytes ?? Array.Empty<byte>(), new SwfPatchReport { Message = $"SWF yapısı güvenli okunamadı; kaynak korunuyor ({ex.GetType().Name})." });
            }
        }

        private static (byte[] PatchedBytes, SwfPatchReport Report) PatchTurkishGlyphsCore(byte[] swfBytes, bool regenerate)
        {
            var report = new SwfPatchReport();
            if (swfBytes == null || swfBytes.Length < 12)
            {
                report.Message = "Geçersiz SWF verisi.";
                return (swfBytes ?? Array.Empty<byte>(), report);
            }

            string sig = Encoding.ASCII.GetString(swfBytes, 0, 3);
            if (sig != "FWS" && sig != "CWS")
            {
                report.Message = $"Desteklenmeyen SWF imzası: {sig}";
                return (swfBytes, report);
            }

            if (!ValidateStructure(swfBytes))
            {
                report.Message = "SWF yapısal doğrulaması başarısız; kaynak değişmeden bırakıldı.";
                return (swfBytes, report);
            }

            byte version = swfBytes[3];
            byte[] body = DecompressBodyIfNeeded(swfBytes, sig);

            var reader = new SwfBitReader(body);
            var frameSize = reader.ReadRect();
            reader.AlignToByte();
            int pos = reader.BytePosition;

            ushort frameRate = BitConverter.ToUInt16(body, pos);
            ushort frameCount = BitConverter.ToUInt16(body, pos + 2);
            pos += 4;

            int tagsStart = pos;
            var zoneMaps = new Dictionary<ushort, int[]>();
            using var outBody = new MemoryStream(body.Length + 8192);
            outBody.Write(body, 0, pos); // RECT + frameRate + frameCount

            while (pos + 2 <= body.Length)
            {
                ushort tagHeader = BitConverter.ToUInt16(body, pos);
                int tagType = tagHeader >> 6;
                int shortLen = tagHeader & 0x3F;
                int headerLen = 2;
                int tagLen = shortLen;
                if (shortLen == 0x3F)
                {
                    if (pos + 6 > body.Length) break;
                    tagLen = BitConverter.ToInt32(body, pos + 2);
                    headerLen = 6;
                }

                int payloadStart = pos + headerLen;
                int payloadEnd = Math.Min(body.Length, payloadStart + tagLen);
                byte[] tagPayload = new byte[payloadEnd - payloadStart];
                Buffer.BlockCopy(body, payloadStart, tagPayload, 0, tagPayload.Length);

                if (tagType == 48 || tagType == 75) // DefineFont2 or DefineFont3
                {
                    report.FontsInspected++;
                    var (newPayload, added, fontId, zoneSource) = PatchDefineFontTag(tagPayload, isDefineFont3: tagType == 75, regenerate);
                    if (added > 0 && zoneSource != null)
                    {
                        tagPayload = newPayload;
                        zoneMaps[fontId] = zoneSource;
                        report.FontsPatched++;
                        report.GlyphsInjected += added;
                        report.WasModified = true;
                    }
                }
                else if (tagType == 73 && tagPayload.Length >= 3 &&
                         zoneMaps.TryGetValue(BitConverter.ToUInt16(tagPayload, 0), out int[]? zoneMap))
                {
                    // DefineFontAlignZones must keep exactly one record per glyph, in glyph order.
                    tagPayload = RebuildAlignZones(tagPayload, zoneMap);
                }

                WriteTag(outBody, tagType, tagPayload);
                pos = payloadEnd;

                if (tagType == 0)
                    break;
            }

            if (!report.WasModified)
            {
                report.Message = report.FontsInspected == 0
                    ? "SWF içinde gömülü font etiketi bulunamadı."
                    : "Orijinal font zaten tüm Türkçe harfleri içeriyor.";
                return (swfBytes, report);
            }

            byte[] finalBody = outBody.ToArray();
            // The original must be internally consistent for us to judge the result; the result must stay consistent
            // (ascending code tables, one align-zone record per glyph). Otherwise the game may refuse/crash on the font.
            if (!FontTablesConsistent(body, tagsStart, requireAscending: true, out _) ||
                !FontTablesConsistent(finalBody, tagsStart, requireAscending: true, out _))
            {
                report.WasModified = false;
                report.FontsPatched = 0;
                report.GlyphsInjected = 0;
                report.Message = "Font tabloları tutarlılık denetimini geçemedi; font değiştirilmeden bırakıldı.";
                return (swfBytes, report);
            }

            uint uncompressedLen = (uint)(8 + finalBody.Length);
            using var finalSwf = new MemoryStream();
            finalSwf.Write(Encoding.ASCII.GetBytes(sig), 0, 3);
            finalSwf.WriteByte(version);
            finalSwf.Write(BitConverter.GetBytes(uncompressedLen), 0, 4);

            if (sig == "CWS")
            {
                using var zlib = new ZLibStream(finalSwf, CompressionLevel.Optimal, leaveOpen: true);
                zlib.Write(finalBody, 0, finalBody.Length);
            }
            else
            {
                finalSwf.Write(finalBody, 0, finalBody.Length);
            }

            byte[] patched = finalSwf.ToArray();
            if (!ValidateStructure(patched))
            {
                report.WasModified = false;
                report.FontsPatched = 0;
                report.GlyphsInjected = 0;
                report.Message = "Yama sonrası SWF doğrulaması başarısız; bozuk çıktı iptal edildi ve kaynak korunuyor.";
                return (swfBytes, report);
            }
            report.Message = $"{report.FontsPatched} orijinal font tablosuna {report.GlyphsInjected} Türkçe glif eklendi.";
            return (patched, report);
        }

        private static byte[] DecompressBodyIfNeeded(byte[] swfBytes, string sig)
        {
            if (sig == "FWS")
            {
                byte[] copy = new byte[swfBytes.Length - 8];
                Buffer.BlockCopy(swfBytes, 8, copy, 0, copy.Length);
                return copy;
            }

            using var ms = new MemoryStream(swfBytes, 8, swfBytes.Length - 8, writable: false);
            using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            return output.ToArray();
        }

        private static void WriteTag(Stream s, int tagType, byte[] payload)
        {
            if (payload.Length >= 63 || tagType == 48 || tagType == 75)
            {
                if (payload.Length >= 63)
                {
                    ushort hdr = (ushort)((tagType << 6) | 0x3F);
                    s.Write(BitConverter.GetBytes(hdr), 0, 2);
                    s.Write(BitConverter.GetBytes(payload.Length), 0, 4);
                    s.Write(payload, 0, payload.Length);
                    return;
                }
            }

            ushort shortHdr = (ushort)((tagType << 6) | (payload.Length & 0x3F));
            s.Write(BitConverter.GetBytes(shortHdr), 0, 2);
            if (payload.Length > 0)
                s.Write(payload, 0, payload.Length);
        }

        // Decorative / symbol / button fonts must never receive Latin Turkish glyphs.
        private static readonly string[] SkippedFontNameParts =
        {
            "daedric", "dwemer", "falmer", "mage script", "dragon", "symbol", "controller", "button", "unreadable"
        };

        private static (byte[] Payload, int AddedCount, ushort FontId, int[]? ZoneSource) PatchDefineFontTag(byte[] payload, bool isDefineFont3, bool regenerate)
        {
            if (payload.Length < 10)
                return (payload, 0, 0, null);

            int p = 0;
            ushort fontId = BitConverter.ToUInt16(payload, p); p += 2;
            byte flags = payload[p++];
            byte langCode = payload[p++];
            byte nameLen = payload[p++];
            if (p + nameLen + 2 > payload.Length)
                return (payload, 0, fontId, null);

            byte[] nameBytes = new byte[nameLen];
            Buffer.BlockCopy(payload, p, nameBytes, 0, nameLen);
            p += nameLen;

            string fontName = Encoding.UTF8.GetString(nameBytes).ToLowerInvariant();
            if (SkippedFontNameParts.Any(fontName.Contains))
                return (payload, 0, fontId, null);

            ushort numGlyphs = BitConverter.ToUInt16(payload, p); p += 2;
            if (numGlyphs == 0)
                return (payload, 0, fontId, null);

            bool hasLayout = (flags & 0x80) != 0;
            bool wideOffsets = (flags & 0x08) != 0;
            bool wideCodes = (flags & 0x04) != 0;

            int offsetTableStart = p;
            int offsetEntrySize = wideOffsets ? 4 : 2;
            var offsets = new uint[numGlyphs];
            for (int i = 0; i < numGlyphs; i++)
            {
                offsets[i] = wideOffsets ? BitConverter.ToUInt32(payload, p) : BitConverter.ToUInt16(payload, p);
                p += offsetEntrySize;
            }

            uint codeTableOffset = wideOffsets ? BitConverter.ToUInt32(payload, p) : BitConverter.ToUInt16(payload, p);
            p += offsetEntrySize;

            int glyphShapesEnd = offsetTableStart + (int)codeTableOffset;
            if (glyphShapesEnd > payload.Length)
                return (payload, 0, fontId, null);

            var shapes = new List<byte[]>(numGlyphs);
            for (int i = 0; i < numGlyphs; i++)
            {
                int start = offsetTableStart + (int)offsets[i];
                int end = (i + 1 < numGlyphs) ? offsetTableStart + (int)offsets[i + 1] : glyphShapesEnd;
                if (start < 0 || end < start || end > payload.Length)
                    return (payload, 0, fontId, null);

                byte[] shapeBytes = new byte[end - start];
                Buffer.BlockCopy(payload, start, shapeBytes, 0, shapeBytes.Length);
                shapes.Add(shapeBytes);
            }

            p = glyphShapesEnd;
            int codeSize = wideCodes ? 2 : 1;
            if (p + numGlyphs * codeSize > payload.Length)
                return (payload, 0, fontId, null);

            var codes = new List<ushort>(numGlyphs);
            for (int i = 0; i < numGlyphs; i++)
            {
                ushort code = wideCodes ? BitConverter.ToUInt16(payload, p) : payload[p];
                codes.Add(code);
                p += codeSize;
            }

            short ascent = 0, descent = 0, leading = 0;
            var advances = new List<short>();
            var bounds = new List<SwfRect>();
            var kernings = new List<(ushort C1, ushort C2, short Adj)>();

            if (hasLayout && p + 6 <= payload.Length)
            {
                ascent = BitConverter.ToInt16(payload, p); p += 2;
                descent = BitConverter.ToInt16(payload, p); p += 2;
                leading = BitConverter.ToInt16(payload, p); p += 2;

                for (int i = 0; i < numGlyphs && p + 2 <= payload.Length; i++)
                {
                    advances.Add(BitConverter.ToInt16(payload, p));
                    p += 2;
                }

                var rectReader = new SwfBitReader(payload, p);
                for (int i = 0; i < numGlyphs; i++)
                {
                    bounds.Add(rectReader.ReadRect());
                }
                rectReader.AlignToByte();
                p = rectReader.BytePosition;

                if (p + 2 <= payload.Length)
                {
                    ushort kernCount = BitConverter.ToUInt16(payload, p); p += 2;
                    for (int i = 0; i < kernCount && p + (codeSize * 2 + 2) <= payload.Length; i++)
                    {
                        ushort c1 = wideCodes ? BitConverter.ToUInt16(payload, p) : payload[p];
                        p += codeSize;
                        ushort c2 = wideCodes ? BitConverter.ToUInt16(payload, p) : payload[p];
                        p += codeSize;
                        short adj = BitConverter.ToInt16(payload, p);
                        p += 2;
                        kernings.Add((c1, c2, adj));
                    }
                }
            }

            var indexByCode = new Dictionary<ushort, int>();
            for (int i = 0; i < codes.Count; i++)
                indexByCode[codes[i]] = i;

            // Only patch fonts that contain standard Latin letters ('g', 'i', 's')
            if (!indexByCode.ContainsKey('i') || !indexByCode.ContainsKey('s') || !indexByCode.ContainsKey('g'))
                return (payload, 0, fontId, null);

            // Per-glyph tables must stay parallel; otherwise we cannot safely insert glyphs.
            if (hasLayout && (advances.Count != numGlyphs || bounds.Count != numGlyphs))
                return (payload, 0, fontId, null);

            // Re-generate Turkish glyphs from scratch: drop any previously added (possibly misplaced dot/cedilla/breve) versions first.
            var keep = Enumerable.Range(0, codes.Count).ToList();
            var original = shapes.ToArray();
            for (int i = codes.Count - 1; i >= 0; i--)
            {
                bool shared = SharedLatinCodes.Contains(codes[i]);
                if (!shared && !TurkishCodes.Contains(codes[i])) continue;
                // Kodu olup çizimi olmayan harf de ekranda boşluk bırakır.
                bool blank = SwfShapeCodec.DecodeContours(shapes[i]).Count == 0 && indexByCode.TryGetValue(BaseLetter(codes[i]), out int letter)
                    && SwfShapeCodec.DecodeContours(original[letter]).Count > 0;
                if (!blank && (shared || !regenerate)) continue;
                shapes.RemoveAt(i); codes.RemoveAt(i); keep.RemoveAt(i);
                if (hasLayout) { advances.RemoveAt(i); bounds.RemoveAt(i); }
            }
            indexByCode.Clear();
            for (int i = 0; i < codes.Count; i++)
                indexByCode[codes[i]] = i;

            int addedCount = 0;
            int coordScale = isDefineFont3 ? 20 : 1;

            // Build every new glyph from the ORIGINAL glyph indices first, then insert them in code order.
            var pending = new List<(ushort Code, byte[] Shape, short Advance, SwfRect Bound, int BaseIndex)>();
            foreach (ushort targetCode in TurkishCodes.Concat(SharedLatinCodes))
            {
                if (indexByCode.ContainsKey(targetCode))
                    continue;

                if (!TryBuildTurkishGlyph(
                    targetCode,
                    indexByCode,
                    shapes,
                    advances,
                    bounds,
                    coordScale,
                    // Fallout 4 terminalinin fontunda da çengel nokta kadar kalıyor, "Hoş" ekranda "Hos" okunuyordu.
                    fontName.StartsWith("skyrimbooks_", StringComparison.Ordinal) ? 1.7 : fontName.StartsWith("share-tech", StringComparison.Ordinal) ? 2.4 : 1.0,
                    out byte[] newShape,
                    out short newAdvance,
                    out SwfRect newBound))
                {
                    continue;
                }

                pending.Add((targetCode, newShape, newAdvance, newBound, BaseGlyphIndex(targetCode, indexByCode)));
            }

            // Kitap ve el yazısı fontlarında ” ’ … – — yok; oyun yerine kutucuk çiziyordu. Fontta olanlara dokunulmaz.
            foreach (var (code, bases, repeat, rotate) in PunctuationSources)
            {
                if (indexByCode.ContainsKey(code)) continue;
                foreach (ushort baseCode in bases)
                {
                    if (!indexByCode.TryGetValue(baseCode, out int at)) continue;
                    var contours = SwfShapeCodec.DecodeContours(shapes[at]);
                    if (contours.Count == 0) continue;
                    short step = at < advances.Count ? advances[at] : (short)(500 * coordScale);
                    if (step * repeat > short.MaxValue) break;
                    var built = new List<SwfContour>();
                    var box = ComputeBounds(contours);
                    for (int n = 0; n < repeat; n++)
                        foreach (var c in contours)
                        {
                            var copy = c.Clone();
                            if (rotate && baseCode is 0x201C or 0x201D) copy.Transform((x, y) => (box.XMin + box.XMax - x, box.YMin + box.YMax - y));
                            copy.Translate(step * n, 0);
                            built.Add(copy);
                        }
                    pending.Add((code, SwfShapeCodec.EncodeContours(built), (short)(step * repeat), ComputeBounds(built), at));
                    break;
                }
            }

            if (regenerate && Encoding.ASCII.GetString(nameBytes, 0, nameLen).StartsWith("Futura", StringComparison.Ordinal)
                && indexByCode.TryGetValue(0x4A, out int jIndex))
            {
                shapes[jIndex] = DeepenJHook(shapes[jIndex], coordScale);
            }

            if (pending.Count == 0)
                return (payload, 0, fontId, null);

            // zoneSource[newIndex] = original glyph index whose align-zone record that glyph uses.
            var zoneSource = keep.ToList();
            foreach (var g in pending.OrderBy(x => x.Code))
            {
                // Keep the code table ascending (Flash/Scaleform expect a sorted table): insert before the first larger code.
                int at = codes.Count;
                for (int i = 0; i < codes.Count; i++)
                {
                    if (codes[i] > g.Code) { at = i; break; }
                }

                shapes.Insert(at, g.Shape);
                codes.Insert(at, g.Code);
                zoneSource.Insert(at, keep[g.BaseIndex]);
                if (hasLayout)
                {
                    advances.Insert(at, g.Advance);
                    bounds.Insert(at, g.Bound);
                }
                addedCount++;
            }

            // Force WideCodes so Unicode > 255 fits; upgrade WideOffsets if total shape bytes exceed ushort range
            byte newFlags = (byte)(flags | 0x04); // FontFlagsWideCodes
            int totalShapesBytes = shapes.Sum(s => s.Length);
            bool newWideOffsets = wideOffsets || ((shapes.Count + 1) * 4 + totalShapesBytes > ushort.MaxValue - 256);
            if (newWideOffsets)
                newFlags |= 0x08;

            using var ms = new MemoryStream(payload.Length + 2048);
            ms.Write(BitConverter.GetBytes(fontId), 0, 2);
            ms.WriteByte(newFlags);
            ms.WriteByte(langCode);
            ms.WriteByte(nameLen);
            ms.Write(nameBytes, 0, nameLen);
            ms.Write(BitConverter.GetBytes((ushort)shapes.Count), 0, 2);

            int newOffsetEntrySize = newWideOffsets ? 4 : 2;
            uint runningOffset = (uint)((shapes.Count + 1) * newOffsetEntrySize);
            foreach (byte[] s in shapes)
            {
                WriteOffset(ms, runningOffset, newWideOffsets);
                runningOffset += (uint)s.Length;
            }
            WriteOffset(ms, runningOffset, newWideOffsets); // CodeTableOffset

            foreach (byte[] s in shapes)
                ms.Write(s, 0, s.Length);

            foreach (ushort c in codes)
                ms.Write(BitConverter.GetBytes(c), 0, 2);

            if (hasLayout)
            {
                ms.Write(BitConverter.GetBytes(ascent), 0, 2);
                ms.Write(BitConverter.GetBytes(descent), 0, 2);
                ms.Write(BitConverter.GetBytes(leading), 0, 2);

                foreach (short adv in advances)
                    ms.Write(BitConverter.GetBytes(adv), 0, 2);

                var rectWriter = new SwfBitWriter();
                foreach (var b in bounds)
                {
                    rectWriter.WriteRect(b);
                    rectWriter.AlignToByte();
                }
                byte[] rectBytes = rectWriter.ToArray();
                ms.Write(rectBytes, 0, rectBytes.Length);

                ms.Write(BitConverter.GetBytes((ushort)kernings.Count), 0, 2);
                foreach (var (c1, c2, adj) in kernings)
                {
                    ms.Write(BitConverter.GetBytes(c1), 0, 2);
                    ms.Write(BitConverter.GetBytes(c2), 0, 2);
                    ms.Write(BitConverter.GetBytes(adj), 0, 2);
                }
            }

            return (ms.ToArray(), addedCount, fontId, zoneSource.ToArray());
        }

        private static readonly (ushort Code, ushort[] Bases, int Repeat, bool Rotate)[] PunctuationSources =
        {
            (0x2013, new ushort[] { 0x2014, '-' }, 1, false),
            (0x2014, new ushort[] { 0x2013, '-' }, 1, false),
            (0x2018, new ushort[] { '\'' }, 1, false),
            (0x2019, new ushort[] { '\'' }, 1, false),
            (0x201C, new ushort[] { 0x201D, '"' }, 1, true),
            (0x201D, new ushort[] { 0x201C, '"' }, 1, true),
            (0x2026, new ushort[] { '.' }, 3, false),
        };

        private static int BaseGlyphIndex(ushort targetCode, Dictionary<ushort, int> indexByCode)
        {
            return indexByCode[BaseLetter(targetCode)];
        }

        /// <summary>Rewrites a DefineFontAlignZones tag so it has one record per glyph in the font's new glyph order.</summary>
        private static byte[] RebuildAlignZones(byte[] payload, int[] zoneSource)
        {
            // payload: FontId(2) + CSMTableHint(1) + records[numGlyphs]; record = NumZoneData(1) + 4*N + mask(1)
            var records = new List<byte[]>();
            int p = 3;
            while (p < payload.Length)
            {
                int len = 1 + payload[p] * 4 + 1;
                if (p + len > payload.Length)
                    throw new IOException("DefineFontAlignZones kaydı beklenmedik biçimde bitti.");
                var rec = new byte[len];
                Buffer.BlockCopy(payload, p, rec, 0, len);
                records.Add(rec);
                p += len;
            }

            if (zoneSource.Length == 0 || zoneSource.Max() >= records.Count)
                throw new IOException("DefineFontAlignZones kayıt sayısı glif sayısıyla uyuşmuyor.");

            using var ms = new MemoryStream(payload.Length + zoneSource.Length * 10);
            ms.Write(payload, 0, 3);
            foreach (int src in zoneSource)
                ms.Write(records[src], 0, records[src].Length);
            return ms.ToArray();
        }

        private static bool FontTablesConsistent(byte[] body, int pos, bool requireAscending, out string problem)
        {
            problem = string.Empty;
            var glyphCounts = new Dictionary<ushort, int>();
            while (pos + 2 <= body.Length)
            {
                ushort hdr = BitConverter.ToUInt16(body, pos);
                int type = hdr >> 6;
                int len = hdr & 0x3F;
                int hl = 2;
                if (len == 0x3F) { len = BitConverter.ToInt32(body, pos + 2); hl = 6; }
                int ps = pos + hl;
                if (ps + len > body.Length) { problem = "etiket sınırı aşıldı"; return false; }

                if (type == 48 || type == 75)
                {
                    ushort id = BitConverter.ToUInt16(body, ps);
                    byte flags = body[ps + 2];
                    int nameLen = body[ps + 4];
                    int p = ps + 5 + nameLen;
                    int n = BitConverter.ToUInt16(body, p); p += 2;
                    bool wideOff = (flags & 0x08) != 0;
                    bool wideCodes = (flags & 0x04) != 0;
                    int offStart = p;
                    p += (wideOff ? 4 : 2) * n;
                    uint codeOff = wideOff ? BitConverter.ToUInt32(body, p) : BitConverter.ToUInt16(body, p);
                    p = offStart + (int)codeOff;
                    int prev = -1;
                    for (int i = 0; i < n; i++)
                    {
                        int code = wideCodes ? BitConverter.ToUInt16(body, p) : body[p];
                        p += wideCodes ? 2 : 1;
                        if (requireAscending && code <= prev) { problem = $"font {id}: kod tablosu sıralı değil ({i})"; return false; }
                        prev = code;
                    }
                    if (p > ps + len) { problem = $"font {id}: kod tablosu etiket dışına taşıyor"; return false; }
                    glyphCounts[id] = n;
                }
                else if (type == 73 && len >= 3)
                {
                    ushort id = BitConverter.ToUInt16(body, ps);
                    int p = ps + 3;
                    int end = ps + len;
                    int records = 0;
                    while (p < end) { p += 1 + body[p] * 4 + 1; records++; }
                    if (p != end) { problem = $"font {id}: AlignZones kayıtları bozuk"; return false; }
                    if (glyphCounts.TryGetValue(id, out int glyphs) && glyphs != records)
                    {
                        problem = $"font {id}: AlignZones {records} kayıt, font {glyphs} glif";
                        return false;
                    }
                }

                pos = ps + len;
                if (type == 0) break;
            }
            return true;
        }

        private static bool TryBuildTurkishGlyph(
            ushort targetCode,
            Dictionary<ushort, int> indexByCode,
            List<byte[]> shapes,
            List<short> advances,
            List<SwfRect> bounds,
            int coordScale,
            double cedillaScale,
            out byte[] newShape,
            out short newAdvance,
            out SwfRect newBound)
        {
            newShape = Array.Empty<byte>();
            newAdvance = 0;
            newBound = new SwfRect(0, 0, 0, 0);

            char baseChar = BaseLetter(targetCode);

            if (baseChar == '\0' || !indexByCode.TryGetValue(baseChar, out int baseIdx))
                return false;

            var baseContours = SwfShapeCodec.DecodeContours(shapes[baseIdx]);
            if (baseContours.Count == 0)
                return false;

            newAdvance = baseIdx < advances.Count ? advances[baseIdx] : (short)(500 * coordScale);
            // Use the real outline extents (the font's bounds table can be padded/offset, which displaced the dot/cedilla/breve).
            var baseRect = ComputeBounds(baseContours);

            var resultContours = new List<SwfContour>();

            if (targetCode == 0x0131) // ı = 'i' without top dot contour
            {
                if (baseContours.Count >= 2)
                {
                    // Keep the taller / lower stem contour(s), drop the smallest upper contour (the dot)
                    var dotContour = baseContours.OrderBy(c => c.AreaEstimate).ThenBy(c => c.MaxY).First();
                    foreach (var c in baseContours)
                    {
                        if (!ReferenceEquals(c, dotContour))
                            resultContours.Add(c.Clone());
                    }
                }
                else
                {
                    resultContours.AddRange(baseContours.Select(c => c.Clone()));
                }
            }
            else if (targetCode == 0x0130) // İ = 'I' + dot copied from 'i'
            {
                resultContours.AddRange(baseContours.Select(c => c.Clone()));
                if (indexByCode.TryGetValue('i', out int lowerIIdx))
                {
                    var iContours = SwfShapeCodec.DecodeContours(shapes[lowerIIdx]);
                    if (iContours.Count >= 2)
                    {
                        var dot = iContours.OrderBy(c => c.AreaEstimate).ThenBy(c => c.MaxY).First().Clone();
                        int targetCenterX = (baseRect.XMin + baseRect.XMax) / 2;
                        int dotCenterX = (dot.MinX + dot.MaxX) / 2;
                        int gap = Math.Max(40 * coordScale / 20, (dot.MaxY - dot.MinY) / 2);
                        int shiftX = targetCenterX - dotCenterX;
                        int shiftY = (baseRect.YMin - gap) - dot.MaxY;
                        dot.Translate(shiftX, shiftY);
                        resultContours.Add(dot);
                    }
                }
            }
            else if (targetCode is 0x015E or 0x015F or 0x00C7 or 0x00E7) // Ş / ş = S/s + cedilla from Ç/ç
            {
                resultContours.AddRange(baseContours.Select(c => c.Clone()));
                char cedillaSource = targetCode == 0x015E ? 'Ç' : 'ç';
                bool copied = false;

                if (indexByCode.TryGetValue(cedillaSource, out int cedIdx) ||
                    indexByCode.TryGetValue('ç', out cedIdx))
                {
                    var cContours = SwfShapeCodec.DecodeContours(shapes[cedIdx]);
                    if (cContours.Count >= 2)
                    {
                        // Cedilla is the lower-most contour (largest MaxY)
                        var cedilla = cContours.OrderByDescending(c => c.MaxY).First().Clone();
                        int targetCenterX = (baseRect.XMin + baseRect.XMax) / 2;
                        int cedCenterX = (cedilla.MinX + cedilla.MaxX) / 2;
                        int shiftX = targetCenterX - cedCenterX;
                        int shiftY = baseRect.YMax - cedilla.MinY - Math.Max(1, (cedilla.MaxY - cedilla.MinY) / 4);
                        cedilla.Translate(shiftX, shiftY);
                        // El yazısı ve kitap fontunun çengeli küçük puntoda kayboluyor, "ş" düz "s" gibi okunuyordu.
                        if (cedillaScale > 1)
                        {
                            int topY = cedilla.MinY;
                            cedilla.Transform((x, y) => ((int)(targetCenterX + (x - targetCenterX) * cedillaScale), (int)(topY + (y - topY) * cedillaScale)));
                        }
                        resultContours.Add(cedilla);
                        copied = true;
                    }
                }

                if (!copied)
                {
                    var drawn = CreateCedillaContour(baseRect, coordScale);
                    if (cedillaScale > 1)
                    {
                        // Çengel, eğik harfin tam ortasına değil gövdenin en alt noktasına bağlanır.
                        int band = baseRect.YMax - Math.Max(1, (baseRect.YMax - baseRect.YMin) / 12);
                        var low = baseContours.SelectMany(c => c.Segments).Where(g => g.Ay >= band).Select(g => g.Ax).ToList();
                        int foot = low.Count > 0 ? (int)low.Average() : (baseRect.XMin + baseRect.XMax) / 2;
                        double size = (baseRect.YMax - baseRect.YMin) * (targetCode is 0x015E or 0x00C7 ? 0.26 : 0.38);
                        // Kalemle çekilmiş gibi incelen çengel; terminal fontunda "ç"ninki gibi kalın ve köşeli.
                        drawn = SwfContour.FromPolygon((cedillaScale > 2 ? new (double X, double Y)[]
                        {
                            (-0.2, 0), (0.42, 0), (0.42, 0.55), (0.17, 0.85), (-0.5, 0.85), (-0.5, 0.5), (-0.03, 0.5), (-0.03, 0.3), (-0.2, 0.3)
                        } : new (double X, double Y)[]
                        {
                            (-0.08, -0.12), (0.24, -0.12), (0.17, 0.2), (0.42, 0.33), (0.45, 0.55), (0.24, 0.8), (-0.12, 0.96), (-0.5, 1.0),
                            (-0.52, 0.92), (-0.18, 0.84), (0.06, 0.7), (0.14, 0.52), (0.06, 0.42), (-0.14, 0.36)
                        }).Select(q => ((int)(foot + q.X * size), (int)(baseRect.YMax + q.Y * size))).ToArray());
                    }
                    resultContours.Add(drawn);
                }
            }
            else if (targetCode == 0x011E || targetCode == 0x011F) // Ğ / ğ = G/g + breve arc
            {
                resultContours.AddRange(baseContours.Select(c => c.Clone()));
                resultContours.Add(CreateBreveContour(baseRect, coordScale));
            }

            else // Ö Ü ö ü = harf + 'i' noktasından iki nokta
            {
                resultContours.AddRange(baseContours.Select(c => c.Clone()));
                var iContours = indexByCode.TryGetValue('i', out int iIdx) ? SwfShapeCodec.DecodeContours(shapes[iIdx]) : new List<SwfContour>();
                SwfContour dot;
                if (iContours.Count >= 2)
                    dot = iContours.OrderBy(c => c.AreaEstimate).ThenBy(c => c.MaxY).First();
                else
                {
                    int side = Math.Max(60 * coordScale / 20, (baseRect.YMax - baseRect.YMin) / 7);
                    dot = SwfContour.FromPolygon(new[] { (0, 0), (side, 0), (side, side), (0, side) });
                }
                int width = dot.MaxX - dot.MinX, height = dot.MaxY - dot.MinY;
                int half = Math.Max(width * 7 / 10, (baseRect.XMax - baseRect.XMin) * 22 / 100);
                int center = (baseRect.XMin + baseRect.XMax) / 2, gap = Math.Max(40 * coordScale / 20, height / 2);
                foreach (int side in new[] { -half, half })
                {
                    var copy = dot.Clone();
                    copy.Translate(center + side - (dot.MinX + dot.MaxX) / 2, baseRect.YMin - gap - dot.MaxY);
                    resultContours.Add(copy);
                }
            }

            newBound = ComputeBounds(resultContours);
            newShape = SwfShapeCodec.EncodeContours(resultContours);
            return newShape.Length > 0;
        }

        private static SwfContour CreateBreveContour(SwfRect baseRect, int coordScale)
        {
            int unit = Math.Max(60 * coordScale / 20, (baseRect.YMax - baseRect.YMin) / 14); // ~ stem width, keeps the breve visible at small sizes
            int width = Math.Max(240 * coordScale / 20, (baseRect.XMax - baseRect.XMin) * 6 / 10);
            int halfW = width / 2;
            int cx = (baseRect.XMin + baseRect.XMax) / 2;
            int thick = unit;
            int drop = Math.Max(thick + unit / 2, width * 45 / 100);
            int bottomY = baseRect.YMin - Math.Max(unit * 7 / 10, 30 * coordScale / 20);
            int topY = bottomY - drop;

            // Smooth U-shaped breve polygon
            var pts = new (int X, int Y)[]
            {
                (cx - halfW, topY),
                (cx - halfW + thick, topY),
                (cx - halfW / 3, bottomY - thick),
                (cx + halfW / 3, bottomY - thick),
                (cx + halfW - thick, topY),
                (cx + halfW, topY),
                (cx + halfW / 2, bottomY),
                (cx - halfW / 2, bottomY)
            };
            return SwfContour.FromPolygon(pts);
        }

        private static SwfContour CreateCedillaContour(SwfRect baseRect, int coordScale)
        {
            int cx = (baseRect.XMin + baseRect.XMax) / 2;
            int w = Math.Max(140 * coordScale / 20, (baseRect.XMax - baseRect.XMin) / 4);
            int h = Math.Max(150 * coordScale / 20, w);
            int t = Math.Max(40 * coordScale / 20, w / 3);
            int topY = baseRect.YMax - t / 2;

            var pts = new (int X, int Y)[]
            {
                (cx, topY),
                (cx + t, topY),
                (cx + w / 2, topY + h / 2),
                (cx + t / 2, topY + h),
                (cx - w / 2, topY + h),
                (cx - w / 2, topY + h - t),
                (cx, topY + h - t),
                (cx + t / 2, topY + h / 2)
            };
            return SwfContour.FromPolygon(pts);
        }

        private static SwfRect ComputeBounds(List<SwfContour> contours)
        {
            if (contours.Count == 0) return new SwfRect(0, 0, 0, 0);
            int minX = contours.Min(c => c.MinX);
            int maxX = contours.Max(c => c.MaxX);
            int minY = contours.Min(c => c.MinY);
            int maxY = contours.Max(c => c.MaxY);
            return new SwfRect(minX, maxX, minY, maxY);
        }

        private static void WriteOffset(Stream s, uint val, bool wide)
        {
            if (wide)
                s.Write(BitConverter.GetBytes(val), 0, 4);
            else
                s.Write(BitConverter.GetBytes((ushort)val), 0, 2);
        }
    }

    public readonly record struct SwfRect(int XMin, int XMax, int YMin, int YMax);

    internal sealed class SwfSegment
    {
        public bool IsCurve { get; init; }
        public int Cx { get; set; }
        public int Cy { get; set; }
        public int Ax { get; set; }
        public int Ay { get; set; }
    }

    internal sealed class SwfContour
    {
        public int StartX { get; set; }
        public int StartY { get; set; }
        public List<SwfSegment> Segments { get; } = new();

        public int MinX => Math.Min(StartX, Segments.Select(s => s.Ax).DefaultIfEmpty(StartX).Min());
        public int MaxX => Math.Max(StartX, Segments.Select(s => s.Ax).DefaultIfEmpty(StartX).Max());
        public int MinY => Math.Min(StartY, Segments.Select(s => s.Ay).DefaultIfEmpty(StartY).Min());
        public int MaxY => Math.Max(StartY, Segments.Select(s => s.Ay).DefaultIfEmpty(StartY).Max());
        public long AreaEstimate => (long)(MaxX - MinX) * (MaxY - MinY);

        public SwfContour Clone()
        {
            var c = new SwfContour { StartX = StartX, StartY = StartY };
            foreach (var seg in Segments)
            {
                c.Segments.Add(new SwfSegment
                {
                    IsCurve = seg.IsCurve,
                    Cx = seg.Cx,
                    Cy = seg.Cy,
                    Ax = seg.Ax,
                    Ay = seg.Ay
                });
            }
            return c;
        }

        public void Translate(int dx, int dy)
        {
            StartX += dx;
            StartY += dy;
            foreach (var seg in Segments)
            {
                seg.Cx += dx;
                seg.Cy += dy;
                seg.Ax += dx;
                seg.Ay += dy;
            }
        }

        public void Transform(Func<int, int, (int X, int Y)> map)
        {
            (StartX, StartY) = map(StartX, StartY);
            foreach (var seg in Segments)
            {
                if (seg.IsCurve) (seg.Cx, seg.Cy) = map(seg.Cx, seg.Cy);
                (seg.Ax, seg.Ay) = map(seg.Ax, seg.Ay);
            }
        }

        public static SwfContour FromPolygon((int X, int Y)[] pts)
        {
            var c = new SwfContour { StartX = pts[0].X, StartY = pts[0].Y };
            for (int i = 1; i < pts.Length; i++)
            {
                c.Segments.Add(new SwfSegment { IsCurve = false, Ax = pts[i].X, Ay = pts[i].Y });
            }
            c.Segments.Add(new SwfSegment { IsCurve = false, Ax = pts[0].X, Ay = pts[0].Y });
            return c;
        }
    }

    internal static class SwfShapeCodec
    {
        public static List<SwfContour> DecodeContours(byte[] shapeBytes)
        {
            var contours = new List<SwfContour>();
            if (shapeBytes.Length == 0)
                return contours;

            var br = new SwfBitReader(shapeBytes);
            int numFillBits = (int)br.ReadUB(4);
            int numLineBits = (int)br.ReadUB(4);

            int curX = 0, curY = 0;
            SwfContour? current = null;

            while (br.HasMoreBits(6))
            {
                bool typeFlag = br.ReadBit();
                if (!typeFlag)
                {
                    uint stateFlags = br.ReadUB(5);
                    if (stateFlags == 0)
                        break; // EndShapeRecord

                    bool stateNewStyles = (stateFlags & 0x10) != 0;
                    bool stateLineStyle = (stateFlags & 0x08) != 0;
                    bool stateFillStyle1 = (stateFlags & 0x04) != 0;
                    bool stateFillStyle0 = (stateFlags & 0x02) != 0;
                    bool stateMoveTo = (stateFlags & 0x01) != 0;

                    if (stateMoveTo)
                    {
                        int moveBits = (int)br.ReadUB(5);
                        curX = br.ReadSB(moveBits);
                        curY = br.ReadSB(moveBits);

                        current = new SwfContour { StartX = curX, StartY = curY };
                        contours.Add(current);
                    }

                    if (stateFillStyle0) _ = br.ReadUB(numFillBits);
                    if (stateFillStyle1) _ = br.ReadUB(numFillBits);
                    if (stateLineStyle) _ = br.ReadUB(numLineBits);
                    if (stateNewStyles) break; // Not expected in font glyph shapes
                }
                else
                {
                    bool straightFlag = br.ReadBit();
                    int numBits = (int)br.ReadUB(4) + 2;

                    if (current == null)
                    {
                        current = new SwfContour { StartX = curX, StartY = curY };
                        contours.Add(current);
                    }

                    if (straightFlag)
                    {
                        bool generalLine = br.ReadBit();
                        int dx = 0, dy = 0;
                        if (generalLine)
                        {
                            dx = br.ReadSB(numBits);
                            dy = br.ReadSB(numBits);
                        }
                        else
                        {
                            bool vertFlag = br.ReadBit();
                            if (vertFlag) dy = br.ReadSB(numBits);
                            else dx = br.ReadSB(numBits);
                        }
                        curX += dx;
                        curY += dy;
                        current.Segments.Add(new SwfSegment { IsCurve = false, Ax = curX, Ay = curY });
                    }
                    else
                    {
                        int cx = curX + br.ReadSB(numBits);
                        int cy = curY + br.ReadSB(numBits);
                        int ax = cx + br.ReadSB(numBits);
                        int ay = cy + br.ReadSB(numBits);
                        curX = ax;
                        curY = ay;
                        current.Segments.Add(new SwfSegment { IsCurve = true, Cx = cx, Cy = cy, Ax = ax, Ay = ay });
                    }
                }
            }

            return contours;
        }

        public static byte[] EncodeContours(List<SwfContour> contours)
        {
            var bw = new SwfBitWriter();
            bw.WriteUB(1, 4); // NumFillBits = 1
            bw.WriteUB(0, 4); // NumLineBits = 0

            bool firstMove = true;
            foreach (var c in contours)
            {
                if (c.Segments.Count == 0) continue;

                // StyleChangeRecord: MoveTo (+ FillStyle1 = 1 on first move)
                bw.WriteBit(false); // TypeFlag = 0
                bw.WriteBit(false); // StateNewStyles
                bw.WriteBit(false); // StateLineStyle
                bw.WriteBit(firstMove); // StateFillStyle1
                bw.WriteBit(false); // StateFillStyle0
                bw.WriteBit(true); // StateMoveTo

                int moveBits = Math.Max(1, SwfBitWriter.MinSignedBits(c.StartX, c.StartY));
                bw.WriteUB((uint)moveBits, 5);
                bw.WriteSB(c.StartX, moveBits);
                bw.WriteSB(c.StartY, moveBits);
                if (firstMove)
                {
                    bw.WriteUB(1, 1); // FillStyle1 = 1
                    firstMove = false;
                }

                int curX = c.StartX, curY = c.StartY;
                foreach (var seg in c.Segments)
                {
                    if (!seg.IsCurve)
                    {
                        int dx = seg.Ax - curX;
                        int dy = seg.Ay - curY;
                        int bits = Math.Max(2, SwfBitWriter.MinSignedBits(dx, dy));
                        bw.WriteBit(true); // Edge
                        bw.WriteBit(true); // Straight
                        bw.WriteUB((uint)(bits - 2), 4);
                        bw.WriteBit(true); // GeneralLine
                        bw.WriteSB(dx, bits);
                        bw.WriteSB(dy, bits);
                        curX = seg.Ax;
                        curY = seg.Ay;
                    }
                    else
                    {
                        int dcx = seg.Cx - curX;
                        int dcy = seg.Cy - curY;
                        int dax = seg.Ax - seg.Cx;
                        int day = seg.Ay - seg.Cy;
                        int bits = Math.Max(2, SwfBitWriter.MinSignedBits(dcx, dcy, dax, day));
                        bw.WriteBit(true); // Edge
                        bw.WriteBit(false); // Curved
                        bw.WriteUB((uint)(bits - 2), 4);
                        bw.WriteSB(dcx, bits);
                        bw.WriteSB(dcy, bits);
                        bw.WriteSB(dax, bits);
                        bw.WriteSB(day, bits);
                        curX = seg.Ax;
                        curY = seg.Ay;
                    }
                }
            }

            // EndShapeRecord (6 zero bits)
            bw.WriteUB(0, 6);
            bw.AlignToByte();
            return bw.ToArray();
        }
    }

    internal sealed class SwfBitReader
    {
        private readonly byte[] _data;
        private int _bytePos;
        private int _bitPos;

        public int BytePosition => _bytePos;

        public SwfBitReader(byte[] data, int bytePos = 0)
        {
            _data = data;
            _bytePos = bytePos;
        }

        public bool HasMoreBits(int count) => ((_data.Length - _bytePos) * 8 - _bitPos) >= count;

        public void AlignToByte()
        {
            if (_bitPos > 0)
            {
                _bytePos++;
                _bitPos = 0;
            }
        }

        public bool ReadBit()
        {
            if (_bytePos >= _data.Length) return false;
            bool val = ((_data[_bytePos] >> (7 - _bitPos)) & 1) != 0;
            _bitPos++;
            if (_bitPos == 8)
            {
                _bitPos = 0;
                _bytePos++;
            }
            return val;
        }

        public uint ReadUB(int bits)
        {
            uint val = 0;
            for (int i = 0; i < bits; i++)
            {
                val = (val << 1) | (ReadBit() ? 1u : 0u);
            }
            return val;
        }

        public int ReadSB(int bits)
        {
            if (bits == 0) return 0;
            uint raw = ReadUB(bits);
            uint signBit = 1u << (bits - 1);
            if ((raw & signBit) != 0)
            {
                return (int)(raw | (~0u << bits));
            }
            return (int)raw;
        }

        public SwfRect ReadRect()
        {
            int nBits = (int)ReadUB(5);
            int xMin = ReadSB(nBits);
            int xMax = ReadSB(nBits);
            int yMin = ReadSB(nBits);
            int yMax = ReadSB(nBits);
            return new SwfRect(xMin, xMax, yMin, yMax);
        }
    }

    internal sealed class SwfBitWriter
    {
        private readonly List<byte> _bytes = new();
        private byte _current;
        private int _bitPos;

        public void WriteBit(bool bit)
        {
            if (bit)
                _current |= (byte)(1 << (7 - _bitPos));
            _bitPos++;
            if (_bitPos == 8)
            {
                _bytes.Add(_current);
                _current = 0;
                _bitPos = 0;
            }
        }

        public void WriteUB(uint value, int bits)
        {
            for (int i = bits - 1; i >= 0; i--)
                WriteBit(((value >> i) & 1) != 0);
        }

        public void WriteSB(int value, int bits)
        {
            WriteUB((uint)value, bits);
        }

        public void WriteRect(SwfRect rect)
        {
            int nBits = MinSignedBits(rect.XMin, rect.XMax, rect.YMin, rect.YMax);
            WriteUB((uint)nBits, 5);
            WriteSB(rect.XMin, nBits);
            WriteSB(rect.XMax, nBits);
            WriteSB(rect.YMin, nBits);
            WriteSB(rect.YMax, nBits);
        }

        public void AlignToByte()
        {
            if (_bitPos > 0)
            {
                _bytes.Add(_current);
                _current = 0;
                _bitPos = 0;
            }
        }

        public byte[] ToArray()
        {
            var copy = new List<byte>(_bytes);
            if (_bitPos > 0)
                copy.Add(_current);
            return copy.ToArray();
        }

        public static int MinSignedBits(params int[] values)
        {
            int maxBits = 1;
            foreach (int v in values)
            {
                int needed = 1;
                if (v > 0)
                {
                    needed = 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)v) + 1;
                }
                else if (v < 0)
                {
                    needed = 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)~v) + 1;
                }
                if (needed > maxBits) maxBits = needed;
            }
            return Math.Min(31, maxBits);
        }
    }
}


