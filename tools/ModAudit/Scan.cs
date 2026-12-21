using System.Text;
using BethesdaTrTranslator.Core.Formats;
public static class Scan
{
    // Data klasörü: gevşek Scripts + tüm BSA/BA2 arşivlerindeki betikler. Harf içerip çevrilmeyecek (veri olmayan) metinleri listeler.
    public static void Run(string data)
    {
        var scripts = new Dictionary<string, (string Source, byte[] Bytes)>(StringComparer.OrdinalIgnoreCase);
        foreach (var arc in Directory.EnumerateFiles(data).Where(f => f.EndsWith(".bsa", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".ba2", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var r = ArchiveFactory.Open(arc);
                foreach (var e in r.Files.Where(e => e.VirtualPath.EndsWith(".pex", StringComparison.OrdinalIgnoreCase)))
                    scripts[Path.GetFileName(e.VirtualPath)] = (Path.GetFileName(arc), r.ReadFile(e.VirtualPath));
            }
            catch (Exception ex) { Console.WriteLine($"arşiv okunamadı {Path.GetFileName(arc)}: {ex.Message}"); }
        }
        string loose = Path.Combine(data, "Scripts");
        if (Directory.Exists(loose))
            foreach (var f in Directory.EnumerateFiles(loose, "*.pex", SearchOption.AllDirectories)) scripts[Path.GetFileName(f)] = ("gevşek", File.ReadAllBytes(f));
        PexFileCodec.PrepareCrossScriptWrappers(scripts.Values.Select(v => v.Bytes));
        int files = 0, tr = 0, tpl = 0; var left = new List<string>();
        foreach (var (name, (src, bytes)) in scripts)
        {
            PexScript s; try { s = PexFileCodec.Read(bytes); } catch { continue; }
            var a = PexFileCodec.Analyze(s, Encoding.UTF8);
            if (a.Translatable.Count + a.Templates.Count == 0 && !s.IsMcmScript) continue;
            files++; tr += a.Translatable.Count; tpl += a.Templates.Count;
            foreach (var r in a.SkippedRisky)
                if (r.Text.Count(char.IsLetter) >= 3 && r.Text.Contains(' ') && !PexFileCodec.IsMarkup(r.Text) && !r.Text.StartsWith('$') && !System.Text.RegularExpressions.Regex.IsMatch(r.Text, @"(?i)debug|error|warning|\b[A-Z]{3,}\s*-\s") && !r.Text.Contains('/') && !r.Text.Contains('\\')
                    && !(s.RiskReasons.TryGetValue(r.Index, out var rr) && System.Text.RegularExpressions.Regex.IsMatch(rr, "(?i)log|trace|print|debug|stat|json|storage|modevent")))
                    left.Add($"{name} ({src}): [{r.Text}] {(s.RiskReasons.TryGetValue(r.Index, out var why) ? why : "")}");
        }
        Console.WriteLine($"betik {scripts.Count} (metinli {files}), tekil metin {tr}, cümle {tpl}, İngilizce kalabilecek {left.Count}");
        foreach (var l in left.Take(80)) Console.WriteLine("  " + l);
    }
}
