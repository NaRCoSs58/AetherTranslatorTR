using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>
    /// What we can learn about a mod from its own name, MO2 meta.ini (Nexus id, description, category, tags)
    /// and the Nexus download file name — without touching the network. Read-only.
    /// Used to decide whether a mod should be translated at all (e.g. it is already a translation/language patch).
    /// </summary>
    public sealed class ModMetadata
    {
        public string Name { get; init; } = string.Empty;
        public int NexusId { get; init; }
        public string Description { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public string NexusUrl => NexusId > 0 ? $"https://www.nexusmods.com/skyrimspecialedition/mods/{NexusId}" : string.Empty;

        /// <summary>The mod itself is a translation / language pack / localization patch (any language).</summary>
        public bool IsTranslationMod { get; init; }

        /// <summary>Why the mod was classified as a translation (for display).</summary>
        public string Reason { get; init; } = string.Empty;

        private static readonly Regex TranslationRx = new(
            @"\b(translation|translated|translations|localization|localisation|localized|language\s*pack|lang\s*pack|çeviri|türkçe|turkce|turkish)\b|\b(french|german|russian|spanish|polish|italian|chinese|japanese|korean|portuguese|czech|ukrainian)\s+(translation|version|patch|localization)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>The mod is a script extender / dependency framework (SKSE, F4SE, Address Library…): runs via scripts/DLLs, never translated.</summary>
        public bool IsFramework { get; init; }

        public string FrameworkReason { get; init; } = string.Empty;

        // Script extenders and pure dependency frameworks. Deliberately narrow: UI mods such as SkyUI stay translatable.
        private static readonly Regex FrameworkRx = new(
            @"\b(skse(64|vr)?|f4se(vr)?|nvse|xnvse|fose|obse|xobse|script\s*extender|address\s*library|versionlib|papyrus\s*util(ity)?|papyrusutil|engine\s*fixes|crash\s*logger|buffout|jip\s*ln|ui\s*organizer\s*plugin|powerofthree'?s?\s*papyrus\s*extender)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static bool LooksLikeFrameworkFiles(string modDirectory, out string why)
        {
            why = string.Empty;
            try
            {
                foreach (string f in Directory.EnumerateFiles(modDirectory, "*", SearchOption.TopDirectoryOnly))
                {
                    string n = Path.GetFileName(f);
                    if (Regex.IsMatch(n, @"^(skse|f4se|nvse|fose|obse)\w*_(loader|steam_loader)\.exe$", RegexOptions.IgnoreCase) ||
                        Regex.IsMatch(n, @"^(skse|f4se|nvse|fose|obse)\w*_\d.*\.dll$", RegexOptions.IgnoreCase) ||
                        Regex.IsMatch(n, @"^version(lib)?-[\d-]+\.bin$", RegexOptions.IgnoreCase))
                    {
                        why = $"dosya: {n}";
                        return true;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        /// <summary>Nexus category is known (text) and is one that carries no translatable text (ENB, ReShade, saves, skeletons, animations).</summary>
        public bool IsNonTextCategory { get; init; }

        private static readonly Regex NonTextCategoryRx = new(
            @"\b(enb|reshade|save\s*games?|skeletons?|animations?|shaders?|presets?\s*for\s*enb)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex NexusIdInFileRx = new(@"^(?<name>.+?)[\s_-]+(?<id>\d{2,7})[\s_-]+\d", RegexOptions.Compiled);

        /// <summary>A local preview/logo image shipped inside the mod folder (no network); empty if none.</summary>
        public string ImagePath { get; init; } = string.Empty;

        private static readonly Regex ImageNameRx = new(
            @"(preview|screenshot|logo|cover|banner|poster|thumb|icon|splash)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static string FindImage(string modDirectory)
        {
            try
            {
                var dirs = new List<string> { modDirectory };
                foreach (string sub in new[] { "images", "image", "screenshots", "screenshot", "docs", "preview", "readme" })
                {
                    string p = Path.Combine(modDirectory, sub);
                    if (Directory.Exists(p)) dirs.Add(p);
                }
                string? fallback = null;
                foreach (string d in dirs)
                    foreach (string f in Directory.EnumerateFiles(d, "*", SearchOption.TopDirectoryOnly))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp")) continue;
                        if (ImageNameRx.IsMatch(Path.GetFileNameWithoutExtension(f))) return f;
                        fallback ??= f;
                    }
                return fallback ?? string.Empty;
            }
            catch (IOException) { return string.Empty; }
            catch (UnauthorizedAccessException) { return string.Empty; }
        }

        public static ModMetadata Read(string modDirectory)
        {
            string folderName = Path.GetFileName(modDirectory.TrimEnd('\\', '/'));
            string name = folderName;
            int id = 0;
            string desc = string.Empty, cat = string.Empty, installFile = string.Empty;

            string ini = Path.Combine(modDirectory, "meta.ini");
            if (File.Exists(ini))
            {
                try
                {
                    var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string line in File.ReadLines(ini))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0 || line.TrimStart().StartsWith("[") || line.TrimStart().StartsWith(";")) continue;
                        kv[line[..eq].Trim()] = line[(eq + 1)..].Trim().Trim('"');
                    }
                    if (kv.TryGetValue("modid", out string? m) && int.TryParse(m, out int mi) && mi > 0) id = mi;
                    if (kv.TryGetValue("nexusDescription", out string? d) && !string.IsNullOrWhiteSpace(d)) desc = d;
                    else if (kv.TryGetValue("comments", out string? cm) && !string.IsNullOrWhiteSpace(cm)) desc = cm;
                    else if (kv.TryGetValue("notes", out string? nt)) desc = nt;
                    if (kv.TryGetValue("nexusCategory", out string? c) || kv.TryGetValue("category", out c)) cat = c ?? string.Empty;
                    if (kv.TryGetValue("installationFile", out string? f)) installFile = f;
                    if (kv.TryGetValue("name", out string? n) && !string.IsNullOrWhiteSpace(n)) name = n;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            if (id == 0 && !string.IsNullOrEmpty(installFile))
            {
                var m = NexusIdInFileRx.Match(Path.GetFileNameWithoutExtension(installFile));
                if (m.Success && int.TryParse(m.Groups["id"].Value, out int fi)) id = fi;
            }

            // Name/category only: descriptions often merely mention "translations available" for normal mods.
            string haystack = $"{name} {folderName} {cat}";
            var hit = TranslationRx.Match(haystack);
            bool fw = false; string fwWhy = string.Empty;
            var fwHit = FrameworkRx.Match($"{name} {folderName}");
            if (fwHit.Success) { fw = true; fwWhy = $"ad: \"{fwHit.Value}\""; }
            else if (LooksLikeFrameworkFiles(modDirectory, out string fileWhy)) { fw = true; fwWhy = fileWhy; }

            return new ModMetadata
            {
                IsFramework = fw,
                IsNonTextCategory = !fw && !string.IsNullOrEmpty(cat) && NonTextCategoryRx.IsMatch(cat),
                FrameworkReason = fwWhy,
                Name = name,
                NexusId = id,
                Description = desc,
                ImagePath = FindImage(modDirectory),
                Category = cat,
                IsTranslationMod = hit.Success,
                Reason = hit.Success ? $"ad/kategori: \"{hit.Value}\"" : string.Empty
            };
        }
    }
}
