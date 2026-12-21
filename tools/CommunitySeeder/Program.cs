// Topluluk Türkçe yamasından yerel çeviri hafızası üretir (önbelleğe yazar).
// Kullanım: CommunitySeeder <oyun Data klasörü> <önbellek.db> <TR kaynağı: .zip | klasör | .bsa/.ba2> [--dry]
// İngilizce kaynak yalnızca oyunun ORİJİNAL arşivlerinden okunur (gevşek Strings klasörü kurulmuş yama olabilir).
using System.IO.Compression;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Translation;

if (args.Length < 3) { Console.WriteLine("CommunitySeeder <Data> <cache.db> <tr kaynağı> [--dry]"); return 1; }
string data = args[0], db = args[1], src = args[2];
bool dry = args.Contains("--dry");

static string Key(string path) => Path.GetFileName(path).ToLowerInvariant();

// 1) İngilizce tablolar: Data içindeki tüm arşivlerde strings/*.
var english = new Dictionary<string, Func<byte[]>>();
foreach (var arc in Directory.EnumerateFiles(data).Where(f => f.EndsWith(".ba2", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bsa", StringComparison.OrdinalIgnoreCase)))
{
    IArchiveReader r;
    try { r = ArchiveFactory.Open(arc); } catch (Exception ex) { Console.WriteLine($"atlandı {Path.GetFileName(arc)}: {ex.Message}"); continue; }
    foreach (var f in r.Files.Where(f => f.VirtualPath.Replace('\\', '/').StartsWith("strings/", StringComparison.OrdinalIgnoreCase)))
    {
        string vp = f.VirtualPath; var rr = r;
        english.TryAdd(Key(vp), () => rr.ReadFile(vp));
    }
}
Console.WriteLine($"İngilizce tablo: {english.Count}");

// 2) Türkçe tablolar.
var turkish = new Dictionary<string, byte[]>();
if (src.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
{
    using var z = ZipFile.OpenRead(src);
    foreach (var e in z.Entries.Where(e => e.Length > 0 && e.FullName.Contains("strings", StringComparison.OrdinalIgnoreCase) && StringsLike(e.Name)))
    { using var s = e.Open(); using var m = new MemoryStream(); s.CopyTo(m); turkish[Key(e.Name)] = m.ToArray(); }
}
else if (Directory.Exists(src))
{
    foreach (var f in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).Where(StringsLike))
        turkish[Key(f).Replace("strings__", "")] = File.ReadAllBytes(f);
}
else
{
    var r = ArchiveFactory.Open(src);
    foreach (var f in r.Files.Where(f => StringsLike(f.VirtualPath))) turkish[Key(f.VirtualPath)] = r.ReadFile(f.VirtualPath);
}
Console.WriteLine($"Türkçe tablo: {turkish.Count}");

static bool StringsLike(string p) => p.EndsWith(".strings", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".dlstrings", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".ilstrings", StringComparison.OrdinalIgnoreCase);

// 3) Hizala.
var total = new CommunityAlignReport();
var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
var conflicts = new HashSet<string>(StringComparer.Ordinal);
int missing = 0;
foreach (var (name, trRaw) in turkish)
{
    if (!english.TryGetValue(name, out var enGet)) { missing++; continue; }
    var rep = new CommunityAlignReport();
    foreach (var (s, t) in CommunityPatchMemory.Align(enGet(), trRaw, StringsFileCodec.DetectKind(name), rep))
    {
        if (conflicts.Contains(s)) continue;
        if (pairs.TryGetValue(s, out var prev) && prev != t) { pairs.Remove(s); conflicts.Add(s); continue; }
        pairs[s] = t;
    }
    if (rep.EnglishLines > 200) Console.WriteLine($"{name}: {rep}");
    total.EnglishLines += rep.EnglishLines; total.Matched += rep.Matched; total.Accepted += rep.Accepted;
    total.SkippedTagMismatch += rep.SkippedTagMismatch; total.SkippedUnchanged += rep.SkippedUnchanged; total.SkippedConflict += rep.SkippedConflict;
}
Console.WriteLine($"TOPLAM: {total}; İngilizcesi bulunamayan tablo {missing}; dosyalar arası çelişki {conflicts.Count}; benzersiz çift {pairs.Count}");

foreach (var probe in new[] { "rocket", "Rocket", "Nuka-Cola", "Stimpak" })
    foreach (var kv in pairs.Where(p => p.Key.Contains(probe) && p.Key.Length < 40).Take(3)) Console.WriteLine($"  örnek: {kv.Key} => {kv.Value}");

if (dry) return 0;
using var cache = new TranslationCacheDb(db);
int n = CommunityPatchMemory.Seed(cache, pairs.Select(p => (p.Key, p.Value)));
Console.WriteLine($"Önbelleğe yazılan: {n}");
return 0;
