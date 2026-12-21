using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Translation;
public static class E2E
{
    // Şablonları gerçek motorla çevirir, böler, betiğe yazar ve sonucu geri okur.
    public static async Task Run(string pex)
    {
        var s = PexFileCodec.Read(File.ReadAllBytes(pex)); var a = PexFileCodec.Analyze(s, Encoding.UTF8);
        using var tr = new KeylessOnlineTranslator();
        var map = new Dictionary<int, string>();
        foreach (var f in a.TemplateFragments.Concat(a.Translatable))
        {
            var m = TagProtector.Mask(f.Text.Trim()); var o = TagProtector.Restore(await tr.TranslateAsync(m.MaskedText), m.Tokens);
            map[f.Index] = f.Text.StartsWith(' ') ? " " + o : o; if (f.Text.EndsWith(' ')) map[f.Index] += " ";
        }
        int ok = 0, fail = 0;
        foreach (var t in a.Templates)
        {
            var m = TagProtector.Mask(t.Text); string o = TagProtector.Restore(await tr.TranslateAsync(m.MaskedText), m.Tokens);
            var texts = t.Parts.Select(p => p < 0 ? null : s.GetString(p, Encoding.UTF8)).ToList();
            if (PexFileCodec.TrySplitTemplate(t.Parts, texts, o, out var fr)) { ok++; foreach (var kv in fr) map[kv.Key] = kv.Value; Console.WriteLine($"  ŞABLON ✓ {t.Text}  =>  {o}"); }
            else { fail++; Console.WriteLine($"  ŞABLON ✗ {t.Text}  =>  {o}  (parça çevirisi kullanılır)"); }
        }
        var again = PexFileCodec.Read(PexFileCodec.ApplyTranslations(s, map, Encoding.UTF8));
        Console.WriteLine($"şablon bölündü {ok}, yedeğe düştü {fail}; yazılan {map.Count}");
        foreach (var t in a.Templates) { int v = 0; Console.WriteLine("  OYUNDA: " + string.Concat(t.Parts.Select(p => p < 0 ? "«X" + v++ + "»" : again.GetString(p, Encoding.UTF8)))); }
        foreach (var f in a.Translatable.Take(25)) Console.WriteLine($"  {f.Text} => {again.GetString(f.Index, Encoding.UTF8)}");
    }
}
