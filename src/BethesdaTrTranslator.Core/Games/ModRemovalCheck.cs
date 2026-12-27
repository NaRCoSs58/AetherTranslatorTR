using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>Bir mod kapatılmadan ya da kaldırılmadan önce: ona bağlı açık eklentiler ve onu kullanan son kayıt.</summary>
    public static class ModRemovalCheck
    {
        public static string? Warning(GameType game, string installPath, string modDirectory, string? documents = null)
        {
            try
            {
                string data = Path.Combine(installPath, "Data");
                if (!Directory.Exists(data)) return null;
                static bool IsPlugin(string f) => Path.GetExtension(f).ToLowerInvariant() is ".esp" or ".esm" or ".esl";
                var dirs = new[] { modDirectory, Path.Combine(modDirectory, "Data") }.Where(Directory.Exists);
                var own = dirs.SelectMany(Directory.EnumerateFiles).Where(IsPlugin).Select(f => Path.GetFileName(f)!).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (own.Count == 0) return null;
                int header = game is GameType.OblivionClassic ? 20 : 24;
                var needs = Directory.EnumerateFiles(data).Where(f => IsPlugin(f) && !own.Contains(Path.GetFileName(f)))
                    .Where(f => PluginAutoEnabler.Masters(f, header).Any(own.Contains)).Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
                var parts = new List<string>();
                if (needs.Count > 0) parts.Add($"Şu eklentiler bu mod olmadan çalışmaz, oyun açılışta kapanabilir: {string.Join(", ", needs.Take(5))}{(needs.Count > 5 ? $" ve {needs.Count - 5} eklenti daha" : "")}. Önce onları kapat.");
                string folder = game switch { GameType.SkyrimSE => "Skyrim Special Edition", GameType.Fallout4 => "Fallout4", _ => "" };
                if (folder.Length > 0 && SaveFacts.Latest(folder, documents) is { } save && save.Plugins.Any(own.Contains))
                    parts.Add($"Son kaydın ({save.Player}, seviye {save.Level}) bu modu kullanıyor. Mod gidince kayıt açılmayabilir; oynamaya bu modsuz başladığın bir kayıtla devam etmen daha güvenli.");
                return parts.Count > 0 ? string.Join("\n\n", parts) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
    }
}
