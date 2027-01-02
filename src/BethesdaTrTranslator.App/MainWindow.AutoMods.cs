using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App
{
    public partial class MainWindow
    {
        private DispatcherTimer? _autoModTimer;
        private bool _autoModRunning;
        private Task _autoModTask = Task.CompletedTask;
        private readonly CancellationTokenSource _autoModCts = new();
        private CancellationTokenSource? _backgroundCts; // herhangi bir oyun açılınca iptal edilir

        /// <summary>Hangi oyun olursa olsun, biri açıkken arka plan çevirisi yapılmaz: işlemciyi, belleği ve interneti oyun kullanır.</summary>
        private bool AnyGameRunning() => _guardGames.Any(g => ModAutoTranslator.IsGameRunning(g.Item1));

        // Ayar açıksa: açılışta bir kez, sonra her 10 dakikada bir yeni/güncellenen modları sessizce çevirir.
        private void StartAutoModTimer()
        {
            _autoModTimer?.Stop();
            StartPatchGuard();
            if (!_userSettings.AutoTranslateMods || TargetLanguage != "tr") return;
            if (_autoModTimer == null)
            {
                _autoModTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
                _autoModTimer.Tick += async (_, _) => { if (!_autoModRunning) await (_autoModTask = RunAutoModsAsync()); };
            }
            _autoModTimer.Start();
            if (!_autoModRunning) _autoModTask = RunAutoModsAsync();
        }

        private DispatcherTimer? _guardTimer;
        private Task _guardTask = Task.CompletedTask;
        private List<(GameProfile, string)> _guardGames = new();
        private DateTime _guardGamesUtc;
        private bool _guardDeepDone;
        private bool _voicesDue;

        // Kurulu Türkçe yama oyunda kalır: Vortex, MO2, Quick Configuration ya da Steam dosyaları geri çevirirse Türkçesi yerine konur.
        // Otomatik mod çevirisi ayarından ve internetten bağımsızdır; mod yöneticilerinin açık ya da kurulu olması gerekmez.
        private void StartPatchGuard()
        {
            if (_guardTimer != null) return;
            _guardTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _guardTimer.Tick += (_, _) => { ResumeModsAfterGame(); if (_guardTask.IsCompleted && !_autoModRunning && !GuardMustWait()) _guardTask = RunPatchGuardAsync(); };
            _guardTimer.Start();
            _guardTask = RunPatchGuardAsync();
        }

        private bool GuardMustWait() => _isClosing || _translationJobs.Count > 0;

        private async Task RunPatchGuardAsync()
        {
            try
            {
                if (_guardGames.Count == 0 || DateTime.UtcNow - _guardGamesUtc > TimeSpan.FromMinutes(10))
                {
                    var found = await Task.Run(GameDetector.AutoDetectAll);
                    _guardGames = found.Where(g => g.Found && g.Profile != null).Select(g => (g.Profile!, g.InstallPath)).ToList();
                    if (_currentGame is { Found: true, Profile: { } p } cur && !_guardGames.Any(g => string.Equals(g.Item2.TrimEnd('\\'), cur.InstallPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
                        _guardGames.Add((p, cur.InstallPath));
                    _guardGamesUtc = DateTime.UtcNow;
                    _voicesDue = true;
                    RefreshStoryStatus();
                }
                var games = _guardGames;
                bool deep = !_guardDeepDone;
                var report = await Task.Run(() =>
                {
                    // Önceki açılışta yarıda kesilen çeviri mod dosyalarını İngilizce bıraktıysa Türkçesi hemen geri konur.
                    if (deep) BethesdaTrTranslator.Core.Deployment.ModOriginalSession.Recover(ModBackupRoot);
                    return BethesdaTrTranslator.Core.Deployment.PatchGuard.Sync(games, _appDataRoot, deep,
                        deep ? TimeSpan.Zero : TimeSpan.FromSeconds(20), GuardMustWait);
                });
                if (!GuardMustWait()) _guardDeepDone = true;
                if (report.Restored.Count > 0)
                    AppendLog($"Türkçe yama korundu: {report.Restored.Count} dosya yeniden Türkçeleştirildi ({string.Join(", ", report.Restored.Take(5).Select(Path.GetFileName))}{(report.Restored.Count > 5 ? "…" : "")}).");
                await EnablePluginsAsync(games);
                if (_voicesDue && _voiceTask.IsCompleted && !GuardMustWait()) _voiceTask = RunVoicesAsync(games);
            }
            catch (Exception ex)
            {
                try { AppendLog("Yama koruması bu turda çalışamadı: " + ex.Message); } catch { }
            }
        }

        private readonly HashSet<string> _pluginNotes = new(StringComparer.OrdinalIgnoreCase);

        // Oyunda ya da Vortex'te kapalı kalan eklentiler açılır; ayardan kapatılabilir.
        private async Task EnablePluginsAsync(List<(GameProfile, string)> games)
        {
            foreach (var (profile, path) in games)
            {
                if (!_userSettings.AutoEnablePlugins || GuardMustWait()) return;
                try
                {
                    var r = await Task.Run(() => BethesdaTrTranslator.Core.Deployment.PluginAutoEnabler.Run(profile, path, _appDataRoot));
                    if (r.Enabled.Count > 0) AppendLog($"{profile.DisplayName}: kapalı {r.Enabled.Count} eklenti etkinleştirildi ({string.Join(", ", r.Enabled.Take(6))}{(r.Enabled.Count > 6 ? "…" : "")}).");
                    foreach (var (plugin, missing) in r.Skipped)
                        if (_pluginNotes.Add($"{profile.GameType}|{plugin}|{missing}"))
                            AppendLog($"{profile.DisplayName}: {plugin} açılmadı, " + (missing.Length > 0 ? $"gereken {missing} yok." : "oyunun eklenti sınırı dolu."));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DllNotFoundException)
                {
                    if (_pluginNotes.Add($"{profile.GameType}|{ex.Message}")) AppendLog($"{profile.DisplayName}: eklenti listesi denetlenemedi: {ex.Message}");
                }
            }
        }

        private void BtnLoot_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame == null) return;
            string? err = BethesdaTrTranslator.Core.Games.LootLauncher.Launch(_currentGame.Profile.GameType, _currentGame.InstallPath, autoSort: true);
            if (err != null) MessageBox.Show(err, "LOOT", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ApplyModsSectionVisibility(GameType type)
        {
            ChkIncludeMods.Visibility = BtnStartMods.Visibility = Visibility.Visible;
            if (ModLibraryRow != null) ModLibraryRow.Visibility = Visibility.Visible;
            // Fallout 76 modları yalnız düğmeye basılınca çevrilir; LOOT bu oyunu desteklemez.
            ChkAlsoTranslateMods.Visibility = BtnLoot.Visibility = type == GameType.Fallout76 ? Visibility.Collapsed : Visibility.Visible;
        }

        // Sessiz mod konuşmaları oyunun ve kurulu modların kayıtlarıyla tamamlanır; eklenen dosya sayısını döndürür.
        private async Task<int> CompleteVoicesAsync(GameProfile profile, string installPath, List<string> extra)
        {
            try
            {
                int step = -1;
                var progress = new Progress<(int Done, int Total)>(p =>
                {
                    if (p.Done * 10 / p.Total == step || _isClosing) return;
                    step = p.Done * 10 / p.Total;
                    string text = $"Mod konuşmaları seslendiriliyor: {p.Done:N0} / {p.Total:N0}";
                    AppendLog($"{profile.DisplayName}: {text}");
                    if (!_voiceInstalling) SettingsVoiceStatus.Text = text;
                });
                int voices = await Task.Run(() => BethesdaTrTranslator.Core.Voice.VoiceCompletion.CompleteNew(profile, installPath, extra, _appDataRoot, progress, _autoModCts.Token), _autoModCts.Token);
                if (voices > 0)
                {
                    AppendLog($"{profile.DisplayName}: modların sessiz konuşmalarına {voices} ses eklendi.");
                    ShowSystemNotice(profile.DisplayName + " — mod sesleri", $"Sessiz konuşmalara {voices:N0} ses dosyası eklendi.", false, profile.GameType);
                }
                return voices;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                AppendLog($"{profile.DisplayName}: eksik sesler tamamlanamadı: {ex.Message}");
                return 0;
            }
        }

        private Task _voiceTask = Task.CompletedTask;

        // Sesler internete ve otomatik çeviri ayarına bağlı değildir. Yapay ses üretimi uzun sürebilir; yama korumasını bekletmez.
        private async Task RunVoicesAsync(List<(GameProfile, string)> games)
        {
            _voicesDue = false;
            foreach (var (profile, path) in games)
            {
                if (_isClosing) return;
                try { await CompleteVoicesAsync(profile, path, path == _currentGame?.InstallPath ? _extraModFolders.ToList() : new List<string>()); }
                catch (OperationCanceledException) { return; }
            }
            RefreshVoiceStatus();
        }

        private bool _voiceInstalling;

        private void RefreshVoiceStatus(string? text = null)
        {
            if (_voiceInstalling && text == null) return;
            bool installed = new BethesdaTrTranslator.Core.Voice.VoiceSynthesizer(_appDataRoot).IsInstalled;
            SettingsVoiceButton.Content = installed ? "Yapay sesi kaldır" : "Yapay sesi kur (100 MB)";
            SettingsVoiceStatus.Text = text ?? (installed
                ? "Kurulu. Skyrim modlarında kaydı olmayan konuşmalar arka planda İngilizce seslendirilir."
                : "Skyrim modlarında kaydı olmayan konuşmaları İngilizce seslendirir. Piper ve LibriTTS-R sesi, yapımcılarının GitHub ve Hugging Face sayfalarından indirilir.");
        }

        private void RefreshStoryStatus(string? text = null)
        {
            var skyrim = _guardGames.FirstOrDefault(g => g.Item1.GameType == GameType.SkyrimSE);
            bool installed = skyrim.Item2 != null && File.Exists(BethesdaTrTranslator.Core.Voice.StoryMod.PathIn(skyrim.Item2));
            SettingsStoryButton.Content = installed ? "Skyrim: ek hikâyeyi kaldır" : "Skyrim: ek hikâyeyi kur";
            SettingsStoryStatus.Text = text ?? (installed
                ? "Kurulu. Herhangi bir hancıya \"Bana yol üstünde duyulmayan bir hikâye anlat.\" de."
                : "Hancılara \"Fener Bekçisi\" adlı kısa bir hikâye ekler: seçenekli Türkçe konuşma; yapay ses kuruluysa İngilizce seslendirilir.");
        }

        private void SettingsStoryButton_Click(object sender, RoutedEventArgs e)
        {
            var (profile, path) = _guardGames.FirstOrDefault(g => g.Item1.GameType == GameType.SkyrimSE);
            if (path == null) { RefreshStoryStatus("Skyrim bulunamadı ya da oyunlar hâlâ aranıyor; birazdan yeniden dene."); return; }
            if (ModAutoTranslator.IsGameRunning(profile)) { RefreshStoryStatus("Skyrim açık. Oyunu kapatıp yeniden dene."); return; }
            try
            {
                if (File.Exists(BethesdaTrTranslator.Core.Voice.StoryMod.PathIn(path))) BethesdaTrTranslator.Core.Voice.StoryMod.Uninstall(path);
                else { BethesdaTrTranslator.Core.Voice.StoryMod.Install(path); _voicesDue = true; }
                RefreshStoryStatus();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { RefreshStoryStatus("Tamamlanamadı: " + ex.Message); }
        }

        private async void SettingsVoiceButton_Click(object sender, RoutedEventArgs e)
        {
            if (_voiceInstalling) return;
            var synthesizer = new BethesdaTrTranslator.Core.Voice.VoiceSynthesizer(_appDataRoot);
            if (synthesizer.IsInstalled && !_voiceTask.IsCompleted) { RefreshVoiceStatus("Sesler şu an hazırlanıyor; bitince kaldırabilirsin."); return; }
            if (synthesizer.IsInstalled && _guardGames.Any(g => ModAutoTranslator.IsGameRunning(g.Item1))) { RefreshVoiceStatus("Oyun açık. Oyunu kapatıp yeniden dene."); return; }
            _voiceInstalling = true;
            SettingsVoiceButton.IsEnabled = false;
            string? result = null;
            try
            {
                if (synthesizer.IsInstalled)
                {
                    SettingsVoiceStatus.Text = "Kaldırılıyor…";
                    int removed = await Task.Run(() => synthesizer.Uninstall(_appDataRoot));
                    result = $"Yapay ses kaldırıldı; modlara eklenen {removed} ses dosyası silindi.";
                }
                else
                {
                    var progress = new Progress<string>(t => { if (_voiceInstalling) SettingsVoiceStatus.Text = t; });
                    await Task.Run(() => synthesizer.InstallAsync(progress, _autoModCts.Token));
                }
                _voicesDue = true;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Net.Http.HttpRequestException or OperationCanceledException)
            {
                result = "Tamamlanamadı: " + ex.Message;
            }
            finally
            {
                _voiceInstalling = false;
                SettingsVoiceButton.IsEnabled = true;
                RefreshVoiceStatus(result);
            }
        }

        private readonly HashSet<GameType> _runningGames = new();
        private readonly HashSet<GameType> _modsWhenClosed = new();

        // Oyun açıkken mod dosyasına yazılmaz. Oyun kapanınca bekleyen mod işi 10 dakikalık turu beklemeden başlar.
        private void ResumeModsAfterGame()
        {
            bool closed = false;
            foreach (var (profile, _) in _guardGames)
            {
                if (ModAutoTranslator.IsGameRunning(profile)) { _runningGames.Add(profile.GameType); continue; }
                if (!_runningGames.Remove(profile.GameType)) continue;
                closed = _voicesDue = true;
                if (_modsWhenClosed.Remove(profile.GameType) && _currentGame?.Profile?.GameType == profile.GameType)
                {
                    BtnStartTranslation_Click(BtnStartMods, new RoutedEventArgs());
                    return;
                }
            }
            if (closed && !_autoModRunning) _autoModTask = RunAutoModsAsync();
        }

        private async Task RunAutoModsAsync()
        {
            if (_autoModRunning || !_userSettings.AutoTranslateMods || _isClosing) return;
            if (_runningGame != null || await Task.Run(AnyGameRunning) || _autoModRunning) return; // oyun kapanınca ResumeModsAfterGame başlatır
            _autoModRunning = true;
            using var background = CancellationTokenSource.CreateLinkedTokenSource(_autoModCts.Token);
            _backgroundCts = background;
            var stop = background.Token;
            var prio = System.Diagnostics.Process.GetCurrentProcess().PriorityClass;
            try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch (Exception) { }
            try
            {
                await _guardTask; // önce kurulu Türkçe dosyalar yerine konur, sonra yeni modlara bakılır
                if (!await _onlineTranslator.CheckInternetAsync()) return;
                var games = await Task.Run(GameDetector.AutoDetectAll);
                int engineIndex = EngineCombo.SelectedIndex;
                int qualityIndex = QualityProfileCombo.SelectedIndex;
                bool useFallback = ChkEngineFallback.IsChecked == true;
                var extra = _extraModFolders?.ToList() ?? new List<string>();
                string? currentPath = _currentGame?.InstallPath;

                // Mod resimleri çeviriden ÖNCE (hızlıca) indirilir; kaldırılmış modların resimleri silinir.
                foreach (var g in games)
                {
                    var pr = g.Profile;
                    stop.ThrowIfCancellationRequested();
                    if (!g.Found || pr == null || pr.GameType == GameType.Fallout76) continue;
                    try
                    {
                        bool cur = string.Equals(currentPath, g.InstallPath, StringComparison.OrdinalIgnoreCase);
                        var ids = await Task.Run(() => ModManagerLocator.Discover(pr, g.InstallPath, cur ? extra : new List<string>(), includeDisabled: true)
                            .Concat(ModManagerLocator.DiscoverDataMods(pr, g.InstallPath))
                            .AsParallel().Select(m => ModLibraryWindow.ComputeItem(m, pr.GameType).Meta.NexusId)
                            .Where(n => n > 0).Distinct().ToList());
                        await NexusImageCache.SyncAsync(NexusBrowserWindow.DomainFor(pr.DisplayName), ids, ids, allowBrowser: false);
                    }
                    catch (Exception) { }
                }
                foreach (var game in games)
                {
                    if (_isClosing) return;
                    stop.ThrowIfCancellationRequested();
                    var profile = game.Profile;
                    if (!game.Found || profile == null || !ModAutoTranslator.IsSupported(profile.GameType)) continue;
                    if (!profile.IsFullTranslationSupported) continue;
                    // Elle başlatılmış bir çeviri varsa karışmayalım.
                    if (_translationJobs.Count > 0) return;

                    GameFamily family = GameCatalog.GetFamily(profile.GameType);
                    var glossary = CloneGlossary(_glossary, family);
                    string identity = GetWorkspaceIdentity(game);
                    if (!_cacheDatabases.TryGetValue(identity, out var cache))
                    {
                        cache = CreateCacheDb(Path.Combine(identity, "translation_cache.db"));
                        _cacheDatabases[identity] = cache;
                    }
                    var quality = (TranslationQualityProfile)Math.Clamp(qualityIndex, 0, 4);
                    var engine = engineIndex switch
                    {
                        1 => TranslationEngineMode.DeepLAndHybrid,
                        2 => TranslationEngineMode.BingOnly,
                        3 => TranslationEngineMode.GoogleOnly,
                        4 => TranslationEngineMode.LingvaAndMyMemory,
                        5 => TranslationEngineMode.DeepLOnly,
                        6 => TranslationEngineMode.GoogleCloudOnly,
                        7 => TranslationEngineMode.AzureTranslatorOnly,
                        _ => TranslationEngineMode.AutoMultiEngine
                    };
                    bool isCurrent = string.Equals(currentPath, game.InstallPath, StringComparison.OrdinalIgnoreCase);

                    string narration = BethesdaTrTranslator.Core.Deployment.WorkspaceTranslationPreferencesStore
                        .Load(profile.GameType, game.InstallPath, _appDataRoot).CharacterProfile;
                    Task<string?> Translate(IReadOnlyList<DiscoveredPlugin> plugins, string outFolder, CancellationToken ct)
                    {
                        var options = new TranslationOptions
                        {
                            InstallMode = InstallMode.ModManager,
                            LanguageStrategy = LanguageDeploymentStrategy.ReplaceEnglishFiles,
                            EngineMode = engine,
                            TargetGameFamily = family,
                            CharacterProfile = narration,
                            ApplicationLanguageCode = _userSettings.ApplicationLanguageCode,
                            TargetLanguageCode = _userSettings.TargetLanguageCode,
                            DeepLApiKey = _userSettings.DeepLApiKey,
                            GoogleCloudApiKey = _userSettings.GoogleCloudApiKey,
                            AzureTranslatorApiKey = _userSettings.AzureTranslatorApiKey,
                            AzureTranslatorRegion = _userSettings.AzureTranslatorRegion,
                            QualityProfile = quality,
                            AllowAutomaticFallback = useFallback,
                            OutputDirectory = outFolder,
                            AddToManager = string.Empty,
                            ModName = GetModNameForProfile(profile.GameType),
                            CreateZipArchive = false,
                            PatchTurkishFontGlyphs = false,
                            UseInstalledGameTexts = true,
                            SkipSkyrimDragonLanguage = family == GameFamily.Skyrim,
                            CreateBackupBeforeDirectInstall = true,
                            BackupSavesBeforeDirectInstall = false,
                            ForceUtf8 = false,
                            ChunkCount = 4,
                            MaxConcurrency = 4
                        };
                        return Task.Run(async () =>
                        {
                            var pipeline = new TranslationPipeline(glossary, cache, _onlineTranslator);
                            var result = await pipeline.RunAsync(profile, game.InstallPath, plugins.ToList(), options,
                                new Progress<TranslationProgressReport>(_ => { }), ct);
                            return (string?)result.Deployment.OutputFolder;
                        }, ct);
                    }

                    // Kurulu ana oyun metinleri: programa eklenen düzeltmeler (atlanan satır, kutucuk) yeniden çeviri beklemeden oyuna ulaşır.
                    try
                    {
                        if (InstalledTableRefresher.IsNeeded(profile, game.InstallPath, _appDataRoot))
                        {
                            string scope = TranslationContextProfile.CacheScope(new TranslationOptions
                            {
                                TargetGameFamily = family, ApplicationLanguageCode = _userSettings.ApplicationLanguageCode, TargetLanguageCode = _userSettings.TargetLanguageCode
                            });
                            var fix = await Task.Run(() => InstalledTableRefresher.RunAsync(profile, game.InstallPath, glossary, cache, _onlineTranslator,
                                scope, _appDataRoot, write: true, stop), stop);
                            if (fix.Finished) AppendLog($"{profile.DisplayName}: kurulu oyun metinlerinde {fix.Lines} satır düzeltildi ({fix.Files} dosya).");
                        }
                        if (InstalledPluginTextFixer.IsNeeded(profile, game.InstallPath, _appDataRoot))
                        {
                            var fix = await Task.Run(() => InstalledPluginTextFixer.Run(profile, game.InstallPath, _appDataRoot, write: true, stop), stop);
                            if (fix.Finished && fix.Lines > 0) AppendLog($"{profile.DisplayName}: kurulu oyun metinlerinde {fix.Lines} satır düzeltildi ({fix.Files} dosya).");
                        }
                        if (GamebryoMenuLocalizer.IsNeeded(profile, game.InstallPath, _appDataRoot))
                        {
                            var fix = await Task.Run(() => GamebryoMenuLocalizer.Run(profile, game.InstallPath, _appDataRoot), stop);
                            if (fix.Finished && fix.Files > 0) AppendLog($"{profile.DisplayName}: {fix.Files} menü/resim dosyası Türkçeleştirildi.");
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        AppendLog($"{profile.DisplayName}: kurulu metinler düzeltilemedi: {ex.Message}");
                    }

                    var report = await ModAutoTranslator.RunAsync(profile, game.InstallPath, Translate, null, stop,
                        isAllowed: path => ModSelectionStore.Allows(path, null),
                        appDataRoot: _appDataRoot,
                        extraModFolders: isCurrent ? extra : null,
                        narration: narration);


                    // Yarım kalmış satırlar tamamlanır, oyunu çökertecek eksik modlar adıyla yazılır.
                    try
                    {
                        var done = await Task.Run(() => LeftoverFixer.CompleteIfChanged(profile, game.InstallPath, isCurrent ? extra : null, _appDataRoot, stop), stop);
                        if (done is { Lines: > 0 }) AppendLog($"{profile.DisplayName}: yarım kalmış {done.Lines} satır tamamlandı ({done.Files} dosya, yedekli).");
                        if (!ModAutoTranslator.IsGameRunning(profile))
                            foreach (string mod in await Task.Run(() => ModLanguageFiles.Apply(game.InstallPath), stop)) AppendLog($"{profile.DisplayName}: {mod} modunun kendi menüsü ve raporu Türkçe yapıldı.");
                        if (done != null && BethesdaTrTranslator.Core.Performance.ConflictScanner.Supports(profile.GameType))
                            foreach (var p in (await Task.Run(() => BethesdaTrTranslator.Core.Performance.ConflictScanner.Scan(profile.GameType, game.InstallPath), stop)).Where(p => p.Title.EndsWith("yok ya da kapalı")))
                                if (_pluginNotes.Add($"{profile.GameType}|{p.Title}")) AppendLog($"{profile.DisplayName}: eksik mod var. {p.Title}. Gereken modu kur ya da bu eklentiyi kapat.");
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { AppendLog($"{profile.DisplayName}: yarım satırlar tamamlanamadı: {ex.Message}"); }

                    if (report.Translated > 0 || report.GameUpdated)
                    {
                        string msg = report.Translated > 0
                            ? $"{profile.DisplayName}: {report.Translated} mod otomatik Türkçeleştirildi."
                            : $"{profile.DisplayName} güncellenmiş; yamayı yeniden kurmanız önerilir.";
                        try { AppendLog(msg); } catch { } // yalnızca günlüğe; kullanıcıya bildirim gösterilmez
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                try { AppendLog("Otomatik mod çevirisi atlandı: " + ex.Message); } catch { }
            }
            finally { _backgroundCts = null; _autoModRunning = false; try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = prio; } catch (Exception) { } }
        }
    }
}
