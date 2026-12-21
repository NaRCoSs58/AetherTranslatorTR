using System.Text;
using BethesdaTrTranslator.Core.Formats;
if (args[0] == "--scan") { Scan.Run(args[1]); return; }
if (args[0] == "--e2e") { await E2E.Run(args[1]); return; }
if (args[0].EndsWith(".esp", StringComparison.OrdinalIgnoreCase)) { LangProbe.Run(args[0]); return; }
foreach (var f in args)
{
    var s = PexFileCodec.Read(File.ReadAllBytes(f));
    var a = PexFileCodec.Analyze(s, Encoding.UTF8);
    Console.WriteLine($"{Path.GetFileName(f)}: çevrilebilir {a.Translatable.Count}, riskli-atlanan {a.SkippedRisky.Count}, mcm={s.IsMcmScript}");
    foreach (var rt in s.RawTemplates) Console.WriteLine("  R " + string.Join(" | ", rt.Select(x => x < 0 ? "<VAR>" : "[" + s.GetString(x, Encoding.UTF8) + "]")));
    foreach (var tp in a.Templates) Console.WriteLine("  T " + tp.Text);
    foreach (var t in a.Translatable.Take(0)) Console.WriteLine("  +" + s.GetString(t.Index, Encoding.UTF8));
    foreach (var t in a.SkippedRisky.Take(40)) Console.WriteLine($"  -[{s.GetString(t.Index, Encoding.UTF8)}] {(s.RiskReasons.TryGetValue(t.Index, out var r) ? r : "ui-değil")}");
}
