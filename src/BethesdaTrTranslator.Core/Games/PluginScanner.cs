using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Games
{
    public sealed class ExtractionWorkspace
    {
        public List<TranslatableEntry> Entries { get; } = new();
        public Dictionary<string, byte[]> OriginalStringsFileBytes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, VerifiedLocalizationSource> OriginalStringsSources { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Original compiled scripts (key: Scripts\name.pex) that contain player-visible text.</summary>
        public Dictionary<string, byte[]> OriginalScriptBytes { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Script names (no extension) of compiled scripts deriving from SKI_ConfigBase (SkyUI MCM menus).</summary>
        public HashSet<string> McmScriptNames { get; } = new(StringComparer.OrdinalIgnoreCase);
        public byte[]? OriginalFontSwfBytes { get; set; }
        public string? FontSourceArchive { get; set; }
    }

    public static class PluginScanner
    {
        private static readonly string[] PluginExtensions = { ".esm", ".esp", ".esl" };
        private static readonly string[] StringsExtensions = { ".STRINGS", ".DLSTRINGS", ".ILSTRINGS" };

        public static List<DiscoveredPlugin> ScanPlugins(GameProfile profile, string installPath, IEnumerable<string>? extraModFolders = null)
        {
            string dataPath = Path.Combine(installPath, "Data");
            var result = new List<DiscoveredPlugin>();
            if (!Directory.Exists(dataPath))
                return result;

            var ccList = LoadCreationClubManifest(profile, installPath);
            var allArchives = Directory.GetFiles(dataPath, "*" + profile.ArchiveExtension, SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

            string stringsDir = Path.Combine(dataPath, "Strings");
            var allLooseStrings = Directory.Exists(stringsDir)
                ? Directory.GetFiles(stringsDir, "*.*", SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();

            var pluginFiles = Directory.GetFiles(dataPath, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => PluginExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).Equals(GamebryoUiText.PluginName, StringComparison.OrdinalIgnoreCase) && // kendi eklentilerimiz mod değildir
                            !Path.GetFileName(f).Equals(Voice.StoryMod.FileName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => GetSortWeight(Path.GetFileName(f), profile, ccList))
                .ThenBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);

            var vortexDeployment = ModManagerLocator.ReadVortexDeployment(installPath);
            foreach (string file in pluginFiles)
            {
                // A Data plugin deployed by Vortex belongs to a staging mod folder: use that mod's metadata/decision.
                string? stagingMod = ClassifyPlugin(Path.GetFileName(file), profile, ccList) == PluginCategory.Mod
                    ? vortexDeployment.SourceModDirectory(Path.GetFileName(file)) : null;
                if (stagingMod != null)
                    AddPluginCandidate(file, profile, ccList, allArchives, allLooseStrings, result,
                        sourceTag: "Vortex: " + Path.GetFileName(stagingMod), sourceDirectory: stagingMod);
                else
                    AddPluginCandidate(file, profile, ccList, allArchives, allLooseStrings, result, sourceTag: null);
            }

            // Mods installed through Mod Organizer 2 / Vortex (read-only; only enabled mods).
            var seenNames = new HashSet<string>(result.Select(r => r.FileName), StringComparer.OrdinalIgnoreCase);
            foreach (var mod in ModManagerLocator.Discover(profile, installPath, extraModFolders))
            {
                // Mods sometimes ship a "Data" subfolder; look in both places.
                var roots = new List<string> { mod.Directory };
                string nested = Path.Combine(mod.Directory, "Data");
                if (Directory.Exists(nested)) roots.Add(nested);

                foreach (string root in roots)
                {
                    var modPlugins = Directory.GetFiles(root, "*.*", SearchOption.TopDirectoryOnly)
                        .Where(f => PluginExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));

                    var modArchives = Directory.GetFiles(root, "*" + profile.ArchiveExtension, SearchOption.TopDirectoryOnly).ToList();
                    string modStringsDir = Path.Combine(root, "Strings");
                    var modLooseStrings = Directory.Exists(modStringsDir)
                        ? Directory.GetFiles(modStringsDir, "*.*", SearchOption.TopDirectoryOnly)
                        : Array.Empty<string>();

                    foreach (string mp in modPlugins)
                    {
                        if (!seenNames.Add(Path.GetFileName(mp))) continue;
                        AddPluginCandidate(mp, profile, ccList, modArchives, modLooseStrings, result, sourceTag: mod.Label, sourceDirectory: root);
                    }

                    // Eklentisi (.esp) olmayan F4SE/SKSE modları (ör. Fusion Framework, Dual Wielding): arayüz metin dosyaları
                    // (F4SE\Plugins\<Mod>_en.txt) için "taşıyıcı" kayıt eklenir; ESP gibi taranmaz, yalnızca bu metin çevrilir.
                    if (!modPlugins.Any())
                    {
                        var txts = new List<string>();
                        // Interface\Translations: yalnızca arayüz/MCM metni taşıyan (eklentisiz) menü modları.
                        foreach (string sub in new[] { @"F4SE\Plugins", @"SKSE\Plugins", @"Interface\Translations" })
                        {
                            string pdir = Path.Combine(root, sub);
                            if (!Directory.Exists(pdir)) continue;
                            txts.AddRange(Directory.GetFiles(pdir, "*.txt").Where(f =>
                                IsModTranslationFile(Path.Combine(sub, Path.GetFileName(f)))));
                        }
                        txts.AddRange(MenuJsonCodec.FindIn(root).Select(f => f.Full));
                        if (txts.Count > 0 && ModMetadata.Read(root).IsTranslationMod) txts.Clear(); // başka dilin çeviri paketi
                        // "config.json" her MCM modunda aynıdır; mod klasörünün adıyla ayrılır.
                        string carrierName = txts.Count == 0 ? string.Empty
                            : Path.GetFileName(txts[0]).Equals("config.json", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(txts[0]).Equals("keybinds.json", StringComparison.OrdinalIgnoreCase)
                                ? Path.GetFileName(Path.GetDirectoryName(txts[0])) + "." + Path.GetFileName(txts[0]) : Path.GetFileName(txts[0]);
                        if (txts.Count > 0 && seenNames.Add(carrierName))
                        {
                            var info = ModMetadata.Read(root);
                            var carrier = new DiscoveredPlugin
                            {
                                FilePath = txts[0],
                                FileName = carrierName,
                                Category = PluginCategory.Mod,
                                Selected = true,
                                SourceLabel = mod.Label,
                                SourceDirectory = root,
                                NexusId = info.NexusId,
                                ModDisplayName = info.Name,
                                ModVerdict = "ÇEVRİLECEK",
                                ModNote = "ÇEVRİLECEK: Oyun içi menü metinleri (arayüz / MCM metin dosyaları) Türkçeye çevrilir."
                            };
                            foreach (string extra in txts.Skip(1)) carrier.LooseStringsFiles.Add(extra);
                            result.Add(carrier);
                        }
                    }
                }
            }

            return result;
        }

        private static void AddPluginCandidate(
            string file,
            GameProfile profile,
            HashSet<string> ccList,
            List<string> archives,
            string[] looseStrings,
            List<DiscoveredPlugin> result,
            string? sourceTag,
            string? sourceDirectory = null)
        {
            string fileName = Path.GetFileName(file);
            string baseName = Path.GetFileNameWithoutExtension(file);
            var hdr = PluginRecordCodec.ReadHeader(file, profile.GameType);

            var plugin = new DiscoveredPlugin
            {
                FilePath = file,
                FileName = fileName,
                Category = ClassifyPlugin(fileName, profile, ccList),
                IsLocalized = hdr.IsLocalized,
                IsEslFlagged = hdr.IsEslFlagged,
                Selected = true,
                SourceLabel = sourceTag ?? "Oyun Data",
                SourceDirectory = sourceDirectory
            };

            if (!string.IsNullOrEmpty(sourceDirectory) || plugin.Category == PluginCategory.Mod)
            {
                ModMetadata info;
                if (!string.IsNullOrEmpty(sourceDirectory))
                {
                    info = ModMetadata.Read(sourceDirectory);
                    // Deployed Data copy of a staging plugin (Vortex hardlink/copy): remember the staging original too.
                    string staged = Path.Combine(sourceDirectory, fileName);
                    if (!File.Exists(staged)) staged = Path.Combine(sourceDirectory, "Data", fileName);
                    if (File.Exists(staged) && !string.Equals(Path.GetFullPath(staged), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase))
                        plugin.StagingFilePath = staged;
                }
                else
                {
                    info = ModMetadata.ReadLoosePlugin(file);
                    plugin.SourceLabel = "Data (elle kurulmuş)";
                }
                plugin.NexusId = info.NexusId;
                plugin.ModDisplayName = info.Name;
                var decision = ModTranslationAdvisor.Decide(info, new[] { file }, profile.GameType);
                plugin.ModVerdict = decision.Verdict;
                plugin.ModNote = $"{decision.Verdict}: {decision.Reason}";
                if (!decision.ShouldTranslate) plugin.Selected = false;
            }

            foreach (string arch in archives)
            {
                string archName = Path.GetFileNameWithoutExtension(arch);
                if (string.Equals(archName, baseName, StringComparison.OrdinalIgnoreCase) ||
                    archName.StartsWith(baseName + " - ", StringComparison.OrdinalIgnoreCase))
                {
                    plugin.LinkedArchivePaths.Add(arch);
                }
            }

            foreach (string sFile in looseStrings)
            {
                string sfName = Path.GetFileName(sFile);
                if (sfName.StartsWith(baseName + "_", StringComparison.OrdinalIgnoreCase))
                {
                    plugin.LooseStringsFiles.Add(sFile);
                }
            }

            result.Add(plugin);
        }

        public static ExtractionWorkspace ExtractAllTranslatableText(
            GameProfile profile,
            string installPath,
            IEnumerable<DiscoveredPlugin> selectedPlugins,
            bool forceUtf8,
            IProgress<TranslationProgressReport>? progress = null,
            bool includeModContent = true)
        {
            var workspace = new ExtractionWorkspace();
            Encoding encoding = profile.GetStringsEncoding(forceUtf8);
            // Compiled Papyrus scripts exist in the Skyrim and Fallout 4 families only. Scripts are shipped as
            // loose files in the isolated mod output, so direct-install runs never extract them.
            bool scanScripts = includeModContent &&
                GameCatalog.GetFamily(profile.GameType) is GameFamily.Skyrim or GameFamily.Fallout4;
            var loadOrder = Deployment.PluginActivationChecker.LoadOrder(profile.GameType);
            bool LoadsAfter(string a, string b)
            {
                int ra = Deployment.PluginActivationChecker.ArchiveRank(loadOrder, a), rb = Deployment.PluginActivationChecker.ArchiveRank(loadOrder, b);
                return ra != rb ? ra > rb : string.Compare(a, b, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            var archiveScripts = new Dictionary<string, (string Archive, byte[]? Bytes)>(StringComparer.OrdinalIgnoreCase);
            var archiveModTranslations = new Dictionary<string, (string Archive, byte[] Bytes)>(StringComparer.OrdinalIgnoreCase);
            string dataPath = Path.Combine(installPath, "Data");
            var pluginList = selectedPlugins.Where(p => p.Selected).ToList();

            var globalArchiveCandidates = Directory.Exists(dataPath)
                ? Directory.GetFiles(dataPath, "*" + profile.ArchiveExtension, SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();

            // Pre-index all Strings\ and Interface\fonts_en.swf files from relevant archives in a SINGLE pass!
            // Skip massive asset-only archives (- Textures*, - Voices*, - Sounds*, - Meshes*, - Animations*, - Shaders*).
            progress?.Report(new TranslationProgressReport
            {
                Phase = "[1] Sistem 1 — Hızlı Arşiv İndeksleme",
                Message = "BSA/BA2 arşivlerindeki metin ve font dosyaları paralel indeksleniyor...",
                Completed = 0,
                Total = 1
            });

            var archiveStringsCache = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var archiveStringSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var archiveInterfaceFiles = new Dictionary<string, (byte[] Bytes, string Archive)>(StringComparer.OrdinalIgnoreCase);
            var creationPlugins = LoadCreationClubManifest(profile, installPath);
            var archivePathsToScan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // When only MO2/Vortex mods are selected, the base game's archives are not text sources: scripts,
            // interface text and strings of the game itself would otherwise leak into the mod's translation (and
            // the output mod would ship vanilla scripts that override other mods). The game font archive is still
            // read for its font only.
            bool modsOnly = pluginList.Count > 0 && pluginList.All(p => !string.IsNullOrEmpty(p.SourceDirectory) || p.Category == PluginCategory.Mod);
            var fontOnlyArchives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string arch in globalArchiveCandidates)
            {
                if (modsOnly)
                {
                    if (string.Equals(Path.GetFileName(arch), profile.FontArchiveName, StringComparison.OrdinalIgnoreCase))
                    {
                        archivePathsToScan.Add(arch);
                        fontOnlyArchives.Add(arch);
                    }
                    continue;
                }
                if (!IsAssetOnlyArchive(arch))
                    archivePathsToScan.Add(arch);
            }
            foreach (var p in pluginList)
            {
                foreach (string arch in p.LinkedArchivePaths)
                {
                    if (!IsAssetOnlyArchive(arch))
                        archivePathsToScan.Add(arch);
                }
            }

            int ioWorkers = Math.Clamp(Environment.ProcessorCount, 8, 16);
            object archiveGate = new();
            System.Threading.Tasks.Parallel.ForEach(
                archivePathsToScan,
                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = ioWorkers },
                arch =>
                {
                    if (!File.Exists(arch)) return;
                    try
                    {
                        using var reader = ArchiveFactory.Open(arch);
                        var localStrings = new List<(string Path, byte[] Bytes)>();
                        var localInterface = new List<(string Path, byte[] Bytes)>();
                        var localScripts = new List<(string Path, byte[]? Bytes)>();
                        var localModTranslations = new List<(string Path, byte[] Bytes)>();
                        byte[]? foundFont = null;
                        bool fontOnly = fontOnlyArchives.Contains(arch);

                        foreach (var entry in reader.Files)
                        {
                            if (fontOnly)
                            {
                                if (workspace.OriginalFontSwfBytes == null &&
                                    string.Equals(entry.VirtualPath, profile.FontSwfRelativePath, StringComparison.OrdinalIgnoreCase))
                                    foundFont = reader.ReadFile(entry.VirtualPath);
                            }
                            else if (scanScripts && IsModTranslationFile(entry.VirtualPath))
                            {
                                localModTranslations.Add((entry.VirtualPath, reader.ReadFile(entry.VirtualPath)));
                            }
                            else if (scanScripts &&
                                entry.VirtualPath.StartsWith(@"Scripts\", StringComparison.OrdinalIgnoreCase) &&
                                entry.VirtualPath.EndsWith(".pex", StringComparison.OrdinalIgnoreCase))
                            {
                                // Keep bytes only when the script has player-visible text; the entry itself is still
                                // recorded so a later archive's text-free version overrides an earlier one.
                                byte[] pexBytes = reader.ReadFile(entry.VirtualPath);
                                if (IsMcmScript(pexBytes)) lock (archiveGate) workspace.McmScriptNames.Add(Path.GetFileNameWithoutExtension(entry.VirtualPath));
                                localScripts.Add((entry.VirtualPath, TryFindScriptText(pexBytes, encoding) ? pexBytes : null));
                            }
                            else if (entry.VirtualPath.StartsWith(@"Strings\", StringComparison.OrdinalIgnoreCase) &&
                                StringsExtensions.Any(ext => entry.VirtualPath.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))
                            {
                                localStrings.Add((entry.VirtualPath, reader.ReadFile(entry.VirtualPath)));
                            }
                            else if (IsEnglishInterfaceTranslate(entry.VirtualPath) ||
                                (entry.VirtualPath.StartsWith(@"Interface\", StringComparison.OrdinalIgnoreCase) &&
                                 CreditsTextCodec.IsCreditsPath(entry.VirtualPath)))
                            {
                                localInterface.Add((entry.VirtualPath, reader.ReadFile(entry.VirtualPath)));
                            }
                            else if (workspace.OriginalFontSwfBytes == null &&
                                     string.Equals(Path.GetFileName(arch), profile.FontArchiveName, StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(entry.VirtualPath, profile.FontSwfRelativePath, StringComparison.OrdinalIgnoreCase))
                            {
                                foundFont = reader.ReadFile(entry.VirtualPath);
                            }
                        }

                        lock (archiveGate)
                        {
                            foreach (var (mpath, mbytes) in localModTranslations)
                            {
                                if (!archiveModTranslations.TryGetValue(mpath, out var existingMod) ||
                                    string.Compare(arch, existingMod.Archive, StringComparison.OrdinalIgnoreCase) >= 0)
                                    archiveModTranslations[mpath] = (arch, mbytes);
                            }
                            foreach (var (spath, sbytes) in localScripts)
                            {
                                // Aynı adlı betikte oyundaki gibi yükleme sırası sonraki olan geçerlidir; sıra bilinmiyorsa ada bakılır.
                                if (!archiveScripts.TryGetValue(spath, out var existingScript) ||
                                    LoadsAfter(arch, existingScript.Archive))
                                    archiveScripts[spath] = (arch, sbytes);
                            }
                            foreach (var (vpath, bytes) in localStrings)
                            {
                                if (!archiveStringsCache.TryGetValue(vpath, out _) ||
                                    string.Compare(arch, archiveStringSources[vpath], StringComparison.OrdinalIgnoreCase) < 0)
                                {
                                    archiveStringsCache[vpath] = bytes;
                                    archiveStringSources[vpath] = arch;
                                }
                            }
                            // Mod arşivindeki Translate_*.txt / credits.txt asla İngilizce kaynak olmaz (kökeni doğrulanamaz → kurulum durur).
                            if (IsTrustedOfficialArchive(arch, profile, installPath, creationPlugins))
                            {
                                foreach (var (vpath, bytes) in localInterface)
                                {
                                    string name = Path.GetFileName(vpath);
                                    if (!archiveInterfaceFiles.TryGetValue(name, out var existing) ||
                                        PreferInterfaceArchive(arch, existing.Archive, profile))
                                        archiveInterfaceFiles[name] = (bytes, arch);
                                }
                            }
                            if (foundFont != null && workspace.OriginalFontSwfBytes == null && SwfTurkishFontPatcher.ValidateStructure(foundFont))
                            {
                                workspace.OriginalFontSwfBytes = foundFont;
                                workspace.FontSourceArchive = arch;
                            }
                        }
                    }
                    catch { }
                });

            // A trusted game archive is the font source of record; loose overrides can be malformed.
            string looseFont = Path.Combine(dataPath, profile.FontSwfRelativePath);
            if (workspace.OriginalFontSwfBytes == null && File.Exists(looseFont))
            {
                try
                {
                    var bytes = File.ReadAllBytes(looseFont);
                    if (SwfTurkishFontPatcher.ValidateStructure(bytes))
                    {
                        workspace.OriginalFontSwfBytes = bytes;
                        workspace.FontSourceArchive = looseFont;
                    }
                }
                catch (IOException) { }
            }

            if (!modsOnly) AddEnglishInterfaceText(profile, dataPath, archiveInterfaceFiles, workspace);
            if (!modsOnly) AddCreditsText(profile, dataPath, archiveInterfaceFiles, workspace);
            if (scanScripts)
            {
                // Loose scripts / MCM translations of selected MO2/Vortex mods are scanned too (read-only);
                // later roots override earlier ones, like a mod manager's virtual file system.
                var looseRoots = new List<string>();
                if (!modsOnly) looseRoots.Add(dataPath);
                looseRoots.AddRange(pluginList
                    .Where(p => !string.IsNullOrEmpty(p.SourceDirectory))
                    .Select(p => p.SourceDirectory!)
                    .Distinct(StringComparer.OrdinalIgnoreCase));
                AddPapyrusScriptText(looseRoots, archiveScripts, encoding, workspace,
                    modsOnly ? dataPath : null, pluginList.Where(p => string.IsNullOrEmpty(p.SourceDirectory)).Select(p => p.FilePath).ToList());
                // Mod yöneticisi klasörü olmayan (doğrudan Data'ya kurulmuş) modların menü / MCM dosyaları da Data'da durur.
                bool manualMods = modsOnly && pluginList.Any(p => string.IsNullOrEmpty(p.SourceDirectory));
                var uiRoots = manualMods ? new[] { dataPath }.Concat(looseRoots).ToList() : looseRoots;
                AddModTranslationFiles(uiRoots, archiveModTranslations, workspace, dataPath, manualMods);
            }

            int totalPlugins = pluginList.Count;
            if (totalPlugins == 0)
                return workspace;

            int chunkCount = Math.Clamp(totalPlugins, 1, 3);
            int chunkSize = (int)Math.Ceiling(totalPlugins / (double)chunkCount);
            int completedPlugins = 0;
            object workspaceGate = new();

            for (int c = 0; c < chunkCount; c++)
            {
                var chunk = pluginList.Skip(c * chunkSize).Take(chunkSize).ToList();
                if (chunk.Count == 0) continue;

                int chunkNum = c + 1;
                progress?.Report(new TranslationProgressReport
                {
                    Phase = $"[1] Sistem 1 — Hızlı Tarama (Parça {chunkNum}/{chunkCount})",
                    Message = $"Parça {chunkNum}/{chunkCount} paralel taranıyor ({chunk.Count} dosya)...",
                    Completed = completedPlugins,
                    Total = totalPlugins
                });

                System.Threading.Tasks.Parallel.ForEach(
                    chunk,
                    new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = ioWorkers },
                    plugin =>
                    {
                        // Taşıyıcı kayıt (.txt / .json): eklenti değil; metinleri AddModTranslationFiles ile alındı.
                        var extractedPlugin = plugin.IsTextCarrier
                            ? new PluginExtractionResult()
                            : PluginRecordCodec.Extract(plugin.FilePath, encoding, profile.GameType);
                        var localEntries = new List<TranslatableEntry>();
                        var localStrings = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                        var localStringSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                        if (plugin.IsLocalized)
                        {
                            foreach (string ext in StringsExtensions)
                            {
                                byte[]? stringsBytes = FindStringsBytesFast(
                                    plugin.BaseName,
                                    ext,
                                    dataPath,
                                    plugin.LooseStringsFiles,
                                    archiveStringsCache,
                                    out string outputRelativePath);

                                if (stringsBytes == null) continue;

                                localStrings[outputRelativePath] = stringsBytes;
                                if (archiveStringSources.TryGetValue(outputRelativePath, out string? sourceArchive))
                                    localStringSources[outputRelativePath] = sourceArchive;
                                var kind = StringsFileCodec.DetectKind(ext);
                                var parsed = StringsFileCodec.Read(stringsBytes, kind, encoding);

                                var textKind = kind switch
                                {
                                    StringsFileKind.DlStrings => TextSourceKind.DlStringsFile,
                                    StringsFileKind.IlStrings => TextSourceKind.IlStringsFile,
                                    _ => TextSourceKind.StringsFile
                                };

                                foreach (var item in parsed)
                                {
                                    if (string.IsNullOrWhiteSpace(item.Text)) continue;

                                    extractedPlugin.LocalizedContexts.TryGetValue((textKind, item.Id), out string? ctx);
                                    string key = $"{plugin.FileName}::{ext}::{item.Id:X8}";
                                    localEntries.Add(new TranslatableEntry
                                    {
                                        UniqueKey = key,
                                        PluginFileName = plugin.FileName,
                                        SourceKind = textKind,
                                        StringsFilePathInOutput = outputRelativePath,
                                        StringId = item.Id,
                                        RecordType = ctx ?? "STRINGS",
                                        SubrecordType = ext.TrimStart('.'),
                                        OriginalText = item.Text,
                                        IsCharacterNameCandidate = extractedPlugin.ProtectedNameStringIds.Contains((textKind, item.Id))
                                    });
                                }
                            }
                        }

                        localEntries.AddRange(extractedPlugin.EmbeddedEntries.Where(e =>
                            e.SubrecordType != "VMAD" || IsMcmScriptEntry(e, workspace)));
                        plugin.ExtractedTextCount = localEntries.Count;

                        lock (workspaceGate)
                        {
                            foreach (var kv in localStrings)
                            {
                                workspace.OriginalStringsFileBytes[kv.Key] = kv.Value;
                                if (localStringSources.TryGetValue(kv.Key, out string? sourceArchive))
                                {
                                    var sourceInfo = new FileInfo(sourceArchive);
                                    workspace.OriginalStringsSources[kv.Key] = new VerifiedLocalizationSource
                                    {
                                        Bytes = kv.Value,
                                        ArchivePath = sourceArchive,
                                        ArchiveEntry = kv.Key.Replace('/', '\\'),
                                        Language = "en",
                                        IsTrustedGameArchive = IsTrustedOfficialArchive(sourceArchive, profile, installPath, creationPlugins),
                                        ArchiveLength = sourceInfo.Length,
                                        ArchiveLastWriteUtc = sourceInfo.LastWriteTimeUtc
                                    };
                                }
                            }
                            workspace.Entries.AddRange(localEntries);
                            completedPlugins++;
                            progress?.Report(new TranslationProgressReport
                            {
                                Phase = $"[1] Sistem 1 — Hızlı Tarama (Parça {chunkNum}/{chunkCount})",
                                Message = $"Parça {chunkNum}/{chunkCount}: {plugin.FileName} ({localEntries.Count} metin)",
                                Completed = completedPlugins,
                                Total = totalPlugins
                            });
                        }
                    });
            }

            if (!modsOnly) AddGamebryoUiText(profile, installPath, encoding, workspace);

            progress?.Report(new TranslationProgressReport
            {
                Phase = "[1] Sistem 1 — Tarama Tamamlandı",
                Message = $"{chunkCount} parça tarandı: toplam {workspace.Entries.Count:N0} metin çıkarıldı.",
                Completed = totalPlugins,
                Total = totalPlugins
            });

            return workspace;
        }

        /// <summary>
        /// Fallout 3 / New Vegas / Oblivion: exe içindeki varsayılan menü metinleri (ESM'de bulunmayan GMST'ler) ve
        /// Oblivion'un menus\strings.xml dosyası. Bunlar olmadan ana menü, envanter ve ayar düğmeleri İngilizce kalıyordu.
        /// </summary>
        private static void AddGamebryoUiText(GameProfile profile, string installPath, Encoding encoding, ExtractionWorkspace workspace)
        {
            if (!GamebryoUiText.Applies(profile.GameType)) return;
            var defined = new HashSet<string>(workspace.Entries.Where(e => e.RecordType == "GMST").Select(e => e.EditorId), StringComparer.OrdinalIgnoreCase);
            foreach (var (name, english) in GamebryoUiText.ReadExeDefaults(installPath, profile.GameType).OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (defined.Contains(name)) continue;
                // "F1", "E)" gibi tek harfli tuş etiketleri metin değildir.
                if (!GamebryoUiText.TryGetCurated(name, english, out _) && !System.Text.RegularExpressions.Regex.IsMatch(english, @"\p{L}{2}")) continue;
                workspace.Entries.Add(new TranslatableEntry
                {
                    UniqueKey = $"{GamebryoUiText.PluginName}::GMST::{name}",
                    PluginFileName = GamebryoUiText.PluginName,
                    SourceKind = TextSourceKind.EmbeddedSubrecord,
                    RecordType = "GMST",
                    SubrecordType = "DATA",
                    EditorId = name,
                    OriginalText = english
                });
            }

            if (profile.GameType != GameType.OblivionClassic) return;
            byte[]? xml = null;
            string loose = Path.Combine(installPath, "Data", GamebryoUiText.OblivionStringsXml);
            try
            {
                // Arayüz modunun (ör. DarNified UI) kendi strings.xml dosyası varsa o temel alınır; önceki Türkçe kurulum alınmaz.
                if (File.Exists(loose))
                {
                    byte[] lb = File.ReadAllBytes(loose);
                    if (GamebryoUiText.ReadStringsXml(lb, encoding).Count(l => TurkishTextHeuristics.LooksTurkish(l.Text)) < 3) xml = lb;
                }
                if (xml == null)
                {
                    string bsa = Path.Combine(installPath, "Data", profile.FontArchiveName);
                    if (File.Exists(bsa))
                    {
                        using var reader = ArchiveFactory.Open(bsa);
                        if (reader.Contains(GamebryoUiText.OblivionStringsXml)) xml = reader.ReadFile(GamebryoUiText.OblivionStringsXml);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { }
            if (xml == null) return;
            workspace.OriginalStringsFileBytes[GamebryoUiText.OblivionStringsXml] = xml;
            foreach (var (index, name, text) in GamebryoUiText.ReadStringsXml(xml, encoding))
                if (text.Any(char.IsLetter))
                    workspace.Entries.Add(new TranslatableEntry
                    {
                        UniqueKey = $"INTERFACE::{GamebryoUiText.OblivionStringsXml}::{index}::{name}",
                        PluginFileName = "Interface",
                        SourceKind = TextSourceKind.InterfaceText,
                        StringsFilePathInOutput = GamebryoUiText.OblivionStringsXml,
                        StringId = (uint)index,
                        InterfaceKey = name,
                        RecordType = "GMST",
                        EditorId = "xml:" + name,
                        OriginalText = text
                    });
        }

        private static bool IsEnglishInterfaceTranslate(string virtualPath)
        {
            if (!virtualPath.StartsWith(@"Interface\", StringComparison.OrdinalIgnoreCase)) return false;
            string name = Path.GetFileName(virtualPath);
            return name.Equals("Translate_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Translate_en.txt", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Gevşek Translate_*.txt önceki Türkçe kurulumdan kalmış mı (değerlerin belirgin kısmı Türkçe)?</summary>
        internal static bool LooksTurkishInterfaceText(byte[] bytes)
        {
            try
            {
                var values = InterfaceTextCodec.Read(bytes).Lines
                    .Where(l => l.Key != null && !string.IsNullOrWhiteSpace(l.Value)).Select(l => l.Value!).ToList();
                if (values.Count == 0) return false;
                int tr = values.Count(v => TurkishTextHeuristics.LooksTurkish(v));
                return tr >= 3 && tr * 20 >= values.Count; // ≥%5 Türkçe satır
            }
            catch { return false; }
        }

        private static void AddEnglishInterfaceText(
            GameProfile profile,
            string dataPath,
            IReadOnlyDictionary<string, (byte[] Bytes, string Archive)> archived,
            ExtractionWorkspace workspace)
        {
            if (!profile.IsFullTranslationSupported) return;
            bool fallout = profile.GameType is GameType.Fallout3 or GameType.FalloutNV or GameType.Fallout4 or GameType.Fallout4VR;
            string preferredName = fallout ? "Translate_en.txt" : "Translate_ENGLISH.txt";
            string alternateName = fallout ? "Translate_ENGLISH.txt" : "Translate_en.txt";
            string interfaceDir = Path.Combine(dataPath, "Interface");
            // İngilizce kaynak her zaman resmî arşiv kopyasıdır; Data\Interface'taki gevşek dosya önceki Türkçe
            // kurulumumuzdan kalmış olabilir (kökeni doğrulanamaz → yedek durur). Gevşek kopya yalnızca arşivde
            // hiç yoksa ve Türkçe görünmüyorsa kullanılır.
            string? selectedName = new[] { preferredName, alternateName }.FirstOrDefault(name => archived.ContainsKey(name));
            byte[] bytes;
            if (selectedName != null)
            {
                bytes = archived[selectedName].Bytes;
            }
            else
            {
                selectedName = new[] { preferredName, alternateName }.FirstOrDefault(name => File.Exists(Path.Combine(interfaceDir, name)));
                if (selectedName == null) return;
                bytes = File.ReadAllBytes(Path.Combine(interfaceDir, selectedName));
                if (LooksTurkishInterfaceText(bytes)) return;
            }

            string relativePath = Path.Combine("Interface", selectedName);
            workspace.OriginalStringsFileBytes[relativePath] = bytes;
            // Yedek/kurulum için kökeni doğrulanabilir olsun: bayt'lar resmî arşivden geliyorsa kaynak olarak kaydedilir.
            if (archived.TryGetValue(selectedName, out var arch) && File.Exists(arch.Archive))
            {
                var ai = new FileInfo(arch.Archive);
                workspace.OriginalStringsSources[relativePath] = new VerifiedLocalizationSource
                {
                    Bytes = bytes,
                    ArchivePath = arch.Archive,
                    ArchiveEntry = relativePath,
                    Language = "en",
                    IsTrustedGameArchive = IsTrustedOfficialArchive(arch.Archive, profile, Path.GetDirectoryName(dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? dataPath, new HashSet<string>(StringComparer.OrdinalIgnoreCase)),
                    ArchiveLength = ai.Length,
                    ArchiveLastWriteUtc = ai.LastWriteTimeUtc
                };
            }
            InterfaceTextDocument document = InterfaceTextCodec.Read(bytes);
            foreach (var line in document.Lines)
            {
                if (line.Key == null || string.IsNullOrWhiteSpace(line.Value)) continue;
                workspace.Entries.Add(new TranslatableEntry
                {
                    UniqueKey = $"INTERFACE::{selectedName}::{line.Index}::{line.Key}",
                    PluginFileName = "Interface",
                    SourceKind = TextSourceKind.InterfaceText,
                    StringsFilePathInOutput = relativePath,
                    StringId = (uint)line.Index,
                    InterfaceKey = line.Key,
                    RecordType = "INTERFACE",
                    OriginalText = line.Value
                });
            }
        }

        /// <summary>
        /// Interface\credits.txt: yalnızca görev başlıkları (BÜYÜK HARF) çeviriye girer, ad soyadlar girmez.
        /// Kaynak her zaman arşivdeki orijinaldir; Data\Interface'taki gevşek kopya bizim önceki Türkçe çıktımız olabilir.
        /// </summary>
        private static void AddCreditsText(
            GameProfile profile,
            string dataPath,
            IReadOnlyDictionary<string, (byte[] Bytes, string Archive)> archived,
            ExtractionWorkspace workspace)
        {
            if (!profile.IsFullTranslationSupported) return;
            byte[]? bytes = archived.TryGetValue(CreditsTextCodec.FileName, out var a) ? a.Bytes : null;
            string loose = Path.Combine(dataPath, "Interface", CreditsTextCodec.FileName);
            if (bytes == null && File.Exists(loose))
            {
                bytes = File.ReadAllBytes(loose);
                if (CreditsTextCodec.ReadHeadings(bytes).Count(h => TurkishTextHeuristics.LooksTurkish(h.Item2)) >= 3) return;
            }
            if (bytes == null) return;

            string relativePath = Path.Combine("Interface", CreditsTextCodec.FileName);
            workspace.OriginalStringsFileBytes[relativePath] = bytes;
            if (archived.TryGetValue(CreditsTextCodec.FileName, out var ca) && File.Exists(ca.Archive))
            {
                var ci = new FileInfo(ca.Archive);
                workspace.OriginalStringsSources[relativePath] = new VerifiedLocalizationSource
                {
                    Bytes = ca.Bytes, ArchivePath = ca.Archive, ArchiveEntry = relativePath, Language = "en",
                    IsTrustedGameArchive = IsTrustedOfficialArchive(ca.Archive, profile, Path.GetDirectoryName(dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? dataPath, new HashSet<string>(StringComparer.OrdinalIgnoreCase)),
                    ArchiveLength = ci.Length, ArchiveLastWriteUtc = ci.LastWriteTimeUtc
                };
            }
            foreach (var (index, text) in CreditsTextCodec.ReadHeadings(bytes))
            {
                workspace.Entries.Add(new TranslatableEntry
                {
                    UniqueKey = $"CREDITS::{index}",
                    PluginFileName = "Interface",
                    SourceKind = TextSourceKind.InterfaceText,
                    StringsFilePathInOutput = relativePath,
                    StringId = (uint)index,
                    InterfaceKey = "$CREDITS",
                    RecordType = "CREDITS",
                    OriginalText = text
                });
            }
        }

        /// <summary>Interface\Translations\&lt;Mod&gt;_ENGLISH.txt (Skyrim, SkyUI MCM) or _en.txt (Fallout 4 MCM).</summary>
        private static bool IsModTranslationFile(string virtualPath)
        {
            // F4SE / SKSE eklentileri (ör. Fusion Framework): F4SE\Plugins\<Mod>_en.txt, aynı "$ANAHTAR<TAB>değer" biçimi.
            if (virtualPath.StartsWith(@"F4SE\Plugins\", StringComparison.OrdinalIgnoreCase) ||
                virtualPath.StartsWith(@"SKSE\Plugins\", StringComparison.OrdinalIgnoreCase))
            {
                string pn = Path.GetFileName(virtualPath);
                return pn.EndsWith("_en.txt", StringComparison.OrdinalIgnoreCase) ||
                       pn.EndsWith("_english.txt", StringComparison.OrdinalIgnoreCase);
            }
            if (!virtualPath.StartsWith(@"Interface\Translations\", StringComparison.OrdinalIgnoreCase)) return false;
            string name = Path.GetFileName(virtualPath);
            if (Deployment.CheckedLanguageFiles.IsOurs(name)) return false; // kendi Türkçe dosyamız yeniden kaynak olmaz
            return name.EndsWith("_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) ||
                   name.EndsWith("_en.txt", StringComparison.OrdinalIgnoreCase);
        }

        private static void AddModTranslationFiles(
            IReadOnlyList<string> looseRoots,
            IReadOnlyDictionary<string, (string Archive, byte[] Bytes)> archived,
            ExtractionWorkspace workspace,
            string dataRoot,
            bool dataHoldsMods = false)
        {
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in archived)
                files[kv.Key.Replace('/', '\\')] = kv.Value.Bytes;

            // Loose files override archived ones.
            foreach (string root in looseRoots)
            {
                string dir = Path.Combine(root, "Interface", "Translations");
                foreach (string file in Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*.txt", SearchOption.TopDirectoryOnly) : Array.Empty<string>())
                {
                    string rel = Path.Combine("Interface", "Translations", Path.GetFileName(file));
                    if (!IsModTranslationFile(rel)) continue;
                    try { files[rel] = File.ReadAllBytes(file); }
                    catch (IOException) { }
                }

                // F4SE/SKSE eklenti metinleri: yalnızca mod klasörlerinde (oyunun Data klasöründe değil; orası ana oyun çevirisi).
                if (!dataHoldsMods && string.Equals(Path.GetFullPath(root).TrimEnd('\\'), Path.GetFullPath(dataRoot).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    continue;
                foreach (string sub in new[] { "F4SE", "SKSE" })
                {
                    string pdir = Path.Combine(root, sub, "Plugins");
                    if (!Directory.Exists(pdir)) continue;
                    foreach (string file in Directory.EnumerateFiles(pdir, "*.txt", SearchOption.TopDirectoryOnly))
                    {
                        string rel = Path.Combine(sub, "Plugins", Path.GetFileName(file));
                        if (!IsModTranslationFile(rel)) continue;
                        try { files[rel] = File.ReadAllBytes(file); }
                        catch (IOException) { }
                    }
                }
            }

            AddMenuJsonFiles(looseRoots, workspace, dataRoot, dataHoldsMods);

            foreach (var kv in files.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                InterfaceTextDocument document;
                try { document = InterfaceTextCodec.Read(kv.Value); }
                catch (InvalidDataException) { continue; } // not UTF-16 LE: leave the mod's file alone

                bool any = false;
                foreach (var line in document.Lines)
                {
                    if (line.Key == null || string.IsNullOrWhiteSpace(line.Value)) continue;
                    any = true;
                    workspace.Entries.Add(new TranslatableEntry
                    {
                        UniqueKey = $"INTERFACE::{kv.Key}::{line.Index}::{line.Key}",
                        PluginFileName = "Interface",
                        SourceKind = TextSourceKind.InterfaceText,
                        StringsFilePathInOutput = kv.Key,
                        StringId = (uint)line.Index,
                        InterfaceKey = line.Key,
                        RecordType = "INTERFACE",
                        OriginalText = line.Value
                    });
                }
                if (any)
                    workspace.OriginalStringsFileBytes[kv.Key] = kv.Value;
            }
        }

        /// <summary>Oyun içi mod yöneticilerinin JSON menüleri (MCM Helper, Fallout 4 MCM, SKSE Menu Framework).</summary>
        private static void AddMenuJsonFiles(IReadOnlyList<string> looseRoots, ExtractionWorkspace workspace, string dataRoot, bool dataHoldsMods = false)
        {
            foreach (string root in looseRoots)
            {
                if (!dataHoldsMods && string.Equals(Path.GetFullPath(root).TrimEnd('\\'), Path.GetFullPath(dataRoot).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    continue;
                foreach (var (rel, file) in MenuJsonCodec.FindIn(root))
                {
                    byte[] bytes;
                    try { bytes = File.ReadAllBytes(file); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                    var texts = MenuJsonCodec.Read(bytes, rel);
                    if (texts.Count == 0) continue;
                    workspace.Entries.RemoveAll(e => string.Equals(e.StringsFilePathInOutput, rel, StringComparison.OrdinalIgnoreCase));
                    foreach (var t in texts)
                        workspace.Entries.Add(new TranslatableEntry
                        {
                            UniqueKey = $"MENUJSON::{rel}::{t.Index}",
                            PluginFileName = "Interface",
                            SourceKind = TextSourceKind.InterfaceText,
                            StringsFilePathInOutput = rel,
                            StringId = (uint)t.Index,
                            RecordType = "INTERFACE",
                            OriginalText = t.Value
                        });
                    workspace.OriginalStringsFileBytes[rel] = bytes;
                    string ini = Path.Combine(root, MenuJsonCodec.MenuFrameworkIni);
                    if (rel.Contains("SKSEMenuFramework", StringComparison.OrdinalIgnoreCase) && File.Exists(ini))
                        workspace.OriginalStringsFileBytes[MenuJsonCodec.MenuFrameworkIni] = File.ReadAllBytes(ini);
                }
            }
        }

        private static readonly byte[] SkiConfigBaseAscii = Encoding.ASCII.GetBytes("SKI_ConfigBase");

        private static bool IsMcmScriptEntry(TranslatableEntry e, ExtractionWorkspace workspace)
        {
            string[] parts = e.UniqueKey.Split(new[] { "::" }, StringSplitOptions.None);
            return parts.Length >= 6 && workspace.McmScriptNames.Contains(parts[4]);
        }

        private static bool IsMcmScript(byte[] pex)
        {
            for (int i = 0; i + SkiConfigBaseAscii.Length <= pex.Length; i++)
            {
                int j = 0;
                while (j < SkiConfigBaseAscii.Length && (pex[i + j] | 0x20) == (SkiConfigBaseAscii[j] | 0x20)) j++;
                if (j == SkiConfigBaseAscii.Length) return true;
            }
            return false;
        }

        private static bool TryFindScriptText(byte[] pex, Encoding encoding)
        {
            try
            {
                return PexFileCodec.Analyze(PexFileCodec.Read(pex), encoding).Translatable.Count > 0;
            }
            catch (InvalidDataException)
            {
                return false; // unreadable scripts are left to the game untouched
            }
        }

        /// <summary>Eklentinin baytlarında uzunluk önekiyle (u16) duran, betik adı olabilecek kelimeler.</summary>
        internal static HashSet<string> ScriptNamesIn(byte[] b)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            static bool Ok(byte c) => c is >= (byte)'0' and <= (byte)'9' or >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z' or (byte)'_' or (byte)':';
            for (int i = 2; i < b.Length; i++)
            {
                if (!Ok(b[i])) continue;
                int len = b[i - 2] | b[i - 1] << 8;
                if (len is < 3 or > 128 || i + len > b.Length) continue;
                int k = 0;
                while (k < len && Ok(b[i + k])) k++;
                if (k == len) names.Add(Encoding.ASCII.GetString(b, i, len));
            }
            return names;
        }

        private static void AddPapyrusScriptText(
            IReadOnlyList<string> looseRoots,
            IReadOnlyDictionary<string, (string Archive, byte[]? Bytes)> archived,
            Encoding encoding,
            ExtractionWorkspace workspace,
            string? modDataPath = null,
            IReadOnlyList<string>? manualPlugins = null)
        {
            var scripts = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in archived)
                scripts[kv.Key.Replace('/', '\\')] = kv.Value.Bytes;

            void AddLoose(string rel, string file)
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(file);
                    if (IsMcmScript(bytes)) workspace.McmScriptNames.Add(Path.GetFileNameWithoutExtension(file));
                    scripts[rel] = TryFindScriptText(bytes, encoding) ? bytes : null;
                }
                catch (IOException) { scripts[rel] = null; }
            }

            // Yalnızca modlar çevrilirken: oyun, arşivdeki betik yerine Data'daki gevşek kopyayı çalıştırır; kaynak da o olmalı.
            // Elle Data'ya kurulmuş (mod yöneticisi klasörü olmayan) modların betikleri, eklentide geçen adlarından bulunur.
            if (modDataPath != null)
            {
                foreach (string rel in scripts.Keys.ToList())
                {
                    string file = Path.Combine(modDataPath, rel);
                    if (File.Exists(file)) AddLoose(rel, file);
                }
                string dataScripts = Path.Combine(modDataPath, "Scripts");
                if (manualPlugins is { Count: > 0 } && Directory.Exists(dataScripts))
                {
                    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string plugin in manualPlugins)
                    {
                        try { used.UnionWith(ScriptNamesIn(File.ReadAllBytes(plugin))); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                    }
                    foreach (string file in Directory.EnumerateFiles(dataScripts, "*.pex", SearchOption.AllDirectories))
                    {
                        string rel = Path.Combine("Scripts", Path.GetRelativePath(dataScripts, file));
                        if (!scripts.ContainsKey(rel) && used.Contains(Path.GetRelativePath(dataScripts, file)[..^4].Replace('\\', ':'))) AddLoose(rel, file);
                    }
                }
            }

            // Loose files override archived scripts.
            foreach (string root in looseRoots)
            {
                string scriptsDir = Path.Combine(root, "Scripts");
                if (!Directory.Exists(scriptsDir)) continue;
                foreach (string file in Directory.EnumerateFiles(scriptsDir, "*.pex", SearchOption.AllDirectories))
                {
                    AddLoose(Path.Combine("Scripts", Path.GetRelativePath(scriptsDir, file)), file);
                }
            }

            foreach (var kv in scripts.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (kv.Value == null) continue;
                var script = PexFileCodec.Read(kv.Value);
                workspace.OriginalScriptBytes[kv.Key] = kv.Value;
                foreach (var text in PexFileCodec.Analyze(script, encoding).Translatable)
                {
                    workspace.Entries.Add(new TranslatableEntry
                    {
                        UniqueKey = $"PEX::{kv.Key}::{text.Index}",
                        PluginFileName = "Scripts",
                        SourceKind = TextSourceKind.PapyrusScript,
                        StringsFilePathInOutput = kv.Key,
                        StringId = (uint)text.Index,
                        RecordType = "PEX",
                        SubrecordType = "PEX",
                        OriginalText = text.Text
                    });
                }
            }
        }

        private static bool IsAssetOnlyArchive(string archivePath)
        {
            string name = Path.GetFileNameWithoutExtension(archivePath);
            return name.Contains(" - Textures", StringComparison.OrdinalIgnoreCase) ||
                   name.Contains(" - Voices", StringComparison.OrdinalIgnoreCase) ||
                   name.Contains(" - Sounds", StringComparison.OrdinalIgnoreCase) ||
                   name.Contains(" - Meshes", StringComparison.OrdinalIgnoreCase) ||
                   name.Contains(" - Animations", StringComparison.OrdinalIgnoreCase) ||
                   name.Contains(" - Shaders", StringComparison.OrdinalIgnoreCase);
        }

        private static byte[]? FindStringsBytesFast(
            string pluginBaseName,
            string ext,
            string dataPath,
            List<string> pluginLooseStrings,
            Dictionary<string, byte[]> archiveStringsCache,
            out string outputRelativePath)
        {
            string[] suffixes = { "_English", "_en" };
            foreach (string suffix in suffixes)
            {
                string fileName = $"{pluginBaseName}{suffix}{ext}";
                string relPath = Path.Combine("Strings", fileName);

                // Prefer clean original English inside .BSA/.BA2 archives first so any broken/mojibake
                // prior patch left in Data\Strings\ never pollutes the source English text!
                if (archiveStringsCache.TryGetValue(relPath, out byte[]? cachedBytes))
                {
                    outputRelativePath = relPath;
                    return cachedBytes;
                }

                string? matchedPluginLoose = pluginLooseStrings.FirstOrDefault(p =>
                    string.Equals(Path.GetFileName(p), fileName, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(matchedPluginLoose) && File.Exists(matchedPluginLoose))
                {
                    outputRelativePath = relPath;
                    return File.ReadAllBytes(matchedPluginLoose);
                }

                string loosePath = Path.Combine(dataPath, relPath);
                if (File.Exists(loosePath))
                {
                    outputRelativePath = relPath;
                    return File.ReadAllBytes(loosePath);
                }
            }

            outputRelativePath = Path.Combine("Strings", $"{pluginBaseName}_English{ext}");
            return null;
        }

        /// <summary>Arayüz metni kaynağı seçimi: oyunun arayüz arşivi (FontArchiveName) her zaman önce gelir; sonra ad sırası.</summary>
        internal static bool PreferInterfaceArchive(string candidate, string existing, GameProfile profile)
        {
            bool c = string.Equals(Path.GetFileName(candidate), profile.FontArchiveName, StringComparison.OrdinalIgnoreCase);
            bool e = string.Equals(Path.GetFileName(existing), profile.FontArchiveName, StringComparison.OrdinalIgnoreCase);
            if (c != e) return c;
            return string.Compare(candidate, existing, StringComparison.OrdinalIgnoreCase) < 0;
        }

        internal static bool IsTrustedOfficialArchive(
            string archivePath,
            GameProfile profile,
            string installPath,
            HashSet<string> creationPlugins)
        {
            string dataRoot = Path.GetFullPath(Path.Combine(installPath, "Data"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullArchivePath = Path.GetFullPath(archivePath);
            if (!fullArchivePath.StartsWith(dataRoot, StringComparison.OrdinalIgnoreCase)) return false;

            string archiveName = Path.GetFileName(archivePath);
            if (string.Equals(archiveName, profile.FontArchiveName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(archiveName, "_ResourcePack" + profile.ArchiveExtension, StringComparison.OrdinalIgnoreCase))
                return true;

            string baseName = Path.GetFileNameWithoutExtension(archiveName);
            // Resmî DLC / Creation Club arşivleri "<eklenti> - Main.ba2" / "<eklenti> - Textures.ba2" adını taşır.
            int dash = baseName.LastIndexOf(" - ", StringComparison.Ordinal);
            string pluginPart = dash > 0 ? baseName[..dash] : baseName;
            return profile.BasePluginNames.Concat(profile.OfficialDlcNames).Concat(creationPlugins)
                .Any(plugin =>
                {
                    string pb = Path.GetFileNameWithoutExtension(plugin);
                    return string.Equals(baseName, pb, StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(pluginPart, pb, StringComparison.OrdinalIgnoreCase);
                });
        }

        private static HashSet<string> LoadCreationClubManifest(GameProfile profile, string installPath)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!profile.SupportsCreationClub || string.IsNullOrWhiteSpace(profile.CreationManifestFileName))
                return set;

            string cccPath = Path.Combine(installPath, profile.CreationManifestFileName);
            if (!File.Exists(cccPath))
                return set;

            foreach (string line in File.ReadAllLines(cccPath))
            {
                string trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    set.Add(trimmed);
            }
            return set;
        }

        private static PluginCategory ClassifyPlugin(string fileName, GameProfile profile, HashSet<string> ccList)
        {
            if (profile.BasePluginNames.Contains(fileName, StringComparer.OrdinalIgnoreCase))
                return PluginCategory.BaseGame;
            if (profile.OfficialDlcNames.Contains(fileName, StringComparer.OrdinalIgnoreCase))
                return PluginCategory.OfficialDlc;
            if (profile.SupportsCreationClub &&
                (fileName.StartsWith("cc", StringComparison.OrdinalIgnoreCase) || ccList.Contains(fileName)))
                return PluginCategory.CreationClub;
            return PluginCategory.Mod;
        }

        private static int GetSortWeight(string fileName, GameProfile profile, HashSet<string> ccList) =>
            ClassifyPlugin(fileName, profile, ccList) switch
            {
                PluginCategory.BaseGame => 0,
                PluginCategory.OfficialDlc => 1,
                PluginCategory.CreationClub => 2,
                _ => 3
            };
    }
}
