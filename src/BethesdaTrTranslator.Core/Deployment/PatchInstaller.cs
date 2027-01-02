using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class DeploymentResult
    {
        public InstallMode Mode { get; set; }
        public bool UsedFallbackDirectInstall { get; set; }
        public LanguageDeploymentStrategy LanguageStrategy { get; set; }
        public string OutputFolder { get; set; } = string.Empty;
        public string? ZipPath { get; set; }
        public string? Mo2ModFolder { get; set; }
        public string? VortexZipPath { get; set; }
        public bool InstalledToMo2 { get; set; }
        public bool InstalledToVortex { get; set; }
        public BackupManifest? BackupCreated { get; set; }
        public SwfPatchReport? FontReport { get; set; }
        /// <summary>FO3/NV/Oblivion bitmap fonts patched into the output (null for SWF games).</summary>
        public BitmapFontDeployReport? BitmapFonts { get; set; }
        public int StringsFilesWritten { get; set; }
        public int PluginsRebuilt { get; set; }
        public int ScriptsWritten { get; set; }
        public bool LanguageIniUpdated { get; set; }
        public string? UninstallBatPath { get; set; }
    }

    public static class PatchInstaller
    {
        /// <summary>Betik metinlerinde orijinalin baştaki/sondaki boşlukları (birleştirme için şart) çeviride de korunur.</summary>
        // Oyun bu parçaları yan yana ekler ("24." + " of " + "Last Seed"); baştaki/sondaki boşluk düşerse sözcükler yapışır.
        internal static string KeepEdges(string original, string translated) =>
            string.IsNullOrWhiteSpace(translated) ? translated : RestoreEdgeWhitespace(original, translated);

        internal static string RestoreEdgeWhitespace(string original, string translated)
        {
            if (string.IsNullOrEmpty(original) || string.IsNullOrEmpty(translated)) return translated;
            int lead = 0;
            while (lead < original.Length && char.IsWhiteSpace(original[lead])) lead++;
            int trail = 0;
            while (trail < original.Length - lead && char.IsWhiteSpace(original[original.Length - 1 - trail])) trail++;
            string core = translated.Trim();
            return original.Substring(0, lead) + core + original.Substring(original.Length - trail);
        }

        public static DeploymentResult Deploy(
            GameProfile profile,
            string gameInstallPath,
            ExtractionWorkspace workspace,
            IReadOnlyList<DiscoveredPlugin> selectedPlugins,
            TranslationOptions options,
            IProgress<TranslationProgressReport>? progress = null)
        {
            if (!profile.IsFullTranslationSupported || profile.GameType == Models.GameType.Fallout76)
                throw new NotSupportedException("Bu oyun profili için yama/üçüncü taraf mod kurulumu desteklenmiyor; hiçbir çıktı kurulmadı.");

            // Fallout 4 has no Turkish language slot (sLanguage only knows the official languages), so a
            // "_Turkish" file set would never load: the patch must override the *_en files instead.
            options.LanguageStrategy = EffectiveLanguageStrategy(profile.GameType, options.LanguageStrategy);

            progress?.Report(new TranslationProgressReport
            {
                Phase = "[3] Sistem 3 — Dosyalar Derleniyor",
                Message = "Strings tabloları, eklentiler ve Türkçe font paralel oluşturuluyor...",
                Completed = 0,
                Total = 1
            });

            Encoding encoding = profile.GetStringsEncoding(options.ForceUtf8);
            var generatedFiles = new ConcurrentDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            // 0. Motor güvenliği (tüm oyunlar): bozuk etiketli çeviriler onarılır; onarılamayanlar aşağıdaki kapılarda
            //    İngilizce kalır. Alias/Global adı çevrilmiş bir satır Skyrim'i yükleme ekranında çökertiyordu.
            foreach (var e in workspace.Entries)
            {
                if (!string.IsNullOrEmpty(e.TranslatedText) && TagProtector.TryRepairEngineText(e.OriginalText, e.TranslatedText, out string fixedText))
                    e.TranslatedText = fixedText;
                // Oyun fontlarında uzun/orta tire glifi yok → kare kutucuk çıkıyordu.
                if (!string.IsNullOrEmpty(e.TranslatedText) && (e.TranslatedText.Contains('—') || e.TranslatedText.Contains('–')))
                    e.TranslatedText = e.TranslatedText.Replace('—', '-').Replace('–', '-');
            }

            // 1. Rebuild all translated .STRINGS / .DLSTRINGS / .ILSTRINGS files in parallel
            var entriesByStringsFile = workspace.Entries
                .Where(e => e.SourceKind is not TextSourceKind.EmbeddedSubrecord and not TextSourceKind.InterfaceText
                        and not TextSourceKind.PapyrusScript &&
                    !string.IsNullOrEmpty(e.StringsFilePathInOutput))
                .GroupBy(e => e.StringsFilePathInOutput, StringComparer.OrdinalIgnoreCase)
                .ToList();

            Parallel.ForEach(entriesByStringsFile, group =>
            {
                string origRelPath = group.Key;
                string targetRelPath = options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage
                    ? Regex.Replace(origRelPath, @"_(English|en)(?=\.[^.]+$)", "_Turkish", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                    : origRelPath;

                var kind = StringsFileCodec.DetectKind(origRelPath);
                var translatedById = group
                    .Where(e => e.QualityValidated && e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error) &&
                        TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText))
                    .ToDictionary(e => e.StringId, e => e.TranslatedText);

                List<StringsEntry> rebuilt;
                if (workspace.OriginalStringsFileBytes.TryGetValue(origRelPath, out byte[]? origBytes))
                {
                    rebuilt = StringsFileCodec.Read(origBytes, kind, encoding);
                    foreach (var item in rebuilt)
                    {
                        if (translatedById.TryGetValue(item.Id, out string? trText) &&
                            !string.IsNullOrEmpty(trText) && !string.IsNullOrWhiteSpace(item.Text))
                        {
                            item.Text = KeepEdges(item.Text, trText);
                        }
                    }
                    if (options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage)
                    {
                        var brokenIds = group
                            .Where(e => e.Status is TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error)
                            .Select(e => e.StringId)
                            .ToHashSet();
                        rebuilt.RemoveAll(item => brokenIds.Contains(item.Id));
                    }
                }
                else
                {
                    var outputEntries = options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage
                        ? group.Where(e => e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error))
                        : group;
                    rebuilt = outputEntries
                        .Where(e => !string.IsNullOrEmpty(e.TranslatedText) || string.IsNullOrWhiteSpace(e.OriginalText))
                        .Select(e => new StringsEntry
                        {
                            Id = e.StringId,
                            Text = e.Status is TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error ||
                                !e.QualityValidated || string.IsNullOrEmpty(e.TranslatedText) ||
                                !TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText)
                                ? e.OriginalText
                                : KeepEdges(e.OriginalText, e.TranslatedText)
                        })
                        .ToList();
                }

                generatedFiles[targetRelPath] = StringsFileCodec.Write(rebuilt, kind, encoding);
            });

            var interfaceGroups = workspace.Entries
                .Where(e => e.SourceKind == TextSourceKind.InterfaceText && !string.IsNullOrEmpty(e.StringsFilePathInOutput))
                .GroupBy(e => e.StringsFilePathInOutput, StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var group in interfaceGroups)
            {
                if (!workspace.OriginalStringsFileBytes.TryGetValue(group.Key, out byte[]? originalBytes))
                    throw new InvalidDataException($"Interface Translate kaynağı korunmamış: {group.Key}");
                if (MenuJsonCodec.IsMenuJson(group.Key))
                {
                    var texts = group
                        .Where(e => e.QualityValidated && e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error) &&
                            TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText))
                        .ToDictionary(e => checked((int)e.StringId), e => KeepEdges(e.OriginalText, e.TranslatedText));
                    byte[] menu = MenuJsonCodec.Write(originalBytes, group.Key, texts);
                    if (menu.AsSpan().SequenceEqual(originalBytes)) continue;
                    generatedFiles[group.Key] = menu;
                    if (group.Key.Contains("SKSEMenuFramework", StringComparison.OrdinalIgnoreCase) &&
                        workspace.OriginalStringsFileBytes.TryGetValue(MenuJsonCodec.MenuFrameworkIni, out byte[]? ini))
                        generatedFiles[MenuJsonCodec.MenuFrameworkIni] = MenuJsonCodec.EnableTurkishGlyphs(ini);
                    continue;
                }
                if (CreditsTextCodec.IsCreditsPath(group.Key))
                {
                    // Krediler: yalnızca görev başlıkları; dil stratejisinden bağımsız aynı adla (credits.txt) yazılır.
                    var headings = group
                        .Where(e => e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error) &&
                            TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText))
                        .ToDictionary(e => checked((int)e.StringId), e => e.TranslatedText);
                    if (headings.Count > 0)
                        generatedFiles[group.Key] = CreditsTextCodec.Write(originalBytes, headings);
                    continue;
                }
                if (group.Key.Equals(GamebryoUiText.OblivionStringsXml, StringComparison.OrdinalIgnoreCase))
                {
                    var xmlLines = group.Where(e => e.QualityValidated && !string.IsNullOrWhiteSpace(e.TranslatedText))
                        .ToDictionary(e => checked((int)e.StringId), e => e.TranslatedText);
                    generatedFiles[group.Key] = GamebryoUiText.WriteStringsXml(originalBytes, xmlLines, encoding);
                    continue;
                }
                InterfaceTextDocument document = InterfaceTextCodec.Read(originalBytes);
                var translatedByLine = group
                    .Where(e => e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error) &&
                        TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText))
                    .ToDictionary(e => checked((int)e.StringId), e => e.TranslatedText);
                var excludedLines = options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage
                    ? group.Where(e => e.Status is TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error)
                        .Select(e => checked((int)e.StringId)).ToHashSet()
                    : null;
                if (options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage && translatedByLine.Count == 0)
                    continue;
                string targetPath = group.Key;
                if (options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage)
                    targetPath = Regex.Replace(group.Key, @"_(ENGLISH|en)(?=\.txt$)", "_TURKISH", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                generatedFiles[targetPath] = InterfaceTextCodec.Write(document, translatedByLine, excludedLines);
            }

            // 2. Rebuild non-localized plugins in parallel with binary integrity verification
            var embeddedByPlugin = workspace.Entries
                .Where(e => e.SourceKind == TextSourceKind.EmbeddedSubrecord && e.QualityValidated &&
                    e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error) &&
                    TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText))
                .GroupBy(e => e.PluginFileName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int pluginsRebuilt = 0;
            Parallel.ForEach(embeddedByPlugin, group =>
            {
                var plugin = selectedPlugins.FirstOrDefault(p =>
                    string.Equals(p.FileName, group.Key, StringComparison.OrdinalIgnoreCase));
                if (plugin == null || !File.Exists(plugin.FilePath)) return;

                var map = group.ToDictionary(e => e.UniqueKey, e => e.TranslatedText);
                byte[] modifiedPlugin = PluginRecordCodec.ApplyEmbeddedTranslations(plugin.FilePath, map, encoding, profile.GameType);
                generatedFiles[plugin.FileName] = modifiedPlugin;
                Interlocked.Increment(ref pluginsRebuilt);
            });

            // 2a. Fallout 3 / New Vegas / Oblivion: exe içindeki menü metinleri küçük bir GMST eklentisiyle Türkçeleşir.
            var uiSettings = workspace.Entries.Where(e => e.PluginFileName == GamebryoUiText.PluginName).ToList();
            if (uiSettings.Count > 0)
            {
                // Oyunda önceden bulunan aynı adlı eklentideki (ör. topluluk çevirisi) diğer satırlar korunur.
                var settings = new Dictionary<string, string>(
                    GamebryoUiText.ReadExistingPlugin(Path.Combine(gameInstallPath, "Data"), profile.GameType, encoding), StringComparer.OrdinalIgnoreCase);
                foreach (var e in uiSettings)
                {
                    if (GamebryoUiText.TryGetCurated(e.EditorId, e.OriginalText, out string curated))
                    {
                        if (curated != e.OriginalText) settings[e.EditorId] = curated;
                        else settings.Remove(e.EditorId); // bilerek özgün kalan yazı (S.P.E.C.I.A.L. gibi) eski eklentiden geri gelmesin
                        continue;
                    }
                    if (!e.QualityValidated || string.IsNullOrWhiteSpace(e.TranslatedText) || e.TranslatedText == e.OriginalText) continue;
                    if (settings.ContainsKey(e.EditorId) || !TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText)) continue;
                    settings[e.EditorId] = RestoreEdgeWhitespace(e.OriginalText, e.TranslatedText);
                }
                if (settings.Count > 0)
                {
                    generatedFiles[GamebryoUiText.PluginName] = GamebryoUiText.BuildPlugin(profile.GameType, settings, encoding);
                    Interlocked.Increment(ref pluginsRebuilt);
                }
            }

            // 2b. Rewrite compiled Papyrus scripts (string table only). Scripts are loose files in the isolated mod
            // output and override archived/loose originals; direct installs never carry them.
            int scriptsWritten = 0;
            if (options.InstallMode != InstallMode.DirectInstall)
            {
                foreach (var group in workspace.Entries
                    .Where(e => e.SourceKind == TextSourceKind.PapyrusScript && e.QualityValidated &&
                        e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error))
                    .GroupBy(e => e.StringsFilePathInOutput, StringComparer.OrdinalIgnoreCase))
                {
                    if (!workspace.OriginalScriptBytes.TryGetValue(group.Key, out byte[]? pexBytes))
                        continue;
                    var map = group
                        .Where(e => !string.IsNullOrWhiteSpace(e.TranslatedText) &&
                                    !string.Equals(e.TranslatedText, e.OriginalText, StringComparison.Ordinal) &&
                                    TagProtector.IsEngineSafe(e.OriginalText, e.TranslatedText))
                        .ToDictionary(e => checked((int)e.StringId), e => RestoreEdgeWhitespace(e.OriginalText, e.TranslatedText));
                    if (map.Count == 0)
                        continue;
                    try
                    {
                        generatedFiles[group.Key] = PexFileCodec.ApplyTranslations(PexFileCodec.Read(pexBytes), map, encoding);
                        scriptsWritten++;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException)
                    {
                        // Keep the original script rather than ship a half-translated one.
                    }
                }
            }

            // 3. Patch original fonts_en.swf for Turkish glyphs (ı, İ, ğ, Ğ, ş, Ş)
            SwfPatchReport? fontReport = null;
            if (options.PatchTurkishFontGlyphs && profile.GameType == GameType.SkyrimSE
                && SkyrimVanillaFontBytes(workspace, gameInstallPath) is { } vanillaSwf)
            {
                // Oyunun ORİJİNAL fontları (Futura + kitap/el yazısı) birebir korunur; yalnızca eksik Türkçe harfler
                // (ğ Ğ ı İ ş Ş) fontun kendi vektör çizgileriyle eklenir. Boyut/stil değişmez.
                var (patchedSwf, report) = SwfTurkishFontPatcher.PatchTurkishGlyphs(vanillaSwf, regenerate: true);
                fontReport = report;
                generatedFiles[profile.FontSwfRelativePath] = patchedSwf;
                generatedFiles[@"Interface\fontconfig.txt"] = Encoding.UTF8.GetBytes(SkyrimVanillaFontConfig);

                // Konsolun yazı tipi ayrı dosyada; yamalanmazsa konsola yazılan Türkçe harfler kare kutu çıkar.
                if (BuildSkyrimConsoleFont(gameInstallPath) is { } consoleSwf)
                    generatedFiles[SkyrimConsoleFontPath] = consoleSwf;
            }
            else if (options.PatchTurkishFontGlyphs && profile.GameType == GameType.Fallout4)
            {
                // Fallout 4: yazı tipleri oyunun kendi BA2'sinden okunur, yamalı kopyalar loose dosya olarak yazılır (BA2'ye dokunulmaz).
                IArchiveReader? ifaceBa2 = null;
                try
                {
                    string dataDir = Path.Combine(gameInstallPath, "Data");
                    string ba2Path = Path.Combine(dataDir, "Fallout4 - Interface.ba2");
                    if (File.Exists(ba2Path)) ifaceBa2 = ArchiveFactory.Open(ba2Path);
                    var files = Fallout4FontBuilder.Build(p =>
                    {
                        string loose = Path.Combine(dataDir, p);
                        if (File.Exists(loose)) return File.ReadAllBytes(loose);
                        return ifaceBa2 != null && ifaceBa2.Contains(p) ? ifaceBa2.ReadFile(p) : null;
                    });
                    foreach (var f in files) generatedFiles[f.RelativePath] = f.Bytes;
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    // Font yaması başarısızsa oyun dosyaları olduğu gibi kalır.
                }
                finally { (ifaceBa2 as IDisposable)?.Dispose(); }
            }
            else if (options.PatchTurkishFontGlyphs && workspace.OriginalFontSwfBytes != null)
            {
                var (patchedSwf, report) = SwfTurkishFontPatcher.PatchTurkishGlyphs(workspace.OriginalFontSwfBytes);
                fontReport = report;
                if (report.WasModified)
                {
                    generatedFiles[profile.FontSwfRelativePath] = patchedSwf;
                }
            }

            // 3a. Fallout 4: Türkçe dergi/çizgi roman dokuları (Nexus 33471) — ExtraPacks\Fallout4\Textures varsa loose olarak eklenir.
            // Yalnızca ana oyun çevirisinde (arayüz metni de varsa); salt-mod çalıştırmalarında 250 MB doku taşınmaz.
            if (profile.GameType == GameType.Fallout4 &&
                workspace.Entries.Any(e => e.SourceKind == TextSourceKind.InterfaceText &&
                    !(e.StringsFilePathInOutput ?? string.Empty).StartsWith(@"F4SE\", StringComparison.OrdinalIgnoreCase) &&
                    !(e.StringsFilePathInOutput ?? string.Empty).StartsWith(@"SKSE\", StringComparison.OrdinalIgnoreCase) &&
                    !(e.StringsFilePathInOutput ?? string.Empty).StartsWith(@"Interface\Translations\", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    string packRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        AppIdentity.DataFolder, "ExtraPacks", "Fallout4");
                    string texDir = Path.Combine(packRoot, "Textures");
                    if (Directory.Exists(texDir))
                        foreach (string file in Directory.EnumerateFiles(texDir, "*.dds", SearchOption.AllDirectories))
                            generatedFiles[Path.GetRelativePath(packRoot, file)] = File.ReadAllBytes(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* ek doku paketi okunamazsa yama yine kurulur */ }
            }

            // 3b. Fallout 3 / New Vegas / Oblivion: Gamebryo bitmap fonts get the CP1254 Turkish glyphs (loose override in the mod).
            BitmapFontDeployReport? bitmapFonts = null;
            if (options.PatchTurkishFontGlyphs && BitmapFontDeployer.Applies(profile))
                bitmapFonts = BitmapFontDeployer.Build(profile, gameInstallPath, generatedFiles);

            SubtitleSettings.EnableIfOff(profile.GameType);
            SubtitleSettings.AlignFallout4Backgrounds(profile.GameType);

            var generatedDict = new Dictionary<string, byte[]>(generatedFiles, StringComparer.OrdinalIgnoreCase);

            var result = new DeploymentResult
            {
                Mode = options.InstallMode,
                LanguageStrategy = options.LanguageStrategy,
                FontReport = fontReport,
                BitmapFonts = bitmapFonts,
                StringsFilesWritten = entriesByStringsFile.Count + interfaceGroups.Count,
                PluginsRebuilt = pluginsRebuilt,
                ScriptsWritten = scriptsWritten
            };

            if (options.InstallMode == InstallMode.DirectInstall)
            {
                DeployDirectToGame(profile, gameInstallPath, workspace, generatedDict, options, result, progress);
                return result;
            }

            // Mod Manager (MO2 + Vortex) OR Manual Package Export
            try
            {
                string targetModParent = ResolveExportParent(profile, gameInstallPath, options.OutputDirectory);
                string modName = SanitizeFileName(options.ModName);

                string modRoot = targetModParent;
                // Önceki çıktımız (kaldırma .bat'ı var) ise silinmez; yan klasöre taşınıp yeni çıktı temiz klasöre yazılır.
                if (Directory.Exists(modRoot) && Directory.EnumerateFileSystemEntries(modRoot).Any() &&
                    File.Exists(Path.Combine(modRoot, ModOutputUninstaller.BatName)))
                {
                    string archived = modRoot + "_eski_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    Directory.Move(modRoot, archived);
                }
                if (Directory.Exists(modRoot) && Directory.EnumerateFileSystemEntries(modRoot).Any())
                    throw new IOException($"ModOutput dolu; mevcut çeviriler ve kullanıcı dosyaları korunarak yazma durduruldu. Önce geçerli çıktıyı arşivleyip ModOutput'u boşaltın: {modRoot}");
                string requestedZipPath = Path.Combine(targetModParent, modName + ".zip");
                if (options.CreateZipArchive && File.Exists(requestedZipPath))
                    throw new IOException($"Mod ZIP dosyası zaten var; mevcut dosya korunarak yazma durduruldu: {requestedZipPath}");
                Directory.CreateDirectory(modRoot);
                CleanConflictingLanguageStrings(modRoot, options.LanguageStrategy);
                WriteFilesToTarget(modRoot, generatedDict, progress, "[3] Sistem 3 — Mod klasörü yazılıyor");
                result.OutputFolder = modRoot;
                result.UninstallBatPath = ModOutputUninstaller.Write(modRoot, generatedDict);
                if (options.AddToManager == "MO2" && profile.GameType != Models.GameType.Fallout76)
                    result.InstalledToMo2 = Games.ModManagerLocator.TryInstallIntoMo2(profile, gameInstallPath, modRoot, modName) != null;

                if (options.CreateZipArchive)
                {
                    string zipPath = CreateModPackageZip(targetModParent, modName, generatedDict, profile);
                    result.ZipPath = zipPath;
                    if (options.AddToManager == "Vortex" && Games.ModManagerLocator.UpdateVortexCopies(profile, gameInstallPath, modRoot, modName) > 0)
                        result.InstalledToVortex = true;
                    else if (options.AddToManager == "Vortex")
                        result.InstalledToVortex = Games.ModManagerLocator.TryCopyZipToVortexDownloads(profile, zipPath);

                }

                return result;
            }
            catch (Exception ex) when (options.InstallMode == InstallMode.ModWithAutoFallback)
            {
                throw new InvalidOperationException(
                    "Bağımsız mod çıktısı oluşturulamadı. Güvenlik için doğrudan oyun dosyalarına kurulum yapılmadı; oyun dosyaları değiştirilmedi.", ex);
            }
        }

        /// <summary>Fallout 4 / VR cannot select a custom language, so Turkish must replace the _en files.</summary>
        internal static LanguageDeploymentStrategy EffectiveLanguageStrategy(GameType type, LanguageDeploymentStrategy requested) =>
            type is GameType.Fallout4 or GameType.Fallout4VR ? LanguageDeploymentStrategy.ReplaceEnglishFiles : requested;

        /// <summary>True when the F4SE loader is present (informational; the patch itself never needs F4SE).</summary>
        internal static bool HasF4se(string gameInstallPath) =>
            File.Exists(Path.Combine(gameInstallPath, "f4se_loader.exe"));

        /// <summary>Next-Gen (1.10.980+) and Anniversary (1.11.x) builds; Old-Gen is 1.10.163.</summary>
        internal static bool IsFallout4NextGen(Version v) =>
            v.Major > 1 || (v.Major == 1 && (v.Minor >= 11 || (v.Minor == 10 && v.Build >= 980)));

        private const string SkyrimVanillaFontConfig =
            "fontlib \"Interface\\fonts_console.swf\"\r\nfontlib \"Interface\\fonts_en.swf\"\r\n" +
            "map \"$ConsoleFont\" = \"Consolas\" Normal\r\n" +
            "map \"$StartMenuFont\" = \"Futura Condensed\" Normal\r\n" +
            "map \"$DialogueFont\" = \"Futura CondensedLight\" Normal\r\n" +
            "map \"$EverywhereFont\" = \"Futura CondensedLight\" Normal\r\n" +
            "map \"$EverywhereBoldFont\" = \"Futura Condensed\" Bold\r\n" +
            "map \"$EverywhereMediumFont\" = \"Futura Condensed\" Normal\r\n" +
            "map \"$DragonFont\" = \"Dragon_script\" Normal\r\n" +
            "map \"$SkyrimBooks\" = \"SkyrimBooks_Gaelic\" Normal\r\n" +
            "map \"$HandwrittenFont\" = \"SkyrimBooks_Handwritten_Bold\" Normal\r\n" +
            "map \"$HandwrittenBold\" = \"SkyrimBooks_Handwritten_Bold\" Normal\r\n" +
            "map \"$FalmerFont\" = \"Falmer\" Normal\r\n" +
            "map \"$DwemerFont\" = \"Dwemer\" Normal\r\n" +
            "map \"$DaedricFont\" = \"Daedric\" Normal\r\n" +
            "map \"$MageScriptFont\" = \"Mage Script\" Normal\r\n" +
            "map \"$SkyrimSymbolsFont\" = \"SkyrimSymbols\" Normal\r\n" +
            "map \"$SkyrimBooks_UnreadableFont\" = \"SkyrimBooks_Unreadable\" Normal\r\n" +
            "map \"$CClub_Font\" = \"Futura CondensedLight\" Normal\r\n" +
            "map \"$CClub_Font_Bold\" = \"Futura Condensed\" Bold\r\n" +
            "map \"ControllerButtons\" = \"Controller  Buttons\" Normal\r\n" +
            "map \"ControllerButtonsInverted\" = \"Controller  Buttons inverted\" Normal\r\n";

        private static byte[]? SkyrimVanillaFontBytes(ExtractionWorkspace workspace, string gameInstallPath)
        {
            byte[]? orig = workspace.OriginalFontSwfBytes;
            if (orig != null) return orig;
            try
            {
                string p = Path.Combine(gameInstallPath, "Data", "Interface", "fonts_en.swf");
                return File.Exists(p) ? File.ReadAllBytes(p) : null;
            }
            catch (IOException) { return null; }
        }
        internal const string SkyrimConsoleFontPath = @"Interface\fonts_console.swf";

        /// <summary>Konsol yazı tipinin Türkçe harfli kopyası; gevşek dosya yoksa oyunun BSA'sından okunur (BSA değişmez).</summary>
        internal static byte[]? BuildSkyrimConsoleFont(string gameInstallPath)
        {
            try
            {
                string data = Path.Combine(gameInstallPath, "Data");
                string loose = Path.Combine(data, SkyrimConsoleFontPath);
                byte[]? source = null;
                if (File.Exists(loose))
                    source = File.ReadAllBytes(loose);
                else if (File.Exists(Path.Combine(data, "Skyrim - Interface.bsa")))
                {
                    using var bsa = ArchiveFactory.Open(Path.Combine(data, "Skyrim - Interface.bsa"));
                    if (bsa.Contains(SkyrimConsoleFontPath)) source = bsa.ReadFile(SkyrimConsoleFontPath);
                }
                if (source == null) return null;
                var (patched, report) = SwfTurkishFontPatcher.PatchTurkishGlyphs(source, regenerate: true);
                return report.WasModified ? patched : null;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static bool TryLoadSkyrimReferenceFonts(out byte[] swf, out byte[] config)
        {
            swf = config = Array.Empty<byte>();
            var asm = typeof(PatchInstaller).Assembly;
            using var s1 = asm.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.skyrim_fonts_tr.swf");
            using var s2 = asm.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.skyrim_fontconfig.txt");
            if (s1 == null || s2 == null) return false;
            using var m1 = new MemoryStream(); s1.CopyTo(m1);
            using var m2 = new MemoryStream(); s2.CopyTo(m2);
            swf = m1.ToArray(); config = m2.ToArray();
            return swf.Length > 0 && config.Length > 0;
        }

        private static string ResolveExportParent(GameProfile profile, string gameInstallPath, string? requestedPath)
        {
            string gameRoot = Path.GetFullPath(gameInstallPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string exportParent;
            if (string.IsNullOrWhiteSpace(requestedPath))
            {
                exportParent = Path.Combine(AppContext.BaseDirectory, "ModOutput");
            }
            else
            {
                exportParent = Path.GetFullPath(requestedPath);
            }

            string normalizedParent = Path.GetFullPath(exportParent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (normalizedParent.Equals(gameRoot, StringComparison.OrdinalIgnoreCase) ||
                normalizedParent.StartsWith(gameRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Mod dışa aktarma klasörü oyun klasörünün içinde olamaz. Oyun dosyalarının yanına gereksiz çıktı yazılması engellendi.");
            return normalizedParent;
        }

        private static string SanitizeFileName(string? value)
        {
            string safe = string.Concat((value ?? string.Empty).Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)).Trim().Trim('.', ' ');
            if (string.IsNullOrWhiteSpace(safe) || safe is "." or "..")
                throw new InvalidOperationException("Mod paket adı geçerli bir klasör adı olmalıdır.");
            return safe;
        }

        private static string CreateModPackageZip(
            string targetParentDir,
            string modName,
            Dictionary<string, byte[]> generatedFiles,
            GameProfile profile)
        {
            Directory.CreateDirectory(targetParentDir);
            string zipPath = Path.Combine(targetParentDir, modName + ".zip");
            if (File.Exists(zipPath))
                throw new IOException($"Mod ZIP dosyası zaten var; üzerine yazılmadı: {zipPath}");

            // Build ZIP directly in memory/stream with CompressionLevel.Fastest (standard Data-root + fomod\info.xml for MO2 & Vortex)
            using var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Create);

            foreach (var (relPath, bytes) in generatedFiles)
            {
                string zipEntryName = "Data/" + relPath.Replace('\\', '/').TrimStart('/');
                var entry = archive.CreateEntry(zipEntryName, CompressionLevel.Fastest);
                using var es = entry.Open();
                es.Write(bytes, 0, bytes.Length);
            }

            // Include FOMOD metadata so both MO2 & Vortex show clean Mod Name & Version
            string infoXml =
                $"<fomod>\n" +
                $"  <Name>{SecurityElement.Escape(profile.DisplayName + " — Türkçe Yama (Arvelion Translator)")}</Name>\n" +
                $"  <Author>Arvelion Translator</Author>\n" +
                $"  <Version>1.0.0</Version>\n" +
                $"  <Description>Denetim raporu ekli Türkçe lokalizasyon paketi. MO2 veya Vortex içinden kullanıcı tarafından yüklenip etkinleştirilir.</Description>\n" +
                $"</fomod>\n";
            var infoEntry = archive.CreateEntry("fomod/info.xml", CompressionLevel.Fastest);
            using (var es = infoEntry.Open())
            {
                byte[] xmlBytes = new UTF8Encoding(false).GetBytes(infoXml);
                es.Write(xmlBytes, 0, xmlBytes.Length);
            }

            return zipPath;
        }

        private static void WriteMo2MetaIni(string mo2ModPath, GameProfile profile)
        {
            string metaPath = Path.Combine(mo2ModPath, "meta.ini");
            string content =
                "[General]\r\n" +
                $"modid=0\r\n" +
                $"version=1.0.0\r\n" +
                $"newestVersion=1.0.0\r\n" +
                $"category=\"Translation\"\r\n" +
                $"notes=\"Arvelion Translator tarafindan olusturuldu ({profile.DisplayName})\"\r\n" +
                $"installationFile=\r\n";
            File.WriteAllText(metaPath, content, new UTF8Encoding(false));
        }

        private static void DeployDirectToGame(
            GameProfile profile,
            string gameInstallPath,
            ExtractionWorkspace workspace,
            Dictionary<string, byte[]> generatedFiles,
            TranslationOptions options,
            DeploymentResult result,
            IProgress<TranslationProgressReport>? progress)
        {
            ValidateDirectInstallPayload(generatedFiles.Keys);
            if (!options.CreateBackupBeforeDirectInstall)
                throw new InvalidOperationException("Doğrudan kurulum güvenilir kaynak doğrulamalı yedek gerektirir; yedeksiz kurulum engellendi.");

            string gameVersion = ReadGameVersion(profile, gameInstallPath);
            var verifiedSources = new Dictionary<string, VerifiedLocalizationSource>(workspace.OriginalStringsSources, StringComparer.OrdinalIgnoreCase);
            if (workspace.OriginalFontSwfBytes != null && !string.IsNullOrWhiteSpace(workspace.FontSourceArchive))
            {
                var fi = new FileInfo(workspace.FontSourceArchive);
                bool trustedFontArchive = string.Equals(Path.GetFileName(workspace.FontSourceArchive), profile.FontArchiveName, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFullPath(workspace.FontSourceArchive).StartsWith(
                        Path.GetFullPath(Path.Combine(gameInstallPath, "Data")).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase);
                verifiedSources[profile.FontSwfRelativePath] = new VerifiedLocalizationSource
                {
                    Bytes = workspace.OriginalFontSwfBytes,
                    ArchivePath = workspace.FontSourceArchive,
                    ArchiveEntry = profile.FontSwfRelativePath,
                    Language = "binary",
                    IsTrustedGameArchive = trustedFontArchive,
                    ArchiveLength = fi.Exists ? fi.Length : 0,
                    ArchiveLastWriteUtc = fi.Exists ? fi.LastWriteTimeUtc : DateTime.MinValue
                };
            }

            progress?.Report(new TranslationProgressReport
            {
                Phase = "[3] Sistem 3 — Yedekleme & Save Kaydı",
                Message = "Orijinal İngilizce dosyalar, Türkçe yama ve save'ler yedekleniyor...",
                Completed = 0,
                Total = generatedFiles.Count
            });

            if (options.CreateBackupBeforeDirectInstall)
            {
                result.BackupCreated = BackupManager.CreateBackup(
                    gameInstallPath,
                    profile.DisplayName,
                    generatedFiles.Keys,
                    profile.GameType,
                    gameVersion,
                    verifiedSources);

                if (options.BackupSavesBeforeDirectInstall)
                    BackupManager.BackupUserSaves(gameInstallPath, result.BackupCreated, profile.GameType);

                BackupManager.SaveSystemPatchAndOriginalArchive(
                    profile.GameType,
                    workspace.OriginalStringsFileBytes,
                    workspace.OriginalFontSwfBytes,
                    profile.FontSwfRelativePath,
                    generatedFiles,
                    options.SystemArchiveRoot,
                    gameInstallPath,
                    gameVersion,
                    verifiedSources);
            }

            string dataDir = Path.Combine(gameInstallPath, "Data");
            WriteFilesToTarget(dataDir, generatedFiles, progress, "[3] Sistem 3 — Oyunun Üstüne Kuruluyor");
            if (result.BackupCreated != null)
                BackupManager.RecordInstalledFileHashes(result.BackupCreated, generatedFiles);
            result.UninstallBatPath = WriteUninstallBat(gameInstallPath, result.BackupCreated, generatedFiles.Keys, profile);
            result.OutputFolder = dataDir;
        }

        private static string ReadGameVersion(GameProfile profile, string gameInstallPath)
        {
            foreach (string exe in profile.ExecutableNames)
            {
                string path = Path.Combine(gameInstallPath, exe);
                if (!File.Exists(path)) continue;
                var version = FileVersionInfo.GetVersionInfo(path);
                string value = string.IsNullOrWhiteSpace(version.ProductVersion) ? version.FileVersion ?? string.Empty : version.ProductVersion;
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return "unknown";
        }

        internal static void ValidateDirectInstallPayload(IEnumerable<string> relativePaths)
        {
            if (relativePaths.Any(path => path.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) ||
                                          path.EndsWith(".esp", StringComparison.OrdinalIgnoreCase) ||
                                          path.EndsWith(".esl", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    "Doğrudan kurulum ESM/ESP/ESL dosyalarını değiştiremez. Eklentileri yalıtılmış MO2/Vortex mod çıktısına aktarın; orijinal oyun ve Creations dosyaları korunur.");
            }
        }

        public static string WriteUninstallBat(
            string gameInstallPath,
            BackupManifest? manifest,
            IEnumerable<string> installedRelativeDataPaths,
            GameProfile profile)
        {
            string batPath = Path.Combine(gameInstallPath, "Aether_Yama_Kaldir.bat");
            _ = manifest;
            _ = installedRelativeDataPaths;
            _ = profile;

            // Standalone uninstaller: works without the app. It reads the manifest written by
            // BackupManager and applies the same all-or-nothing, hash-verified restore.
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("echo.");
            sb.AppendLine("echo Turkce yama kaldiriliyor (orijinal dosyalar yedekten geri yuklenecek)...");
            sb.AppendLine("powershell -NoProfile -ExecutionPolicy Bypass -File \"%~dp0Aether_Yama_Kaldir.ps1\"");
            sb.AppendLine("echo.");
            sb.AppendLine("pause");
            File.WriteAllText(batPath, sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(gameInstallPath, UninstallScriptName), UninstallPowerShellScript, new UTF8Encoding(false));
            return batPath;
        }

        public const string UninstallScriptName = "Aether_Yama_Kaldir.ps1";

        // ASCII only (Windows PowerShell 5.1 reads BOM-less files as ANSI).
        internal const string UninstallPowerShellScript = @"$ErrorActionPreference = 'Stop'
$game = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Join-Path $game 'BethesdaTrTranslator_Backups'
try {
  if (-not (Test-Path -LiteralPath $root)) { throw 'Yedek klasoru bulunamadi: hicbir dosya degistirilmedi.' }
  $dir = Get-ChildItem -LiteralPath $root -Directory | Sort-Object Name -Descending |
         Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'backup_manifest.json') } | Select-Object -First 1
  if (-not $dir) { throw 'Yedek manifesti bulunamadi: hicbir dosya degistirilmedi.' }
  $m = Get-Content -LiteralPath (Join-Path $dir.FullName 'backup_manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
  $dataRoot = Join-Path $game 'Data'
  function SafePath($base, $rel) {
    $full = [IO.Path]::GetFullPath((Join-Path $base $rel))
    $b = [IO.Path]::GetFullPath($base).TrimEnd('\') + '\'
    if (-not $full.StartsWith($b, [StringComparison]::OrdinalIgnoreCase)) { throw ('Manifest disi yol reddedildi: ' + $rel) }
    return $full
  }
  function Sha($p) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $fs = [System.IO.File]::OpenRead($p)
    try { return ([BitConverter]::ToString($sha.ComputeHash($fs))).Replace('-', '') } finally { $fs.Dispose(); $sha.Dispose() }
  }
  $ops = @()
  foreach ($rec in $m.Files) {
    $rel = $rec.RelativeDataPath
    $target = SafePath $dataRoot $rel
    $src = $null
    if ($rec.ExistedOriginally) {
      if ($rec.TrustedSourceSha256) {
        $t = SafePath (Join-Path $dir.FullName 'TrustedOriginal\Data') $rel
        if (-not (Test-Path -LiteralPath $t)) { throw ('Guvenilir kaynak yedegi yok: ' + $rel) }
        if ((Sha $t) -ne $rec.TrustedSourceSha256) { throw ('Guvenilir kaynak hash dogrulamasi basarisiz: ' + $rel) }
        $src = $t
      } else {
        $s = SafePath (Join-Path $dir.FullName 'Data') $rel
        if (-not (Test-Path -LiteralPath $s)) { throw ('Orijinal yedek dosyasi eksik: ' + $rel) }
        if ($rec.OriginalSha256 -and (Sha $s) -ne $rec.OriginalSha256) { throw ('Yedek hash dogrulamasi basarisiz: ' + $rel) }
        $src = $s
      }
    }
    $exists = Test-Path -LiteralPath $target
    if ($exists) {
      $h = Sha $target
      if ($src -and $h -eq (Sha $src)) { continue }
      if ($rec.InstalledSha256 -and $h -ne $rec.InstalledSha256) { throw ('Kurulumdan sonra degistirilmis dosya korunuyor: ' + $rel) }
    }
    if ($rec.ExistedOriginally) { $ops += ,@('copy', $target, $src) }
    elseif ($exists) {
      if (-not $rec.InstalledSha256) { throw ('Dosya sahibi dogrulanamiyor, korundu: ' + $rel) }
      $ops += ,@('delete', $target, $null)
    }
  }
  Set-Content -LiteralPath (Join-Path $dir.FullName 'geri_alindi.txt') -Value ([DateTime]::UtcNow.ToString('o'))
  foreach ($o in $ops) {
    if ($o[0] -eq 'delete') { Remove-Item -LiteralPath $o[1] -Force }
    else {
      New-Item -ItemType Directory -Force -Path (Split-Path -Parent $o[1]) | Out-Null
      Copy-Item -LiteralPath $o[2] -Destination $o[1] -Force
    }
  }
  Write-Host ('Tamam: ' + $ops.Count + ' dosya orijinal haline dondu. Savelere dokunulmadi.') -ForegroundColor Green
  exit 0
} catch {
  Write-Host ('HATA: ' + $_.Exception.Message) -ForegroundColor Red
  Write-Host 'Hicbir dosya degistirilmedi.'
  exit 1
}
";

        private static void CleanConflictingLanguageStrings(string modRoot, LanguageDeploymentStrategy strategy)
        {
            string sDir = Path.Combine(modRoot, "Strings");
            if (!Directory.Exists(sDir)) return;
            string removePattern = strategy == LanguageDeploymentStrategy.AddTurkishLanguage ? "*_English.*STRINGS" : "*_Turkish.*STRINGS";
            foreach (string f in Directory.GetFiles(sDir, removePattern))
            {
                try { File.Delete(f); } catch { }
            }
        }

        private static void WriteFilesToTarget(
            string targetRoot,
            Dictionary<string, byte[]> files,
            IProgress<TranslationProgressReport>? progress,
            string phaseName)
        {
            int done = 0;
            object gate = new();
            var createdDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Parallel.ForEach(
                files,
                new ParallelOptions { MaxDegreeOfParallelism = 8 },
                kv =>
                {
                    string fullPath = Path.Combine(targetRoot, kv.Key);
                    string? dir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        lock (gate)
                        {
                            if (createdDirs.Add(dir))
                                Directory.CreateDirectory(dir);
                        }
                    }

                    // Atomic write via staging temp file so existing files are never half-written
                    string tmpPath = fullPath + ".aether_tmp";
                    File.WriteAllBytes(tmpPath, kv.Value);
                    File.Move(tmpPath, fullPath, overwrite: true);
                    int current = Interlocked.Increment(ref done);

                    if (progress != null && (current % 10 == 0 || current == files.Count))
                    {
                        progress.Report(new TranslationProgressReport
                        {
                            Phase = phaseName,
                            Message = $"Yazılıyor: {current}/{files.Count} dosya",
                            Completed = current,
                            Total = files.Count
                        });
                    }
                });
        }
    }
}



