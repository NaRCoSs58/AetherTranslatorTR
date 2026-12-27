using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Aynı dosyayı getiren modlar: hangi mod hangisinin dosyasını eziyor, kaç dosya ve ne tür. Yalnız okur.
    /// Vortex'te geçerli olan kendi dağıtım kaydından, Mod Organizer 2'de modlist.txt sırasından (üstteki kazanır) bulunur.
    /// </summary>
    public static class FileConflicts
    {
        public sealed record Overlap(string Winner, string Loser, IReadOnlyDictionary<string, int> Kinds, IReadOnlyList<string> Files);

        private static readonly Dictionary<string, string> KindOf = new(StringComparer.OrdinalIgnoreCase)
        {
            [".pex"] = "betik", [".dll"] = "ek kod", [".hkx"] = "animasyon", [".swf"] = "arayüz", [".gfx"] = "arayüz", [".nif"] = "model", [".tri"] = "model", [".bgsm"] = "malzeme", [".bgem"] = "malzeme",
            [".dds"] = "kaplama", [".fuz"] = "ses", [".xwm"] = "ses", [".wav"] = "ses", [".lip"] = "ses", [".esp"] = "eklenti", [".esm"] = "eklenti", [".esl"] = "eklenti",
            [".bsa"] = "arşiv", [".ba2"] = "arşiv", [".ini"] = "ayar", [".json"] = "ayar", [".toml"] = "ayar",
        };

        // Bozulduğunda oyunu kapatabilen ya da hareketleri bozan türler.
        private static readonly string[] Risky = { "betik", "ek kod", "animasyon", "eklenti" };

        public static List<ModProblem> Scan(GameProfile profile, string installPath, IEnumerable<string>? extraFolders = null, CancellationToken ct = default)
            => Describe(Find(ModManagerLocator.Discover(profile, installPath, extraFolders), ModManagerLocator.ReadVortexDeployment(installPath), ct));

        internal static List<Overlap> Find(IEnumerable<ManagedMod> mods, ModManagerLocator.VortexDeployment deployment, CancellationToken ct = default)
        {
            var found = new Dictionary<(string Winner, string Loser), List<string>>();
            foreach (var group in mods.Where(m => m.Enabled && m.PluginPath.Length == 0 && Directory.Exists(m.Directory)).GroupBy(m => m.Manager + "|" + m.ModListPath))
            {
                var order = group.First().ModListPath is { Length: > 0 } list && File.Exists(list)
                    ? File.ReadAllLines(list).Where(l => l.Length > 1).Select((l, i) => (Name: l[1..].Trim(), i)).GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, int>();
                var owners = new Dictionary<string, List<ManagedMod>>(StringComparer.OrdinalIgnoreCase);
                foreach (var mod in group)
                {
                    ct.ThrowIfCancellationRequested();
                    string root = Directory.Exists(Path.Combine(mod.Directory, "Data")) ? Path.Combine(mod.Directory, "Data") : mod.Directory;
                    foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    {
                        string rel = Path.GetRelativePath(root, file);
                        if (!KindOf.ContainsKey(Path.GetExtension(rel))) continue;
                        if (!owners.TryGetValue(rel, out var who)) owners[rel] = who = new();
                        who.Add(mod);
                    }
                }
                foreach (var (rel, who) in owners.Where(o => o.Value.Count > 1))
                {
                    ct.ThrowIfCancellationRequested();
                    var winner = deployment.FileSources.TryGetValue(rel, out string? source) ? who.FirstOrDefault(m => Path.GetFileName(m.Directory).Equals(source, StringComparison.OrdinalIgnoreCase)) : null;
                    if (winner == null && order.Count > 0) winner = who.OrderBy(m => order.GetValueOrDefault(Path.GetFileName(m.Directory), int.MaxValue)).First();
                    if (winner == null) continue;
                    foreach (var loser in who.Where(m => m != winner && !Same(PathOf(m, rel), PathOf(winner, rel))))
                    {
                        if (IsTranslationOf(winner.Name, loser.Name)) continue;
                        if (!found.TryGetValue((winner.Name, loser.Name), out var files)) found[(winner.Name, loser.Name)] = files = new();
                        files.Add(rel);
                    }
                }
            }
            return found.Select(f => new Overlap(f.Key.Winner, f.Key.Loser,
                    f.Value.GroupBy(r => KindOf[Path.GetExtension(r)]).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
                    f.Value.OrderBy(r => Array.IndexOf(Risky, KindOf[Path.GetExtension(r)]) is var i && i < 0 ? 99 : i).ThenBy(r => r, StringComparer.OrdinalIgnoreCase).ToList()))
                .OrderByDescending(o => o.Kinds.Keys.Any(Risky.Contains)).ThenByDescending(o => o.Files.Count).ToList();
        }

        internal static List<ModProblem> Describe(IEnumerable<Overlap> overlaps) => overlaps.Take(60).Select(o =>
        {
            bool addon = NexusId(o.Winner) is { Length: > 0 } id && id == NexusId(o.Loser); // aynı mod sayfasının ek dosyası
            bool risky = !addon && o.Kinds.Keys.Any(Risky.Contains);
            string winner = Clean(o.Winner), loser = Clean(o.Loser);
            string examples = string.Join(", ", o.Files.Take(3).Select(Path.GetFileName));
            return new ModProblem(risky ? ProblemLevel.Warning : ProblemLevel.Information, $"{winner}  →  {loser}",
                $"{o.Files.Count} aynı dosya ({string.Join(", ", o.Kinds.Select(k => $"{k.Value} {k.Key}"))}): {examples}{(o.Files.Count > 3 ? "…" : "")}. Oyunda geçerli olan: {winner}."
                + (risky ? $" {loser} eksik ya da hatalı çalışabilir; biri diğerinin yaması değilse yalnız birini açık bırak." : addon ? " Aynı modun ek dosyası, sorun değil." : " Yalnız görünüm ya da ses değişir, oyunu kapatmaz."));
        }).ToList();

        // Vortex klasör adı: "Ad-<Nexus no>-<sürüm>-<tarih>" ya da "Ad <Nexus no> <sürüm> <tarih>T<saat>Z <kimlik>".
        private static readonly System.Text.RegularExpressions.Regex Tail = new(@"(-(?<id>\d{2,7})-[\w.\-]*$)|(\s(?<id>\d{2,7})\s\S+\s\d{4}-\d\d-\d\dT\S+.*$)");
        private static string NexusId(string name) => Tail.Match(name).Groups["id"].Value;
        private static string Clean(string name) => Tail.Replace(name, string.Empty).Trim() is { Length: > 0 } s ? s : name;

        // Çeviri kopyası, asıl modun dosyasını bilerek ezer.
        private static bool IsTranslationOf(string winner, string loser)
            => winner.StartsWith(loser, StringComparison.OrdinalIgnoreCase) && winner[loser.Length..].Contains("Türkçe", StringComparison.OrdinalIgnoreCase);

        private static string PathOf(ManagedMod mod, string rel)
        {
            string data = Path.Combine(mod.Directory, "Data", rel);
            return File.Exists(data) ? data : Path.Combine(mod.Directory, rel);
        }

        private static bool Same(string a, string b)
        {
            try
            {
                using var x = File.OpenRead(a);
                using var y = File.OpenRead(b);
                if (x.Length != y.Length) return false;
                byte[] p = new byte[1 << 16], q = new byte[1 << 16];
                for (int n; (n = x.Read(p, 0, p.Length)) > 0;)
                {
                    int m = 0;
                    for (int k; m < n && (k = y.Read(q, m, n - m)) > 0;) m += k;
                    if (m != n || !p.AsSpan(0, n).SequenceEqual(q.AsSpan(0, n))) return false;
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        }
    }
}
