using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests;

/// <summary>Opt-in (AETHER_DIAG=1): for each quarantined translated pex, which game BSAs carry that script and do their versions differ?</summary>
public sealed class ScriptVersionDiagnosticsTests
{
    private const string Game = @"C:\Program Files (x86)\Steam\steamapps\common\Skyrim Special Edition";

    [DiagnosticFact]
    public void WhichArchiveVersionWasTranslated()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        string q = Path.Combine(Game, "BethesdaTrTranslator_ElleKurulum_20261215_215245", "karantina", "scripts");
        var archives = Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa")
            .Select(p => (Name: Path.GetFileName(p), R: SafeOpen(p))).Where(a => a.R != null).ToList();
        var sb = new StringBuilder();
        foreach (string f in Directory.GetFiles(q, "*.pex"))
        {
            string rel = "scripts\\" + Path.GetFileName(f).ToLowerInvariant();
            var mine = PexFileCodec.Read(File.ReadAllBytes(f));
            var hits = archives.Where(a => a.R!.Contains(rel)).Select(a =>
            {
                byte[] raw = a.R!.ReadFile(rel);
                var p = PexFileCodec.Read(raw);
                bool sameCode = raw.AsSpan(p.StringTableEnd).SequenceEqual(File.ReadAllBytes(f).AsSpan(mine.StringTableEnd));
                return $"{a.Name}({raw.Length}b,{(sameCode ? "SAME" : "DIFF")})";
            }).ToList();
            sb.AppendLine($"{Path.GetFileName(f)}: {string.Join(", ", hits)}");
        }
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_pexver.txt"), sb.ToString());
        foreach (var a in archives) a.R!.Dispose();
    }

    [DiagnosticFact]
    public void DumpResourcePackStrings()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var sb = new StringBuilder();
        string q = Path.Combine(Game, "BethesdaTrTranslator_ElleKurulum_20261215_215245", "karantina");
        foreach (string name in new[] { "_ResourcePack_English.STRINGS", "ccbgssse001-fish_English.STRINGS" })
        {
            string mine = Directory.GetFiles(q, name, SearchOption.AllDirectories).First();
            byte[] m = File.ReadAllBytes(mine);
            byte[]? o = null;
            string where = "?";
            foreach (string bsa in Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa"))
            {
                var r = SafeOpen(bsa); if (r == null) continue;
                string rel = "strings\\" + name.ToLowerInvariant();
                if (r.Contains(rel)) { o = r.ReadFile(rel); where = Path.GetFileName(bsa); }
                r.Dispose();
            }
            sb.AppendLine($"== {name} orig-in={where} orig={o?.Length} mine={m.Length}");
            sb.AppendLine("MINE head: " + BitConverter.ToString(m, 0, Math.Min(96, m.Length)));
            if (o != null) sb.AppendLine("ORIG head: " + BitConverter.ToString(o, 0, Math.Min(96, o.Length)));
            if (o != null && m.Length < 2000)
            {
                sb.AppendLine("MINE all: " + BitConverter.ToString(m));
                sb.AppendLine("ORIG all: " + BitConverter.ToString(o));
            }
        }
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_strdump.txt"), sb.ToString());
    }

    [DiagnosticFact]
    public void ExtractOriginalResourcePack()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        string name = "_resourcepack_english.strings";
        foreach (string bsa in Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa"))
        {
            var r = SafeOpen(bsa); if (r == null) continue;
            if (r.Contains("strings\\" + name)) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "aether_orig_resourcepack.STRINGS"), r.ReadFile("strings\\" + name));
            r.Dispose();
        }
    }

    [DiagnosticFact]
    public void ReencodeQuarantinedResourcePackDeduped()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        string q = Path.Combine(Game, "BethesdaTrTranslator_ElleKurulum_20261215_215245", "karantina");
        string mine = Directory.GetFiles(q, "_ResourcePack_English.STRINGS", SearchOption.AllDirectories).First();
        var enc = new UTF8Encoding(false);
        var entries = StringsFileCodec.Read(File.ReadAllBytes(mine), StringsFileKind.Strings, enc);
        File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "aether_resourcepack_dedup.STRINGS"), StringsFileCodec.Write(entries, StringsFileKind.Strings, enc));
    }

    [DiagnosticFact]
    public void CompareFormatTokensBaseTables()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var enc = new UTF8Encoding(false);
        var fmt = new System.Text.RegularExpressions.Regex(@"%[-+ #0]*\d*(?:\.\d+)?[hlL]?[diouxXeEfgGcsSpn%]|%");
        var tag = new System.Text.RegularExpressions.Regex(@"<[^<>]*>|[<>]");
        var sb = new StringBuilder();
        var archives = Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa").Select(SafeOpen).Where(a => a != null).Cast<IArchiveReader>().ToList();
        foreach (string mine in Directory.GetFiles(Path.Combine(Game, "Data", "Strings")))
        {
            string name = Path.GetFileName(mine);
            var kind = StringsFileCodec.DetectKind(name);
            byte[]? o = null;
            foreach (var a in archives) if (a.Contains("strings\\" + name.ToLowerInvariant())) o = a.ReadFile("strings\\" + name.ToLowerInvariant());
            if (o == null) { sb.AppendLine($"== {name}: no original"); continue; }
            var orig = StringsFileCodec.Read(o, kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            var my = StringsFileCodec.Read(File.ReadAllBytes(mine), kind, enc);
            int fmtBad = 0, tagBad = 0, missing = 0;
            var samples = new List<string>();
            var myIds = new HashSet<uint>(my.Select(e => e.Id));
            missing = orig.Keys.Count(k => !myIds.Contains(k));
            foreach (var e in my)
            {
                if (!orig.TryGetValue(e.Id, out string? en)) continue;
                string F(string s) => string.Join(" ", fmt.Matches(s).Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal));
                string T(string s) => string.Join(" ", tag.Matches(s).Select(m => m.Value.ToLowerInvariant()).OrderBy(x => x, StringComparer.Ordinal));
                bool fb = F(en) != F(e.Text), tb = T(en) != T(e.Text);
                if (fb) fmtBad++;
                if (tb) tagBad++;
                if ((fb || tb) && samples.Count < 40) samples.Add($"  [{(fb ? "FMT" : "")}{(tb ? "TAG" : "")}] id={e.Id}\n    EN: {Trunc(en)}\n    TR: {Trunc(e.Text)}");
            }
            sb.AppendLine($"== {name}: entries mine={my.Count} orig={orig.Count} missingIds={missing} fmtMismatch={fmtBad} tagMismatch={tagBad}");
            foreach (var s in samples) sb.AppendLine(s);
        }
        foreach (var a in archives) a.Dispose();
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_fmtcheck.txt"), sb.ToString());
    }

    /// <summary>Kurulu oyunun credits.txt görev başlıklarını çevrimiçi çevirmenle çevirir (ad soyadlar dokunulmaz).</summary>
    [DiagnosticFact]
    public async System.Threading.Tasks.Task WriteTurkishCredits()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        byte[] src;
        using (var a = ArchiveFactory.Open(Path.Combine(Game, "Data", "Skyrim - Interface.bsa")))
            src = a.ReadFile("interface\\credits.txt");
        var headings = CreditsTextCodec.ReadHeadings(src);
        var unique = headings.Select(h => h.Text).Distinct(StringComparer.Ordinal).ToList();
        var tr = new Dictionary<string, string>(StringComparer.Ordinal);
        using var translator = new BethesdaTrTranslator.Core.Translation.KeylessOnlineTranslator();
        for (int i = 0; i < unique.Count; i += 40)
        {
            var chunk = unique.Skip(i).Take(40).ToList();
            var res = await translator.TranslateBatchAsync(chunk.Select(t => t.ToLowerInvariant()).ToList());
            for (int k = 0; k < chunk.Count && k < res.Count; k++)
                if (!string.IsNullOrWhiteSpace(res[k])) tr[chunk[k]] = res[k];
        }
        var map = headings.Where(h => tr.ContainsKey(h.Text)).ToDictionary(h => h.Index, h => tr[h.Text]);
        string outDir = Path.Combine(Path.GetTempPath(), "aether_credits");
        Directory.CreateDirectory(outDir);
        File.WriteAllBytes(Path.Combine(outDir, "credits.txt"), CreditsTextCodec.Write(src, map));
        File.WriteAllLines(Path.Combine(outDir, "pairs.txt"), unique.Select(u => u + "\t=>\t" + (tr.TryGetValue(u, out var t) ? t : "(YOK)")));
    }

    /// <summary>Karantinadaki ham tablolarımızı uygulamanın motor güvenliği kapısından geçirir (onar / İngilizceye dön).</summary>
    [DiagnosticFact]
    public void WriteRepairedBaseTables()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var enc = new UTF8Encoding(false);
        string src = Path.Combine(Game, "BethesdaTrTranslator_ElleKurulum_20261215_215245", "karantina", "Test_Bizim_Temel", "Strings");
        string outDir = Path.Combine(Path.GetTempPath(), "aether_repaired");
        Directory.CreateDirectory(outDir);
        var archives = Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa").Select(SafeOpen).Where(a => a != null).Cast<IArchiveReader>().ToList();
        var sb = new StringBuilder();
        foreach (string mine in Directory.GetFiles(src))
        {
            string name = Path.GetFileName(mine), v = "strings\\" + name.ToLowerInvariant();
            var kind = StringsFileCodec.DetectKind(name);
            byte[]? o = null; foreach (var a in archives) if (a.Contains(v)) o = a.ReadFile(v);
            if (o == null) { sb.AppendLine($"{name}: orijinal yok, atlandı"); continue; }
            var orig = StringsFileCodec.Read(o, kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            var my = StringsFileCodec.Read(File.ReadAllBytes(mine), kind, enc);
            int repaired = 0, reverted = 0;
            foreach (var e in my)
            {
                if (!orig.TryGetValue(e.Id, out string? en)) continue;
                if (BethesdaTrTranslator.Core.Translation.TagProtector.IsEngineSafe(en, e.Text)) continue;
                if (BethesdaTrTranslator.Core.Translation.TagProtector.TryRepairEngineText(en, e.Text, out string f)) { e.Text = f; repaired++; }
                else { e.Text = en; reverted++; }
            }
            File.WriteAllBytes(Path.Combine(outDir, name), StringsFileCodec.Write(my, kind, enc));
            sb.AppendLine($"{name}: onarilan={repaired} ingilizceye_donen={reverted}/{my.Count}");
        }
        foreach (var a in archives) a.Dispose();
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_repaired.txt"), sb.ToString());
    }

    /// <summary>Kurulu tabloların satır satır Türkçe kapsamı: çevrilmiş / İngilizce kalmış / çevrilmesi gerekmeyen / motor-güvensiz.</summary>
    [DiagnosticFact]
    public void MeasureInstalledCoverage()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var enc = new UTF8Encoding(false);
        var letters = new System.Text.RegularExpressions.Regex(@"[A-Za-z]{2,}");
        var sb = new StringBuilder();
        var untranslated = new StringBuilder();
        var archives = Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa").Select(SafeOpen).Where(a => a != null).Cast<IArchiveReader>().ToList();
        int gT = 0, gTr = 0, gSame = 0, gNoNeed = 0, gUnsafe = 0;
        foreach (string mine in Directory.GetFiles(Path.Combine(Game, "Data", "Strings")))
        {
            string name = Path.GetFileName(mine), v = "strings\\" + name.ToLowerInvariant();
            var kind = StringsFileCodec.DetectKind(name);
            byte[]? o = null; foreach (var a in archives) if (a.Contains(v)) o = a.ReadFile(v);
            if (o == null) { sb.AppendLine($"{name}: orijinal yok"); continue; }
            var orig = StringsFileCodec.Read(o, kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            int total = 0, tr = 0, same = 0, noNeed = 0, unsafeN = 0;
            foreach (var e in StringsFileCodec.Read(File.ReadAllBytes(mine), kind, enc))
            {
                if (!orig.TryGetValue(e.Id, out string? en) || string.IsNullOrWhiteSpace(en)) continue;
                total++;
                string bare = BethesdaTrTranslator.Core.Translation.TagProtector.TokenPattern.Replace(en, " ");
                if (!string.Equals(en, e.Text, StringComparison.Ordinal))
                {
                    tr++;
                    if (!BethesdaTrTranslator.Core.Translation.TagProtector.IsEngineSafe(en, e.Text)) unsafeN++;
                }
                else if (!letters.IsMatch(bare)) noNeed++;
                else { same++; untranslated.AppendLine($"{name}\t{e.Id}\t{Trunc(en).Replace("\n", " ").Replace("\r", " ")}"); }
            }
            sb.AppendLine($"{name}: toplam={total} cevrilen={tr} ingilizce_kalan={same} gereksiz={noNeed} motor_guvensiz={unsafeN} oran=%{(total == 0 ? 100 : 100.0 * (tr + noNeed) / total):F1}");
            gT += total; gTr += tr; gSame += same; gNoNeed += noNeed; gUnsafe += unsafeN;
        }
        sb.AppendLine($"TOPLAM: {gT} satır, çevrilen={gTr}, ingilizce_kalan={gSame}, gereksiz={gNoNeed}, motor_guvensiz={gUnsafe}, oran=%{100.0 * (gTr + gNoNeed) / Math.Max(1, gT):F2}");
        foreach (var a in archives) a.Dispose();
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_coverage.txt"), sb.ToString());
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_untranslated.tsv"), untranslated.ToString());
    }

    [DiagnosticFact]
    public void CompareTagsAgainstReferencePatch()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var enc = new UTF8Encoding(false);
        var tag = new System.Text.RegularExpressions.Regex(@"<[^<>]*>|[<>]");
        string T(string s) => string.Join(" ", tag.Matches(s).Select(m => m.Value.ToLowerInvariant()).OrderBy(x => x, StringComparer.Ordinal));
        var sb = new StringBuilder();
        var archives = Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa").Select(SafeOpen).Where(a => a != null).Cast<IArchiveReader>().ToList();
        string refBsa = Directory.GetFiles(Path.Combine(Path.GetTempPath(), "aether_ref_yama"), "*.bsa", SearchOption.AllDirectories).First();
        using var rf = ArchiveFactory.Open(refBsa);
        foreach (string mine in Directory.GetFiles(Path.Combine(Game, "Data", "Strings")))
        {
            string name = Path.GetFileName(mine), v = "strings\\" + name.ToLowerInvariant();
            var kind = StringsFileCodec.DetectKind(name);
            byte[]? o = null; foreach (var a in archives) if (a.Contains(v)) o = a.ReadFile(v);
            if (o == null || !rf.Contains(v)) { sb.AppendLine($"== {name}: skip"); continue; }
            var orig = StringsFileCodec.Read(o, kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            var refd = StringsFileCodec.Read(rf.ReadFile(v), kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            var my = StringsFileCodec.Read(File.ReadAllBytes(mine), kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            int refBad = orig.Count(kv => refd.TryGetValue(kv.Key, out var r) && T(r) != T(kv.Value));
            int myBad = orig.Count(kv => my.TryGetValue(kv.Key, out var m) && T(m) != T(kv.Value));
            int refUntranslated = orig.Count(kv => refd.TryGetValue(kv.Key, out var r) && r == kv.Value && kv.Value.Any(char.IsLetter));
            int myUntranslated = orig.Count(kv => my.TryGetValue(kv.Key, out var m) && m == kv.Value && kv.Value.Any(char.IsLetter));
            sb.AppendLine($"== {name}: orig={orig.Count} ref={refd.Count} mine={my.Count} tagMismatch ref={refBad} mine={myBad} sameAsEnglish ref={refUntranslated} mine={myUntranslated}");
            foreach (var kv in orig.Where(kv => refd.TryGetValue(kv.Key, out var r) && T(r) != T(kv.Value)).Take(5))
                sb.AppendLine($"  REF id={kv.Key}\n    EN: {Trunc(kv.Value)}\n    RF: {Trunc(refd[kv.Key])}");
        }
        foreach (var a in archives) a.Dispose();
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_refcmp.txt"), sb.ToString());
    }

    [DiagnosticFact]
    public void WriteSanitizedBaseTables()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        var enc = new UTF8Encoding(false);
        var fmt = new System.Text.RegularExpressions.Regex(@"%");
        var tag = new System.Text.RegularExpressions.Regex(@"<[^<>]*>|[<>]");
        string T(string s) => string.Join(" ", tag.Matches(s).Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal));
        string src = Path.Combine(Game, "BethesdaTrTranslator_ElleKurulum_20261215_215245", "karantina", "Test_Bizim_Temel", "Strings");
        string dst = Path.Combine(Path.GetTempPath(), "aether_sanitized"); Directory.CreateDirectory(dst);
        var sb = new StringBuilder();
        var archives = Directory.GetFiles(Path.Combine(Game, "Data"), "*.bsa").Select(SafeOpen).Where(a => a != null).Cast<IArchiveReader>().ToList();
        foreach (string mine in Directory.GetFiles(src))
        {
            string name = Path.GetFileName(mine), v = "strings\\" + name.ToLowerInvariant();
            var kind = StringsFileCodec.DetectKind(name);
            byte[]? o = null; foreach (var a in archives) if (a.Contains(v)) o = a.ReadFile(v);
            if (o == null) continue;
            var orig = StringsFileCodec.Read(o, kind, enc).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Text);
            var my = StringsFileCodec.Read(File.ReadAllBytes(mine), kind, enc);
            int reverted = 0;
            foreach (var e in my)
            {
                if (!orig.TryGetValue(e.Id, out string? en)) continue;
                if (T(en) != T(e.Text) || fmt.Matches(en).Count != fmt.Matches(e.Text).Count) { e.Text = en; reverted++; }
            }
            File.WriteAllBytes(Path.Combine(dst, name), StringsFileCodec.Write(my, kind, enc));
            sb.AppendLine($"{name}: reverted={reverted}/{my.Count}");
        }
        foreach (var a in archives) a.Dispose();
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_sanitized.txt"), sb.ToString());
    }

    private static string Trunc(string s) { s = s.Replace("\r", " ").Replace("\n", " "); return s.Length > 220 ? s.Substring(0, 220) + "…" : s; }

    private static IArchiveReader? SafeOpen(string p) { try { return ArchiveFactory.Open(p); } catch { return null; } }
}





