using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests;

/// <summary>
/// Opt-in (AETHER_DIAG=1): compares the Turkish files installed loose in Skyrim SE Data with the originals in the
/// game's BSAs — strings ID sets / DL-IL length prefixes, pex structure outside the string table, SWF font tables.
/// Read-only; writes a report to %TEMP%\aether_diag.txt.
/// </summary>
public sealed class InstalledPatchDiagnosticsTests
{
    private readonly ITestOutputHelper _out;
    public InstalledPatchDiagnosticsTests(ITestOutputHelper o) => _out = o;

    private const string Data = @"C:\Program Files (x86)\Steam\steamapps\common\Skyrim Special Edition\Data";

    [DiagnosticFact]
    public void DiagnoseInstalledSkyrimPatch()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var log = new StringBuilder();
        void L(string s) { log.AppendLine(s); _out.WriteLine(s); }

        var archives = Directory.GetFiles(Data, "*.bsa").Select(p => { try { return ArchiveFactory.Open(p); } catch { return null; } })
            .Where(a => a != null).Cast<IArchiveReader>().ToList();
        byte[]? Original(string rel)
        {
            byte[]? hit = null;
            foreach (var a in archives) if (a.Contains(rel)) hit = a.ReadFile(rel);
            return hit;
        }

        // ---- Strings
        int sBad = 0, sChecked = 0;
        foreach (string f in Directory.GetFiles(Path.Combine(Data, "Strings")))
        {
            string rel = "strings\\" + Path.GetFileName(f).ToLowerInvariant();
            byte[] mine = File.ReadAllBytes(f);
            byte[]? orig = Original(rel);
            var kind = StringsFileCodec.DetectKind(f);
            string issue = ValidateStringsRaw(mine, kind);
            if (orig == null) { L($"STR {Path.GetFileName(f)}: ORIGINAL NOT FOUND in BSA {issue}"); sBad++; continue; }
            var oIds = DirIds(orig); var mIds = DirIds(mine);
            var missing = oIds.Except(mIds).ToList(); var extra = mIds.Except(oIds).ToList();
            sChecked++;
            if (missing.Count > 0 || extra.Count > 0 || issue.Length > 0)
            {
                sBad++;
                L($"STR {Path.GetFileName(f)}: orig={oIds.Count} mine={mIds.Count} missing={missing.Count} extra={extra.Count} {issue}");
            }
        }
        L($"STRINGS checked={sChecked} problems={sBad}");

        // ---- Pex
        int pBad = 0;
        foreach (string f in Directory.GetFiles(Path.Combine(Data, "scripts"), "*.pex"))
        {
            string rel = "scripts\\" + Path.GetFileName(f).ToLowerInvariant();
            byte[] mine = File.ReadAllBytes(f);
            byte[]? orig = Original(rel);
            if (orig == null) { L($"PEX {Path.GetFileName(f)}: ORIGINAL NOT FOUND"); pBad++; continue; }
            try
            {
                var o = PexFileCodec.Read(orig); var m = PexFileCodec.Read(mine);
                bool headSame = orig.AsSpan(0, o.StringTableOffset).SequenceEqual(mine.AsSpan(0, m.StringTableOffset));
                bool tailSame = orig.AsSpan(o.StringTableEnd).SequenceEqual(mine.AsSpan(m.StringTableEnd));
                int changed = Enumerable.Range(0, o.Strings.Count).Count(i => !o.Strings[i].AsSpan().SequenceEqual(m.Strings[i]));
                if (!headSame || !tailSame || o.Strings.Count != m.Strings.Count)
                { pBad++; L($"PEX {Path.GetFileName(f)}: head={headSame} tail={tailSame} strings {o.Strings.Count}->{m.Strings.Count}"); }
                else
                {
                    var diffs = Enumerable.Range(0, o.Strings.Count).Where(i => !o.Strings[i].AsSpan().SequenceEqual(m.Strings[i]))
                        .Select(i => $"[{i}] '{Encoding.UTF8.GetString(o.Strings[i])}' -> '{Encoding.UTF8.GetString(m.Strings[i])}'");
                    L($"PEX {Path.GetFileName(f)} ok, changed={changed}: " + string.Join(" | ", diffs.Take(4)));
                }
            }
            catch (Exception ex) { pBad++; L($"PEX {Path.GetFileName(f)}: PARSE FAIL {ex.Message}"); }
        }
        L($"PEX problems={pBad}");

