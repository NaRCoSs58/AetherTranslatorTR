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
        public string InstallFile { get; init; } = string.Empty;
        /// <summary>Vortex/Nexus game domain this mod belongs to ("skyrimse", "fallout4", ...), inferred from its path.</summary>
        public string GameDomain { get; init; } = "skyrimse";
        public string NexusUrl => NexusId > 0 ? NexusModUrl(GameDomain, NexusId) : string.Empty;

        /// <summary>Nexus site name for a Vortex game domain (Skyrim SE is "skyrimspecialedition"; Fallout 4 VR uses the Fallout 4 site).</summary>
        public static string NexusSiteName(string? gameDomain) => (gameDomain ?? string.Empty).ToLowerInvariant() switch
        {
            "fallout4" or "fallout4vr" => "fallout4",
            "skyrim" => "skyrim",
            "skyrimvr" or "skyrimse" or "" => "skyrimspecialedition",
            var d => d
        };

        public static string NexusModUrl(string? gameDomain, int id) => $"https://www.nexusmods.com/{NexusSiteName(gameDomain)}/mods/{id}";

        /// <summary>
        /// Game domain from a mod/plugin path: a Vortex staging path (…\fallout4\mods\…), a game folder ("Fallout 4",
        /// "Fallout4"), or the gameName in a ModOrganizer.ini up to four levels above. Defaults to "skyrimse".
        /// </summary>
        public static string InferGameDomain(string path)
        {
            try
            {
                var parts = (path ?? string.Empty).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string raw in parts)
                {
                    string c = raw.Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty).ToLowerInvariant();
                    if (c is "fallout4vr") return "fallout4vr";
                    if (c is "fallout4") return "fallout4";
                    if (c is "fallout76") return "fallout76";
                    if (c is "skyrimse" or "skyrimspecialedition") return "skyrimse";
                }
                string? dir = path;
                for (int i = 0; i < 5 && !string.IsNullOrEmpty(dir); i++)
                {
                    dir = Path.GetDirectoryName(dir.TrimEnd('\\', '/'));
                    if (string.IsNullOrEmpty(dir)) break;
                    string ini = Path.Combine(dir, "ModOrganizer.ini");
                    if (!File.Exists(ini)) continue;
                    foreach (string line in File.ReadLines(ini))
                        if (line.StartsWith("gameName", StringComparison.OrdinalIgnoreCase) && line.IndexOf('=') > 0)
                        {
                            string g = line[(line.IndexOf('=') + 1)..].Replace(" ", string.Empty).Trim('"').ToLowerInvariant();
                            if (g.Contains("fallout4vr")) return "fallout4vr";
                            if (g.Contains("fallout4")) return "fallout4";
                            return "skyrimse";
                        }
                    break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
            return "skyrimse";
        }

        /// <summary>Where the mod came from: "Nexus Mods", "Başka site", "Yerel / bilinmiyor".</summary>
        public string SourceLabel { get; init; } = "Yerel / bilinmiyor";
        /// <summary>Page of the mod (Nexus page or the other site's homepage); empty if unknown.</summary>
        public string SourceUrl { get; init; } = string.Empty;
        /// <summary>How the information was obtained (Vortex kaydı, MO2 meta.ini, klasör adı, eklenti başlığı).</summary>
        public string InfoOrigin { get; init; } = string.Empty;
        public string Author { get; init; } = string.Empty;
        public string Version { get; init; } = string.Empty;
        public string ShortDescription { get; init; } = string.Empty;
        /// <summary>Remote preview picture (Nexus CDN) recorded by Vortex; shown only if the UI decides to load it.</summary>
        public string PictureUrl { get; init; } = string.Empty;
        /// <summary>Nexus adult mark; null = unknown.</summary>
        public bool? Adult { get; init; }
        public int CategoryId { get; init; }
        /// <summary>Turkish category label for display (e.g. "Büyü - Büyüler ve Efsunlar").</summary>
        public string CategoryLabel { get; init; } = string.Empty;
        /// <summary>True when the category was guessed from name/description keywords (no stored category).</summary>
        public bool CategoryIsGuess { get; init; }
        /// <summary>Plugin files (.esp/.esm/.esl) shipped by the mod (root and Data subfolder).</summary>
        public IReadOnlyList<string> PluginFiles { get; init; } = Array.Empty<string>();

        /// <summary>The mod itself is a translation / language pack / localization patch (any language).</summary>
        public bool IsTranslationMod { get; init; }

        /// <summary>Why the mod was classified as a translation (for display).</summary>
        public string Reason { get; init; } = string.Empty;

        private static readonly Regex TranslationRx = new(
            @"\b(translation|translated|translations|localization|localisation|localized|language\s*pack|lang\s*pack|çeviri|türkçe|turkce|turkish)\b|\b(french|german|russian|spanish|polish|italian|chinese|japanese|korean|portuguese|czech|ukrainian)\s+(translation|version|patch|localization)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>The mod is a script extender / dependency framework (SKSE, F4SE, Address Library…): runs via scripts/DLLs, never translated.</summary>
        public bool IsFramework { get; init; }

        public string FrameworkReason { get; init; } = string.Empty;

        // Script extenders and pure dependency frameworks. Deliberately narrow: UI mods such as SkyUI stay translatable.
        private static readonly Regex FrameworkRx = new(
            @"\b(skse(64|vr)?|f4se(vr)?|nvse|xnvse|fose|obse|xobse|script\s*extender|address\s*library|versionlib|papyrus\s*util(ity)?|papyrusutil|engine\s*fixes|crash\s*logger|buffout(\s*4)?|jip\s*ln|ui\s*organizer\s*plugin|powerofthree'?s?\s*papyrus\s*extender|x-?cell|high\s*fps\s*physics\s*fix|baka\s*scrapheap|achievements?\s*mod\s*enabler|plugin\s*preloader|f4ee|f4se\s*plugin|loose\s*file\s*loader|archive\s*invalidation)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static bool LooksLikeFrameworkFiles(string modDirectory, out string why)
        {
            why = string.Empty;
            try
            {
                foreach (string f in Directory.EnumerateFiles(modDirectory, "*", SearchOption.TopDirectoryOnly))
                {
                    string n = Path.GetFileName(f);
                    if (Regex.IsMatch(n, @"^(skse|f4se|nvse|fose|obse)\w*_(loader|steam_loader)\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                        Regex.IsMatch(n, @"^(skse|f4se|nvse|fose|obse)\w*_\d.*\.dll$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                        Regex.IsMatch(n, @"^version(lib)?-[\d-]+\.bin$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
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
        /// <summary>Modun klasörü (elle Data'ya atılmış eklentide boş).</summary>
        public string ModDirectory { get; init; } = string.Empty;

        private static readonly Regex NonTextCategoryRx = new(
            @"\b(enb|reshade|save\s*games?|skeletons?|animations?|shaders?|presets?\s*for\s*enb)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex NexusIdInFileRx = new(@"^(?<name>.+?)[\s_-]+(?<id>\d{2,7})[\s_-]+\d", RegexOptions.Compiled);

        /// <summary>A local preview/logo image shipped inside the mod folder (no network); empty if none.</summary>
        public string ImagePath { get; init; } = string.Empty;

        private static readonly Regex ImageNameRx = new(
            @"(preview|screenshot|logo|cover|banner|poster|thumb|icon|splash)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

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
                // Oyunun kendi Data klasörü bir "mod klasörü" değildir: oradaki resim her moda aynı resmi verirdi.
                if (string.Equals(Path.GetFileName(modDirectory.TrimEnd('\\', '/')), "Data", StringComparison.OrdinalIgnoreCase))
                    return string.Empty;
                string? fallback = null;
                foreach (string d in dirs)
                    foreach (string f in Directory.EnumerateFiles(d, "*", SearchOption.TopDirectoryOnly))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp")) continue;
                        // Küçük simgeler (fomod/araç ikonları) kapak resmi değildir.
                        try { if (new FileInfo(f).Length < 8 * 1024) continue; } catch (IOException) { continue; }
                        if (ImageNameRx.IsMatch(Path.GetFileNameWithoutExtension(f))) return f;
                        fallback ??= f;
                    }
                return fallback ?? string.Empty;
            }
            catch (IOException) { return string.Empty; }
            catch (UnauthorizedAccessException) { return string.Empty; }
        }

        private static readonly Regex NexusIdTrailingRx = new(@"^(?<name>.+?)[\s_-]+(?<id>\d{2,7})[\s_-]*$", RegexOptions.Compiled);

        /// <summary>Nexus mod id embedded in a Vortex/Nexus folder or archive name ("Name 191059 1 2026-..." / "Name-130354-1-0-3-..."), 0 if none.</summary>
        public static int NexusIdFromName(string folderOrFileName)
        {
            if (string.IsNullOrWhiteSpace(folderOrFileName)) return 0;
            var m = NexusIdInFileRx.Match(folderOrFileName);
            if (!m.Success) m = NexusIdTrailingRx.Match(folderOrFileName);
            return m.Success && int.TryParse(m.Groups["id"].Value, out int id) ? id : 0;
        }

        private static List<string> FindPlugins(string modDirectory)
        {
            var list = new List<string>();
            foreach (string root in new[] { modDirectory, Path.Combine(modDirectory, "Data") })
            {
                try
                {
                    if (!Directory.Exists(root)) continue;
                    list.AddRange(Directory.EnumerateFiles(root, "*.*", SearchOption.TopDirectoryOnly)
                        .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".esp" or ".esm" or ".esl"));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return list;
        }

        /// <summary>Author (CNAM) and description (SNAM) from a plugin's TES4 header; empty strings if absent/unreadable.</summary>
        public static (string Author, string Description) ReadPluginHeaderText(string pluginPath)
        {
            try
            {
                using var fs = new FileStream(pluginPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var head = new byte[24];
                if (fs.Read(head, 0, 24) < 24 || head[0] != 'T' || head[1] != 'E' || head[2] != 'S' || head[3] != '4') return ("", "");
                int len = (int)Math.Min(BitConverter.ToUInt32(head, 4), 64 * 1024);
                var data = new byte[len];
                int got = fs.Read(data, 0, len);
                string author = "", descr = "";
                int p = 0;
                while (p + 6 <= got)
                {
                    string type = System.Text.Encoding.ASCII.GetString(data, p, 4);
                    int sl = BitConverter.ToUInt16(data, p + 4);
                    p += 6;
                    if (p + sl > got) break;
                    if (type is "CNAM" or "SNAM")
                    {
                        string s = DecodeHeaderText(data.AsSpan(p, sl).ToArray());
                        if (type == "CNAM") author = s; else descr = s;
                    }
                    p += sl;
                }
                return (author, descr);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return ("", ""); }
        }

        private static string DecodeHeaderText(byte[] bytes)
        {
            int n = Array.IndexOf(bytes, (byte)0);
            if (n >= 0) bytes = bytes[..n];
            try { return new System.Text.UTF8Encoding(false, true).GetString(bytes).Trim(); }
            catch (System.Text.DecoderFallbackException) { return System.Text.Encoding.Latin1.GetString(bytes).Trim(); }
        }

        /// <summary>Vortex record for a staging folder (…\Vortex\&lt;game&gt;\mods\&lt;folder&gt;), or null.</summary>
        private static VortexModInfo? LookupVortex(string modDirectory)
        {
            try
            {
                string? parent = Path.GetDirectoryName(modDirectory.TrimEnd('\\', '/'));
                if (parent == null || !string.Equals(Path.GetFileName(parent), "mods", StringComparison.OrdinalIgnoreCase)) return null;
                string? domainDir = Path.GetDirectoryName(parent);
                string domain = domainDir == null ? string.Empty : Path.GetFileName(domainDir).ToLowerInvariant();
                if (domain.Length == 0 || !Regex.IsMatch(domain, "^[a-z0-9]+$")) return null;
                var mods = VortexStateReader.ReadMods(domain);
                return mods.TryGetValue(Path.GetFileName(modDirectory.TrimEnd('\\', '/')), out var info) ? info : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        public static ModMetadata Read(string modDirectory) => Read(modDirectory, LookupVortex(modDirectory));

        /// <summary>Metadata for a plugin copied straight into Data (no manager): header text, name keywords, same-named image.</summary>
        public static ModMetadata ReadLoosePlugin(string pluginPath, string? gameDomain = null)
        {
            gameDomain ??= InferGameDomain(pluginPath);
            string baseName = Path.GetFileNameWithoutExtension(pluginPath);
            string dir = Path.GetDirectoryName(pluginPath) ?? string.Empty;
            var (author, descr) = ReadPluginHeaderText(pluginPath);
            int id = NexusIdFromName(baseName);
            int catId = NexusCategoryTable.Guess($"{baseName} {descr}", gameDomain);
            string image = string.Empty;
            foreach (string ext in new[] { ".png", ".jpg", ".jpeg", ".bmp" })
                if (File.Exists(Path.Combine(dir, baseName + ext))) { image = Path.Combine(dir, baseName + ext); break; }
            var hit = TranslationRx.Match(baseName);
            var fwHit = FrameworkRx.Match(baseName);
            return new ModMetadata
            {
                Name = baseName,
                NexusId = id,
                Author = author,
                ShortDescription = descr,
                CategoryId = catId,
                GameDomain = gameDomain,
                CategoryLabel = catId > 0 ? NexusCategoryTable.TurkishName(catId, string.Empty, gameDomain) : string.Empty,
                CategoryIsGuess = catId > 0,
                SourceLabel = id > 0 ? "Nexus Mods (tahmin: dosya adı)" : "Elle Data klasörüne kopyalanmış (kaynak bilinmiyor)",
                SourceUrl = id > 0 ? NexusModUrl(gameDomain, id) : string.Empty,
                InfoOrigin = "eklenti başlığı, dosya adı",
                ImagePath = image,
                PluginFiles = new[] { pluginPath },
                IsTranslationMod = hit.Success,
                Reason = hit.Success ? $"ad: \"{hit.Value}\"" : string.Empty,
                IsFramework = fwHit.Success,
                FrameworkReason = fwHit.Success ? $"ad: \"{fwHit.Value}\"" : string.Empty
            };
        }

        public static ModMetadata Read(string modDirectory, VortexModInfo? vortex) =>
            Read(modDirectory, vortex, InferGameDomain(modDirectory));

        public static ModMetadata Read(string modDirectory, VortexModInfo? vortex, string gameDomain)
        {
            string folderName = Path.GetFileName(modDirectory.TrimEnd('\\', '/'));
            string name = folderName;
            int id = 0;
            string desc = string.Empty, cat = string.Empty, installFile = string.Empty;
            string author = string.Empty, version = string.Empty, shortDesc = string.Empty, picture = string.Empty;
            string homepage = string.Empty, source = string.Empty;
            int catId = 0;
            var origin = new List<string>();
            if (vortex != null)
            {
                origin.Add("Vortex kaydı");
                if (vortex.Name.Length > 0) name = vortex.Name;
                id = vortex.NexusModId;
                author = vortex.Author; version = vortex.Version;
                shortDesc = vortex.ShortDescription; desc = vortex.Description;
                picture = vortex.PictureUrl; homepage = vortex.HomepageUrl; source = vortex.Source;
                installFile = vortex.InstallFile;
                catId = vortex.CategoryId;
                cat = vortex.CategoryName.Length > 0 ? vortex.CategoryName : NexusCategoryTable.EnglishName(catId, gameDomain);
            }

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
                    origin.Add("MO2 meta.ini");
                    if (id == 0 && kv.TryGetValue("modid", out string? m) && int.TryParse(m, out int mi) && mi > 0) id = mi;
                    if (desc.Length == 0)
                    {
                        if (kv.TryGetValue("nexusDescription", out string? d) && !string.IsNullOrWhiteSpace(d)) desc = d;
                        else if (kv.TryGetValue("comments", out string? cm) && !string.IsNullOrWhiteSpace(cm)) desc = cm;
                        else if (kv.TryGetValue("notes", out string? nt)) desc = nt;
                    }
                    if (cat.Length == 0 && (kv.TryGetValue("nexusCategory", out string? c) || kv.TryGetValue("category", out c))) cat = c ?? string.Empty;
                    if (installFile.Length == 0 && kv.TryGetValue("installationFile", out string? f)) installFile = f;
                    if (version.Length == 0 && kv.TryGetValue("version", out string? ver)) version = ver;
                    if (homepage.Length == 0 && kv.TryGetValue("url", out string? url)) homepage = url;
                    if (source.Length == 0 && kv.TryGetValue("repository", out string? repo)) source = repo;
                    if (vortex == null && (kv.TryGetValue("nexusName", out string? n) || kv.TryGetValue("modName", out n) || kv.TryGetValue("name", out n)) && !string.IsNullOrWhiteSpace(n)) name = n;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            if (id == 0 && !string.IsNullOrEmpty(installFile))
                id = NexusIdFromName(Path.GetFileNameWithoutExtension(installFile));
            if (id == 0)
            {
                id = NexusIdFromName(folderName);
                if (id > 0) origin.Add("klasör adı");
            }

            var plugins = FindPlugins(modDirectory);
            if (plugins.Count > 0 && (author.Length == 0 || shortDesc.Length == 0 && desc.Length == 0))
            {
                var (pa, pd) = ReadPluginHeaderText(plugins[0]);
                if (author.Length == 0 && pa.Length > 0) { author = pa; origin.Add("eklenti başlığı"); }
                if (shortDesc.Length == 0 && desc.Length == 0 && pd.Length > 0) shortDesc = pd;
            }

            // Category: stored id/name first, otherwise a keyword guess (shown as "tahmin").
            if (catId == 0 && int.TryParse(cat.Trim().TrimEnd(','), out int numericCat))
            {
                if (NexusCategoryTable.EnglishName(numericCat, gameDomain).Length > 0)
                {
                    catId = numericCat;
                    cat = NexusCategoryTable.EnglishName(numericCat, gameDomain);
                }
                else if (NexusCategoryTable.IsFallout4Domain(gameDomain))
                    cat = string.Empty; // Fallout 4 id without a stored name: do not misread it with Skyrim's table
            }
            bool guessed = false;
            if (catId == 0 && cat.Length == 0)
            {
                catId = NexusCategoryTable.Guess($"{name} {folderName} {shortDesc}", gameDomain);
                guessed = catId > 0;
            }
            string catLabel = catId > 0 ? NexusCategoryTable.TurkishName(catId, cat, gameDomain) : NexusCategoryTable.TurkishName(0, cat, gameDomain);

            string sourceLabel;
            string sourceUrl;
            bool isNexusSource = string.Equals(source, "nexus", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(source, "Nexus", StringComparison.OrdinalIgnoreCase) ||
                                 (source.Length == 0 && id > 0);
            if (isNexusSource && id > 0)
            {
                sourceLabel = vortex != null && string.Equals(vortex.Source, "nexus", StringComparison.OrdinalIgnoreCase) ? "Nexus Mods" : "Nexus Mods (tahmin: dosya/klasör adı)";
                sourceUrl = homepage.Contains("nexusmods.com", StringComparison.OrdinalIgnoreCase) ? homepage : NexusModUrl(gameDomain, id);
            }
            else if (homepage.Length > 0 || (source.Length > 0 && !isNexusSource))
            {
                sourceLabel = "Başka site" + (homepage.Length > 0 && Uri.TryCreate(homepage, UriKind.Absolute, out var u) ? $" ({u.Host})" : string.Empty);
                sourceUrl = homepage;
            }
            else
            {
                sourceLabel = "Yerel / bilinmiyor";
                sourceUrl = string.Empty;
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
                ModDirectory = modDirectory,
                IsNonTextCategory = !fw && ((!string.IsNullOrEmpty(cat) && NonTextCategoryRx.IsMatch(cat)) ||
                                            (!guessed && catId > 0 && NexusCategoryTable.IsNonTextCategory(catId, cat, gameDomain))),
                GameDomain = gameDomain,
                FrameworkReason = fwWhy,
                Name = name,
                NexusId = id,
                Description = desc,
                ImagePath = FindImage(modDirectory),
                Category = cat,
                CategoryId = catId,
                CategoryLabel = catLabel,
                CategoryIsGuess = guessed,
                SourceLabel = sourceLabel,
                SourceUrl = sourceUrl,
                InfoOrigin = origin.Count > 0 ? string.Join(", ", origin.Distinct()) : "klasör",
                Author = author,
                Version = version,
                ShortDescription = shortDesc,
                PictureUrl = picture,
                Adult = vortex?.Adult,
                PluginFiles = plugins,
                IsTranslationMod = hit.Success,
                Reason = hit.Success ? $"ad/kategori: \"{hit.Value}\"" : string.Empty
            };
        }
    }
}

