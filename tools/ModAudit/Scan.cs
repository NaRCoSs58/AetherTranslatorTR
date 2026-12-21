using System.Text;
using BethesdaTrTranslator.Core.Formats;
public static class Scan
{
    // Klasördeki tüm .pex: harf içerip çevrilmeyen (veri değilse sorun) metinleri listeler.
    public static void Run(string dir)
    {
        int files = 0, tr = 0, tpl = 0; var left = new List<string>();
        PexFileCodec.PrepareCrossScriptWrappers(Directory.EnumerateFiles(dir, "*.pex", SearchOption.AllDirectories).Select(File.ReadAllBytes));
        foreach (var f in Directory.EnumerateFiles(dir, "*.pex", SearchOption.AllDirectories))
        {
            PexScript s; try { s = PexFileCodec.Read(File.ReadAllBytes(f)); } catch { continue; }
            var a = PexFileCodec.Analyze(s, Encoding.UTF8);
            if (a.Translatable.Count + a.Templates.Count == 0 && !s.IsMcmScript) continue;
            files++; tr += a.Translatable.Count; tpl += a.Templates.Count;
            foreach (var r in a.SkippedRisky)
                if (r.Text.Count(char.IsLetter) >= 3 && r.Text.Contains(' ') && !PexFileCodec.IsMarkup(r.Text) && !r.Text.Contains('/') && !r.Text.Contains('\\') && !(s.RiskReasons.TryGetValue(r.Index, out var rr) && System.Text.RegularExpressions.Regex.IsMatch(rr, "(?i)log|trace|print|debug|stat|json|storage|modevent")))
                    left.Add($"{Path.GetFileName(f)}: [{r.Text}] {(s.RiskReasons.TryGetValue(r.Index, out var why) ? why : "")}");
        }
        Console.WriteLine($"betik {files}, tekil metin {tr}, cümle {tpl}, İngilizce kalabilecek cümle benzeri {left.Count}");
        foreach (var l in left.Take(60)) Console.WriteLine("  " + l);
    }
}