        // ---- SWF fonts
        string swfPath = Path.Combine(Data, "Interface", "fonts_en.swf");
        byte[]? oSwf = Original("interface\\fonts_en.swf");
        L($"SWF original found={oSwf != null}");
        if (oSwf != null) DescribeSwf("ORIG", oSwf, L);
        DescribeSwf("MINE", File.ReadAllBytes(swfPath), L);

        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_diag.txt"), log.ToString());
        foreach (var a in archives) a.Dispose();
    }

    [DiagnosticFact]
    public void PatchOriginalSkyrimFontWithCurrentPatcher()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var log = new StringBuilder();
        void L(string s) { log.AppendLine(s); _out.WriteLine(s); }

        var archives = Directory.GetFiles(Data, "*.bsa").Select(p => { try { return ArchiveFactory.Open(p); } catch { return null; } })
            .Where(a => a != null).Cast<IArchiveReader>().ToList();
        byte[]? orig = null;
        foreach (var a in archives) if (a.Contains("interface\\fonts_en.swf")) orig = a.ReadFile("interface\\fonts_en.swf");
        foreach (var a in archives) a.Dispose();
        Assert.NotNull(orig);

        var (patched, report) = BethesdaTrTranslator.Core.Fonts.SwfTurkishFontPatcher.PatchTurkishGlyphs(orig!);
        L($"REPORT modified={report.WasModified} fonts={report.FontsPatched} glyphs={report.GlyphsInjected} msg={report.Message}");
        Assert.True(report.WasModified);
        DescribeSwf("NEW", patched, L);
        File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "aether_fonts_en_new.swf"), patched);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_font_new.txt"), log.ToString());
        Assert.DoesNotContain("PROBLEM", log.ToString());
        Assert.DoesNotContain("MISMATCH", log.ToString());
    }

    [DiagnosticFact]
    public void DescribeReferenceTurkishFonts()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var log = new StringBuilder();
        void L(string s) => log.AppendLine(s);
        string d = Path.Combine(Path.GetTempPath(), "aether_ref_files");
        foreach (string n in new[] { "interface__fonts_tr.swf", "interface__fonts_console.swf" })
            DescribeSwf(n, File.ReadAllBytes(Path.Combine(d, n)), L);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_ref_fonts.txt"), log.ToString());
    }

    private static HashSet<uint> DirIds(byte[] raw)
    {
        uint count = BitConverter.ToUInt32(raw, 0);
        var ids = new HashSet<uint>();
        for (int i = 0; i < count; i++) ids.Add(BitConverter.ToUInt32(raw, 8 + i * 8));
        return ids;
    }

    private static string ValidateStringsRaw(byte[] raw, StringsFileKind kind)
    {
        uint count = BitConverter.ToUInt32(raw, 0), size = BitConverter.ToUInt32(raw, 4);
        long dataStart = 8 + count * 8L;
        if (dataStart + size != raw.Length) return $"SIZE MISMATCH header={size} actual={raw.Length - dataStart}";
        int bad = 0;
        for (int i = 0; i < count; i++)
        {
            long off = dataStart + BitConverter.ToUInt32(raw, 8 + i * 8 + 4);
            if (off >= raw.Length) { bad++; continue; }
            if (kind == StringsFileKind.Strings) continue;
            uint len = BitConverter.ToUInt32(raw, (int)off);
            long end = off + 4 + len;
            if (len == 0 || end > raw.Length || raw[end - 1] != 0 || Array.IndexOf(raw, (byte)0, (int)off + 4, (int)len - 1) >= 0) bad++;
        }
        return bad == 0 ? string.Empty : $"BAD ENTRIES={bad}";
    }

    private static void DescribeSwf(string label, byte[] swf, Action<string> L)
    {
        byte[] body;
        if (swf[0] == (byte)'C')
        {
            using var z = new ZLibStream(new MemoryStream(swf, 8, swf.Length - 8), CompressionMode.Decompress);
            using var ms = new MemoryStream(); z.CopyTo(ms); body = ms.ToArray();
        }
        else if (swf[0] == (byte)'F') body = swf.AsSpan(8).ToArray();
        else { L($"{label}: unknown SWF signature {(char)swf[0]}"); return; }
        uint declared = BitConverter.ToUInt32(swf, 4);
        L($"{label}: sig={(char)swf[0]} ver={swf[3]} declaredLen={declared} actualLen={body.Length + 8}");
        int nbits = body[0] >> 3; int rectBytes = (5 + nbits * 4 + 7) / 8;
        int p = rectBytes + 4;
        var glyphCounts = new Dictionary<int, int>();
        while (p + 2 <= body.Length)
        {
            ushort tcl = BitConverter.ToUInt16(body, p); p += 2;
            int code = tcl >> 6; int len = tcl & 0x3F;
            if (len == 0x3F) { len = BitConverter.ToInt32(body, p); p += 4; }
            if (code == 0) break;
            if (p + len > body.Length) { L($"{label}: TAG {code} OVERRUNS FILE"); return; }
            if (code == 75 || code == 48) L($"{label}:  " + DescribeFont3(body, p, len, glyphCounts));
            else if (code == 73)
            {
                int fid = BitConverter.ToUInt16(body, p);
                int zones = (len - 3) / 10;
                glyphCounts.TryGetValue(fid, out int g);
                L($"{label}:  AlignZones font={fid} records={zones} rem={(len - 3) % 10} glyphs={g}{(zones != g ? "  <<< MISMATCH" : "")}");
            }
            else if (code != 88 && code != 1 && code != 9 && code != 69 && code != 77 && code != 56)
                L($"{label}:  tag {code} len {len}");
            p += len;
        }
    }

    private static string DescribeFont3(byte[] b, int p, int len, Dictionary<int, int> glyphCounts)
    {
        int start = p, end = p + len;
        int id = BitConverter.ToUInt16(b, p); p += 2;
        byte flags = b[p++]; p++; // lang
        int nameLen = b[p++]; string name = Encoding.UTF8.GetString(b, p, nameLen).TrimEnd('\0'); p += nameLen;
        int n = BitConverter.ToUInt16(b, p); p += 2;
        glyphCounts[id] = n;
        bool wide = (flags & 0x08) != 0, layout = (flags & 0x80) != 0;
        int tableStart = p;
        var offs = new long[n];
        for (int i = 0; i < n; i++) { offs[i] = wide ? BitConverter.ToUInt32(b, p) : BitConverter.ToUInt16(b, p); p += wide ? 4 : 2; }
        long codeOff = n == 0 && !layout ? 0 : (wide ? BitConverter.ToUInt32(b, p) : BitConverter.ToUInt16(b, p));
        if (n > 0 || layout) p += wide ? 4 : 2;
        var problems = new List<string>();
        for (int i = 1; i < n; i++) if (offs[i] < offs[i - 1]) { problems.Add($"offset{i} not ascending"); break; }
        if (n > 0 && offs[0] != (n + 1) * (wide ? 4 : 2)) problems.Add($"offset0={offs[0]} expected {(n + 1) * (wide ? 4 : 2)}");
        int codeAbs = tableStart + (int)codeOff;
        if (codeAbs > end) return $"FONT {id} '{name}' n={n} CODE TABLE OUT OF TAG";
        bool wideCodes = (flags & 0x04) != 0;
        var codes = new List<int>();
        int q = codeAbs;
        for (int i = 0; i < n; i++) { codes.Add(wideCodes ? BitConverter.ToUInt16(b, q) : b[q]); q += wideCodes ? 2 : 1; }
        for (int i = 1; i < codes.Count; i++) if (codes[i] <= codes[i - 1]) { problems.Add($"codes not ascending at {i} ({codes[i - 1]:X}->{codes[i]:X})"); break; }
        if (layout)
        {
            q += 6; // ascent, descent, leading
            q += 2 * n; // advances
            // bounds: n RECTs, each byte-aligned
            for (int i = 0; i < n; i++) { int nb = b[q] >> 3; q += (5 + nb * 4 + 7) / 8; }
            int kc = BitConverter.ToUInt16(b, q); q += 2;
            q += kc * (wideCodes ? 6 : 4);
        }
        if (q != end) problems.Add($"layout ends at {q - start} but tag len {len}");
        string tr = string.Join("", new[] { 0x15E, 0x15F, 0x11E, 0x11F, 0x130, 0x131 }.Select(c => codes.Contains(c) ? "+" : "-"));
        return $"FONT {id} '{name}' glyphs={n} wide={wide} layout={layout} TR(ŞşĞğİı)={tr} {(problems.Count == 0 ? "OK" : "PROBLEM: " + string.Join("; ", problems))}";
    }
}
