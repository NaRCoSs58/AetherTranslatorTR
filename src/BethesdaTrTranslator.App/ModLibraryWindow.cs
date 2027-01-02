using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BethesdaTrTranslator.Core.Games;

namespace BethesdaTrTranslator.App;

/// <summary>
/// "Mod Kütüphanesi": Vortex / MO2 ile kurulu modları kart kart (görsel, ad, sürüm, açıklama, güncelleme durumu) gösterir.
/// Resim ve özetler önceden hazırlanır; eksikler Nexus'un herkese açık bilgisinden kendiliğinden tamamlanır.
/// </summary>
public sealed partial class ModLibraryWindow : Window
{
    private sealed record Card(ManagedMod Mod, ModMetadata Meta, long Size, ModTranslationDecision Decision, string Title, string Original, string Summary, BitmapImage? Picture, RemovedMod? Gone = null);

    // Oyun başına son hazır kartlar: pencere bunlarla anında açılır, tarama arkada tazelenir.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<Card>> Ready = new();

    /// <summary>Türkçe özeti hazır olmayan modların açıklamasını çeviren motor (ana pencere verir).</summary>
    public static Func<IReadOnlyList<string>, Task<List<string>>>? Translate { get; set; }

    private readonly Func<List<ManagedMod>> _loader;
    private readonly Action _addFolder;
    private readonly string _gameName;
    // Her zaman 3 sütun: pencere tam ekran da olsa küçük de olsa aynı düzen (kartlar genişliğe yayılır).
    private readonly System.Windows.Controls.Primitives.UniformGrid _cards = new() { Margin = new Thickness(10), Columns = 3 };
    private readonly TextBlock _summary = new() { Foreground = Brush("#BAC4D2"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _notice = new() { Foreground = Brush("#FCD34D"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 0, 18, 6), Visibility = Visibility.Collapsed };
    private readonly BethesdaTrTranslator.Core.Models.GameType? _gameType;
    private readonly Func<List<MissingMod>>? _findMissing;
    private List<Card> _shown = new();
    private int _generation;

    public ModLibraryWindow(string gameName, Func<List<ManagedMod>> loader, Action addFolder, BethesdaTrTranslator.Core.Models.GameType? gameType = null, Func<List<MissingMod>>? findMissing = null)
    {
        _findMissing = findMissing;
        _gameType = gameType;
        _gameName = gameName;
        _loader = loader;
        _addFolder = addFolder;
        Title = $"Mod Kütüphanesi — {gameName}";
        Width = 1300; Height = 800; MinWidth = 1000; MinHeight = 420;
        Background = Brush("#0E1015");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new DockPanel();
        var bar = new DockPanel { Margin = new Thickness(14, 10, 14, 6) };
        DockPanel.SetDock(bar, Dock.Top);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);
        buttons.Children.Add(MakeButton("Nexus'ta gözat", (_, _) => new NexusBrowserWindow(_gameName) { Owner = this }.Show()));
        var modeBox = new ComboBox { Margin = new Thickness(8, 0, 0, 0), MinWidth = 170, VerticalContentAlignment = VerticalAlignment.Center };
        modeBox.Items.Add("Otomatik (hepsi çevrilir)"); modeBox.Items.Add("Manuel (işaretlediklerim)");
        modeBox.SelectedIndex = ModSelectionStore.Manual ? 1 : 0;
        modeBox.SelectionChanged += (_, _) => ModSelectionStore.Manual = modeBox.SelectedIndex == 1;
        buttons.Children.Add(modeBox);
        buttons.Children.Add(MakeButton("Yenile", (_, _) => _ = RefreshAsync()));
        buttons.Children.Add(MakeButton("Mod klasörü ekle...", (_, _) => { _addFolder(); _ = RefreshAsync(); }));
        if (gameType is { } scanGame && BethesdaTrTranslator.Core.Performance.ConflictScanner.Supports(scanGame))
            buttons.Children.Add(MakeButton("Çakışmaları tara", (sender, e) => _ = ShowConflictsAsync((Button)sender)));
        if (gameType is { } textGame && textGame is not (BethesdaTrTranslator.Core.Models.GameType.Fallout76 or BethesdaTrTranslator.Core.Models.GameType.OblivionRemastered))
        {
            buttons.Children.Add(MakeButton("İngilizce kalanları bul", (sender, e) => _ = FindEnglishAsync((Button)sender)));
            buttons.Children.Add(MakeButton("LOOT ile sırala", (_, _) => RunLoot()));
        buttons.Children.Add(MakeButton("Rusça mod çevirisi", (sender, e) => _ = TranslateModsAsync((Button)sender, BethesdaTrTranslator.Core.Translation.ModLanguagePack.Russian)));
        }
        AddCategoryControls(buttons);
        bar.Children.Add(buttons);
        bar.Children.Add(_summary);
        root.Children.Add(bar);
        DockPanel.SetDock(_notice, Dock.Top);
        root.Children.Add(_notice);

        root.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _cards
        });
        Content = root;
        Loaded += async (_, _) => { PageTransition.SlideIn(root); await RefreshAsync(); };
        Closed += (_, _) => { _generation++; NexusImageCache.Shutdown(); };
    }

    /// <summary>Kartları ve resimleri pencere açılmadan arkada hazırlar; eksik resim ve özetleri de indirir.</summary>
    public static async Task WarmAsync(string gameName, Func<List<ManagedMod>> loader, BethesdaTrTranslator.Core.Models.GameType? gameType)
    {
        try
        {
            var cards = await Task.Run(() => Load(gameName, loader, gameType));
            Ready[gameName] = cards;
            if (await FillFromNexusAsync(gameName, cards, allowBrowser: false))
                Ready[gameName] = await Task.Run(() => cards.AsParallel().AsOrdered().Select(c => Complete(gameName, c)).ToList());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException) { }
    }

    private static List<Card> Load(string gameName, Func<List<ManagedMod>> loader, BethesdaTrTranslator.Core.Models.GameType? gameType) => loader()
        // Programın kendi menü eklentisi ve oyunun resmî doku paketi mod değildir.
        .Where(m => !Path.GetFileName(m.PluginPath).Equals(BethesdaTrTranslator.Core.Formats.GamebryoUiText.PluginName, StringComparison.OrdinalIgnoreCase)
                 && !Path.GetFileName(m.PluginPath).StartsWith("DLCUltraHighResolution", StringComparison.OrdinalIgnoreCase))
        .AsParallel().WithDegreeOfParallelism(Math.Max(2, Environment.ProcessorCount - 1))
        .Select(m => { var (mod, meta, size, decision) = ComputeItem(m, gameType); return Complete(gameName, new Card(mod, meta, size, decision, "", "", "", null)); })
        .ToList() is var installed ? installed.Concat(RemovedModStore.For(gameName)
            .Where(r => !installed.Any(c => c.Mod.Directory.Equals(r.Directory, StringComparison.OrdinalIgnoreCase)))
            .Select(r => Complete(gameName, new Card(new ManagedMod { Manager = r.Manager, Name = r.Name, Directory = r.Directory, ModListPath = r.ModListPath, Enabled = false },
                new ModMetadata { Name = r.Title, NexusId = r.NexusId }, 0, new ModTranslationDecision { Verdict = "KALDIRILDI", Reason = "Mod kaldırılmış." }, "", "", "", null, r))))
        .OrderBy(c => c.Gone != null)
        .ThenByDescending(c => c.Mod.HasUpdate)
        .ThenByDescending(c => c.Decision.ShouldTranslate)
        .ThenBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase)
        .ToList() : new();

    /// <summary>Diskte hazır olan ad, özet ve resmi karta koyar (ağ kullanmaz).</summary>
    private static Card Complete(string gameName, Card c)
    {
        string site = NexusBrowserWindow.DomainFor(gameName);
        string own = ModCardTexts.Shorten(c.Meta.ShortDescription.Length > 0 ? c.Meta.ShortDescription : c.Meta.Description ?? string.Empty);
        if (!ModCardTexts.TryGet(site, c.Meta.NexusId, c.Meta.Name, out string title, out string summary))
        {
            title = ModCardTexts.CleanName(c.Meta.Name);
            summary = NexusImageCache.TurkishSummary(site, c.Meta.NexusId, c.Meta.Name);
            if (summary.Length == 0) summary = own;
        }
        var picture = c.Picture;
        foreach (string? src in new[] { c.Meta.ImagePath, c.Meta.NexusId > 0 ? NexusImageCache.Cached(site, c.Meta.NexusId) : NexusImageCache.CachedUrl(c.Meta.PictureUrl) ?? NexusImageCache.CachedName(site, c.Meta.Name) })
            if (picture == null && !string.IsNullOrEmpty(src)) picture = LoadFrozen(src);
        AutoClasses.GetOrAdd(c.Mod.SelectionKey, _ => Detect(c));
        return c with { Title = title, Original = title.Equals(c.Meta.Name, StringComparison.OrdinalIgnoreCase) ? string.Empty : c.Meta.Name, Summary = summary, Picture = picture };
    }

    /// <summary>Eksik resimleri ve özetleri tamamlar; bir şey değiştiyse true.</summary>
    private static async Task<bool> FillFromNexusAsync(string gameName, List<Card> cards, bool allowBrowser)
    {
        string site = NexusBrowserWindow.DomainFor(gameName);
        bool NoText(Card c) => !ModCardTexts.TryGet(site, c.Meta.NexusId, c.Meta.Name, out _, out _) && NexusImageCache.TurkishSummary(site, c.Meta.NexusId, c.Meta.Name).Length == 0;
        var needPicture = cards.Where(c => c.Picture == null).ToList();
        var needText = cards.Where(NoText).ToList();
        if (needPicture.Count == 0 && needText.Count == 0) return false;
        await Task.WhenAll(needPicture.Where(c => c.Meta.PictureUrl.Length > 0).Select(c => NexusImageCache.DownloadUrlAsync(site, c.Meta.NexusId, c.Meta.PictureUrl)));
        bool named = (await Task.WhenAll(needPicture.Where(c => c.Meta.NexusId == 0 && c.Meta.PictureUrl.Length == 0).Select(c => NexusImageCache.FindByNameAsync(site, c.Meta.Name)))).Any(f => f);
        var ids = needPicture.Concat(needText).Select(c => c.Meta.NexusId).Where(i => i > 0).Distinct().ToList();
        await NexusImageCache.SyncAsync(site, cards.Select(c => c.Meta.NexusId).Where(i => i > 0).Distinct().ToList(), ids, allowBrowser);
        bool changed = named || needPicture.Any(c => c.Meta.NexusId > 0 ? NexusImageCache.Cached(site, c.Meta.NexusId) != null : NexusImageCache.CachedUrl(c.Meta.PictureUrl) != null);
        if (Translate is { } translate)
            foreach (var chunk in needText.Chunk(20))
            {
                var source = chunk.Select(c => (Card: c, Text: ModCardTexts.Shorten(NexusImageCache.EnglishSummary(site, c.Meta.NexusId, c.Meta.Name) is { Length: > 0 } s ? s
                    : c.Meta.ShortDescription.Length > 0 ? c.Meta.ShortDescription : c.Meta.Description ?? string.Empty))).Where(x => x.Text.Length > 3).ToList();
                if (source.Count == 0) continue;
                List<string> turkish;
                try { turkish = await translate(source.Select(x => x.Text).ToList()); }
                catch (Exception) { break; } // ağ yok: sonraki açılışta yeniden denenir
                for (int i = 0; i < source.Count && i < turkish.Count; i++)
                    if (!string.IsNullOrWhiteSpace(turkish[i]) && (turkish[i] != source[i].Text || BethesdaTrTranslator.Core.Translation.TurkishTextHeuristics.LooksTurkish(turkish[i])))
                    { NexusImageCache.SaveTurkishSummary(site, source[i].Card.Meta.NexusId, source[i].Card.Meta.Name, turkish[i].Trim()); changed = true; }
            }
        return changed;
    }

    private async Task RefreshAsync()
    {
        int gen = ++_generation;
        var gameType = _gameType;
        _translatedNames = await Task.Run(() => LoadTranslatedNames(gameType));
        if (gen != _generation) return;
        if (_shown.Count == 0 && Ready.TryGetValue(_gameName, out var ready)) await ShowAsync(ready, gen);
        else if (_shown.Count == 0) _summary.Text = "Modlar taranıyor...";
        List<Card> cards;
        try { cards = await Task.Run(() => Load(_gameName, _loader, gameType)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException)
        {
            _summary.Text = "Modlar okunamadı: " + ex.Message;
            return;
        }
        if (gen != _generation) return;
        Ready[_gameName] = cards;
        await ShowAsync(cards, gen);
        _ = CheckMissingAsync(gen);
        // Resmi ya da özeti gelmeyen (ağ yok) modlar pencere açıkken birkaç kez yeniden denenir.
        for (int i = 0; i < 6 && gen == _generation; i++)
        {
            bool changed = false;
            try { changed = await FillFromNexusAsync(_gameName, cards, allowBrowser: i > 0); } catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
            if (gen != _generation) return;
            if (changed)
            {
                var current = cards;
                cards = await Task.Run(() => current.AsParallel().AsOrdered().Select(c => Complete(_gameName, c)).ToList());
                if (gen != _generation) return;
                Ready[_gameName] = cards;
                await ShowAsync(cards, gen);
            }
            if (i == 0) continue; // hızlı yol bitti; kalan varsa hemen yedek yol
            if (cards.All(c => c.Picture != null || c.Meta.NexusId == 0 || NexusImageCache.HasNoPicture(NexusBrowserWindow.DomainFor(_gameName), c.Meta.NexusId))) return;
            await Task.Delay(TimeSpan.FromSeconds(20));
        }
    }

    private static string Look(Card c) => string.Join("|", c.Gone != null, c.Mod.SelectionKey, c.Title, c.Original, c.Summary, c.Mod.Enabled, c.Mod.HasUpdate, c.Mod.LatestVersion, c.Mod.Version, c.Size, c.Decision.Verdict, c.Decision.TextLines, c.Decision.LanguageLabel);

    // Yalnız değişen kart yeniden çizilir: resimler titremez, kaydırma yeri kaybolmaz.
    private async Task ShowAsync(List<Card> cards, int gen)
    {
        int upd = cards.Count(c => c.Mod.HasUpdate), on = cards.Count(c => c.Mod.Enabled);
        int todo = cards.Count(c => c.Decision.ShouldTranslate && c.Mod.Enabled && !c.Meta.PluginFiles.Any(p => _translatedNames.Contains(Path.GetFileName(p))));
        _summary.Text = cards.Count == 0
            ? "Mod bulunamadı. Taşınabilir kurulum için \"Mod klasörü ekle\" kullanın."
            : $"{cards.Count(c => c.Gone == null)} mod • {on} etkin" + (todo > 0 ? $" • {todo} çevrilecek" : string.Empty) + (upd > 0 ? $" • {upd} güncelleme" : string.Empty);
        var before = _shown;
        _shown = cards;
        while (_cards.Children.Count > cards.Count) _cards.Children.RemoveAt(_cards.Children.Count - 1);
        int built = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            if (gen != _generation) { _shown = new(); return; }
            if (i < _cards.Children.Count && i < before.Count && ReferenceEquals(before[i].Picture, cards[i].Picture) && Look(before[i]) == Look(cards[i])) continue;
            var card = BuildCard(cards[i]);
            if (i < _cards.Children.Count) { _cards.Children.RemoveAt(i); _cards.Children.Insert(i, card); }
            else _cards.Children.Add(card);
            if (++built % 24 == 0) await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        }
        FillCategories();
    }

    /// <summary>
    /// Eksik mod denetimi kendiliğinden yapılır: MO2'de kurulu ama kapalı olan gerekli mod açılır. İndirilmesi gereken
    /// bir mod kalırsa yalnız o zaman tek satır uyarı çıkar; tıklanınca Nexus sayfası açılır.
    /// </summary>
    private async Task CheckMissingAsync(int gen)
    {
        if (_findMissing is not { } find) return;
        List<MissingMod> missing;
        try
        {
            missing = await Task.Run(() =>
            {
                var list = find();
                bool open = System.Diagnostics.Process.GetProcessesByName("ModOrganizer").Length > 0;
                return list.Where(m => open || m.State != MissingModState.Disabled || m.DisabledMod is not { ModListPath.Length: > 0 } off || RemovedModStore.IsOffByUser(off) || !Mo2ModState.SetEnabled(off, true, _gameType ?? BethesdaTrTranslator.Core.Models.GameType.SkyrimSE)).ToList();
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        if (gen != _generation) return;
        _notice.Visibility = missing.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _notice.Inlines.Clear();
        if (missing.Count == 0) return;
        _notice.Inlines.Add("Çalışması için gereken modlar: ");
        foreach (var m in missing.Take(6))
        {
            string site = NexusBrowserWindow.DomainFor(_gameName);
            string url = m.NexusId > 0 ? $"https://www.nexusmods.com/{site}/mods/{m.NexusId}?tab=files" : $"https://www.nexusmods.com/games/{site}/mods?keyword={Uri.EscapeDataString(m.SearchText)}";
            var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(m.Title)) { Foreground = Brush("#8FB4FF") };
            link.Click += (_, _) => new NexusBrowserWindow(_gameName, url) { Owner = this }.Show();
            _notice.Inlines.Add(link);
            _notice.Inlines.Add(m.State switch { MissingModState.Disabled => " (kurulu ama kapalı)   ", MissingModState.Downloaded => " (indirilmiş, kurulmamış)   ", _ => "   " });
        }
    }

    // Aynı mod için tarama sonucu bellekte tutulur (klasör/eklenti değişmedikçe); ikinci açılış anında olur.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (ModMetadata Meta, long Size, ModTranslationDecision Decision)> _itemCache = new();

    public static (ManagedMod Mod, ModMetadata Meta, long Size, ModTranslationDecision Decision) ComputeItem(ManagedMod m, BethesdaTrTranslator.Core.Models.GameType? gameType)
    {
        string stamp;
        try
        {
            stamp = m.PluginPath.Length > 0
                ? new FileInfo(m.PluginPath).LastWriteTimeUtc.Ticks + "|" + new FileInfo(m.PluginPath).Length
                : Directory.GetLastWriteTimeUtc(m.Directory).Ticks.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { stamp = string.Empty; }
        string key = gameType + "|" + m.PluginPath + "|" + m.Directory + "|" + stamp;
        if (stamp.Length > 0 && _itemCache.TryGetValue(key, out var hit)) return (m, hit.Meta, hit.Size, hit.Decision);
        var meta = m.PluginPath.Length > 0 ? ModMetadata.ReadLoosePlugin(m.PluginPath) : ModMetadata.Read(m.Directory);
        long size = m.PluginPath.Length > 0 ? new FileInfo(m.PluginPath).Length : DirSize(m.Directory);
        var decision = gameType == BethesdaTrTranslator.Core.Models.GameType.Fallout76 ? OnlineMods.Decide(m.Name, m.Directory) : ModTranslationAdvisor.Decide(meta, null, gameType);
        if (stamp.Length > 0) _itemCache[key] = (meta, size, decision);
        return (m, meta, size, decision);
    }

    private HashSet<string> _translatedNames = new(StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> LoadTranslatedNames(BethesdaTrTranslator.Core.Models.GameType? gt)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (gt == null) return set;
        try
        {
            var ledger = new BethesdaTrTranslator.Core.Automation.ModLedger(BethesdaTrTranslator.Core.Automation.ModLedger.DefaultPathFor(gt.Value));
            ledger.Load();
            foreach (var e in ledger.Data.Mods.Values) set.Add(System.IO.Path.GetFileName(e.PluginPath));
        }
        catch (Exception) { }
        return set;
    }

    private static long DirSize(string dir)
    {
        try { return new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }

    private static string FormatSize(long b) =>
        b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" :
        b >= 1L << 20 ? $"{b / (double)(1L << 20):0} MB" : $"{Math.Max(1, b / 1024)} KB";

    private UIElement BuildCard(Card item)
    {
        var (mod, meta, size, decision, title, original, desc, picture, gone) = item;
        var card = new Border
        {
            Margin = new Thickness(6),
            Background = Brush("#1C1E26"), CornerRadius = new CornerRadius(0),
            BorderBrush = Brush(mod.HasUpdate ? "#F59E0B" : "#2C2F3A"), BorderThickness = new Thickness(1)
        };
        var grid = new Grid { Margin = new Thickness(10) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var img = BuildImage(title, picture, _gameName, meta.Adult == true && BlurAdult);
        grid.Children.Add(img);

        var text = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        Grid.SetRow(text, 1);
        text.Children.Add(new TextBlock
        {
            // Uzun ad iki satıra sığar; daha da uzunsa yazı biraz küçülür.
            Text = title, FontSize = title.Length > 46 ? 13 : 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 42, ToolTip = meta.Name
        });
        if (original.Length > 0) text.Children.Add(Line(original, "#7C8798"));
        string manager = gone != null ? (mod.Manager == "MO2" ? "Mod Organizer 2" : mod.Manager) + " (kaldırıldı)" : mod.Manager switch
        {
            "Vortex" => mod.Enabled ? "Vortex (oyunda etkin)" : "Vortex (oyuna dağıtılmamış / kapalı)",
            "MO2" => mod.Enabled ? "Mod Organizer 2 (etkin)" : "Mod Organizer 2 (kapalı)",
            OnlineMods.Manager => mod.Enabled ? "Quick Configuration (etkin)" : "Quick Configuration (kapalı)",
            "Data" => "Data klasörü (yöneticisiz)",
            _ => mod.Manager
        };
        string version = meta.Version.Length > 0 ? meta.Version : mod.Version;
        string nexus = meta.NexusId > 0 ? $" • Nexus #{meta.NexusId}" : string.Empty;
        text.Children.Add(Line($"Kaynak: {meta.SourceLabel}{nexus}", "#8FB4FF"));
        text.Children.Add(Line($"Kurulum: {manager}" + (gone == null ? $" • {FormatSize(size)}" : string.Empty), "#8FB4FF"));
        if (meta.Author.Length > 0 || version.Length > 0)
            text.Children.Add(Line(string.Join(" • ", new[] { meta.Author.Length > 0 ? $"Yazar: {meta.Author}" : "", version.Length > 0 ? $"Sürüm: {version}" : "" }.Where(x => x.Length > 0)), "#C7D2FE"));
        AddCategoryLines(text, item);
        text.Children.Add(new TextBlock
        {
            Text = desc.Length > 0 ? desc : "Açıklama yok.",
            FontSize = 12.5, Foreground = Brush("#E2E8F0"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 2),
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 52, ToolTip = desc.Length > 0 ? desc : null
        });
        string lines = decision.TextLines > 0 ? $" ({decision.TextLines} satır)" : string.Empty;
        text.Children.Add(Line($"Metin dili: {decision.LanguageLabel}{lines}", decision.Language == ModTextLanguage.Turkish ? "#86EFAC" : "#FCD34D"));
        if (!decision.ShouldTranslate) text.Children.Add(new TextBlock
        {
            Text = "Karar: " + decision.Reason, FontSize = 11.5, Foreground = Brush(decision.ShouldTranslate ? "#DCFCE7" : "#E2E8F0"),
            TextWrapping = TextWrapping.Wrap, MaxHeight = 48, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0)
        });

        bool canTranslate = decision.ShouldTranslate;
        var pick = new CheckBox
        {
            Content = "Türkçe çevir", Foreground = Brush("#DCFCE7"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 0),
            IsEnabled = canTranslate, IsChecked = canTranslate && ModSelectionStore.IsSelected(mod.SelectionKey),
            ToolTip = "Manuel modda yalnızca işaretli modlar çevrilir (Otomatik modda çevrilecek olanların hepsi)."
        };
        pick.Checked += (_, _) => ModSelectionStore.SetSelected(mod.SelectionKey, true);
        pick.Unchecked += (_, _) => ModSelectionStore.SetSelected(mod.SelectionKey, false);
        if (canTranslate) text.Children.Add(pick);
        var badges = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        if (mod.HasUpdate) badges.Children.Add(Badge($"GÜNCELLEME → v{mod.LatestVersion}", "#F59E0B", "#1A1203"));
        bool translatedDone = meta.PluginFiles.Any(p => _translatedNames.Contains(System.IO.Path.GetFileName(p)));
        badges.Children.Add(translatedDone
            ? Badge("TÜRKÇE ÇEVİRİSİ YAPILDI", "#14532D", "#BBF7D0")
            : decision.ShouldTranslate
            ? Badge("ÇEVRİLECEK", "#166534", "#DCFCE7")
            : Badge(decision.Verdict, "#3B4252", "#E2E8F0"));
        if (!mod.Enabled && gone == null) badges.Children.Add(Badge("KAPALI", "#7F1D1D", "#FEE2E2"));
        text.Children.Add(badges);
        if (meta.NexusId == 0 && meta.SourceUrl.Length > 0)
        {
            var site = MakeButton("Mod sayfası", (_, _) => new NexusBrowserWindow(_gameName, meta.SourceUrl) { Owner = this }.Show());
            site.Margin = new Thickness(0, 6, 0, 0);
            site.HorizontalAlignment = HorizontalAlignment.Left;
            text.Children.Add(site);
        }
        // Kapalı modun kartı soluk, durum düğmesi canlı renkte kalır.
        if (!mod.Enabled) { img.Opacity = 0.6; foreach (UIElement e in text.Children) e.Opacity = 0.6; }
        if (_gameType is { } stateGame && (mod.ModListPath.Length > 0 || (mod.Manager == "Vortex" && VortexBridge.VortexExe() != null)))
            text.Children.Add(BuildStateRow(item, stateGame));
        if (meta.NexusId > 0)
        {
            var page = MakeButton("Nexus sayfası", (_, _) =>
                new NexusBrowserWindow(_gameName, $"https://www.nexusmods.com/{NexusBrowserWindow.DomainFor(_gameName)}/mods/{meta.NexusId}") { Owner = this }.Show());
            page.Margin = new Thickness(0, 6, 0, 0);
            page.HorizontalAlignment = HorizontalAlignment.Left;
            text.Children.Add(page);
        }
        grid.Children.Add(text);

        card.Child = grid;
        card.ToolTip = (mod.PluginPath.Length > 0 ? mod.PluginPath : mod.Directory) + "\nBilgi kaynağı: " + meta.InfoOrigin + "\n18+: " + (meta.Adult switch { true => "evet", false => "hayır", _ => "bilinmiyor" });
        return card;
    }

    private static TextBlock Line(string s, string color) => new()
    {
        Text = s, FontSize = 11.5, Foreground = Brush(color), Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis
    };

    internal static bool BlurAdult { get; set; } = true;

    private static UIElement BuildImage(string title, BitmapImage? picture, string gameName, bool hide = false)
    {
        var frame = new Border { CornerRadius = new CornerRadius(0), ClipToBounds = true, Background = Brush("#1C1E26"), VerticalAlignment = VerticalAlignment.Top };
        // Her kartta 16:9 sabit oran: resim tam sığar, hepsi eşit boyda.
        frame.SizeChanged += (_, e) => { if (e.WidthChanged) frame.Height = e.NewSize.Width * 9.0 / 16.0; };
        frame.Child = picture != null ? new Image { Stretch = Stretch.UniformToFill, Source = picture } : PlaceholderArt(title, gameName);
        if (hide && picture != null && frame.Child is Image image)
        {
            // Bir tık resmi açar; kart yeniden çizilince yine bulanıktır.
            image.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 40 };
            var note = new TextBlock { Text = "18+  •  görmek için tıkla", Foreground = Brush("#FFFFFF"), Background = Brush("#CC000000"), Padding = new Thickness(8, 4, 8, 4), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var cover = new Grid { Background = Brush("#1C1E26"), ClipToBounds = true, Cursor = System.Windows.Input.Cursors.Hand };
            frame.Child = cover;
            cover.Children.Add(image);
            cover.Children.Add(note);
            cover.MouseLeftButtonDown += (_, e) =>
            {
                if (image.Effect == null) return;
                image.Effect = null;
                cover.Children.Remove(note);
                e.Handled = true;
            };
        }
        return frame;
    }
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, BitmapImage> _imgCache = new();

    // Arka plan iş parçacığında dosyadan çözülür, dondurulur, bellekte saklanır. Başarısızlık saklanmaz (sonra yeniden denenir).
    private static BitmapImage? LoadFrozen(string src)
    {
        if (_imgCache.TryGetValue(src, out var hit)) return hit;
        try
        {
            if (!File.Exists(src)) return null;
            byte[] data = File.ReadAllBytes(src);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 480;
            bmp.StreamSource = new MemoryStream(data);
            bmp.EndInit();
            bmp.Freeze();
            _imgCache[src] = bmp;
            return bmp;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or UriFormatException or InvalidOperationException
                                      or ArgumentException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { return null; }
    }

    /// <summary>Nexus'ta da resmi olmayan mod için kapak: oyunun görseli, moda özgü renk ve modun adı (her kart farklı).</summary>
    private static UIElement PlaceholderArt(string name, string gameName)
    {
        int h = 0; foreach (char c in name) h = unchecked(h * 31 + c);
        double hue = (uint)h % 360;
        var g = new Grid { Background = Brushes.Black };
        if (FallbackArt(gameName) is { } art) g.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill, Opacity = 0.75 });
        Color a = FromHsl(hue, 0.55, 0.22), b = FromHsl((hue + 40) % 360, 0.55, 0.08);
        a.A = 150; b.A = 215;
        g.Children.Add(new Border { Background = new LinearGradientBrush(a, b, 60) });
        g.Children.Add(new TextBlock
        {
            Text = name, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 104, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 8, 20, 8)
        });
        return g;
    }
    private static Color FromHsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        (double r, double g, double b) = h < 60 ? (c, x, 0d) : h < 120 ? (x, c, 0d) : h < 180 ? (0d, c, x) : h < 240 ? (0d, x, c) : h < 300 ? (x, 0d, c) : (c, 0d, x);
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }

    private static ImageSource? FallbackArt(string gameName)
    {
        string g = gameName.ToLowerInvariant();
        string file = g.Contains("skyrim") ? "skyrim_hero.jpg" : g.Contains("remaster") ? "oblivion_remastered_hero.jpg" : g.Contains("oblivion") ? "oblivion_classic_hero.jpg"
            : g.Contains("76") ? "portal_fallout76.jpg" : g.Contains("vegas") || g.Contains("new") ? "fallout_nv_hero.jpg"
            : g.Contains("3") ? "fallout3_hero.jpg" : "fallout4_hero.jpg";
        try
        {
            var b = new BitmapImage(new Uri($"pack://application:,,,/ArvelionTranslator;component/Assets/{file}", UriKind.Absolute));
            b.Freeze();
            return b;
        }
        catch (Exception ex) when (ex is IOException or UriFormatException or NotSupportedException) { return null; }
    }

    private static Border Badge(string text, string bg, string fg) => new()
    {
        Background = Brush(bg), CornerRadius = new CornerRadius(0), Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 6, 0),
        Child = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush(fg) }
    };

    private enum ModState { On, Off, Gone }
    private bool _stateBusy;

    /// <summary>Oyun klasörü; mod kapatılmadan önce ona bağlı eklentiler burada aranır.</summary>
    public string InstallPath { get; init; } = string.Empty;
    public string AppDataRoot { get; init; } = string.Empty;

    // Windows'un varsayılan düğmesi üstüne gelince açık maviye döner ve beyaz yazı okunmaz; bu kalıpta renk durumu gösterir.
    private static readonly ControlTemplate FlatButton = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border x:Name='b' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='White'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

    /// <summary>Vortex'teki gibi: durum düğmesi (yeşil Etkin, siyah Devre Dışı, kırmızı Kaldırıldı), yanında üç seçenekli ok ve Sil düğmesi.</summary>
    private UIElement BuildStateRow(Card item, BethesdaTrTranslator.Core.Models.GameType game)
    {
        var state = item.Gone != null ? ModState.Gone : item.Mod.Enabled ? ModState.On : ModState.Off;
        static (string Text, string Color) Face(ModState s) => s switch { ModState.On => ("Etkin", "#15803D"), ModState.Off => ("Devre Dışı", "#0B0C10"), _ => ("Kaldırıldı", "#B91C1C") };
        var (label, color) = Face(state);
        Button Part(object content, double width) => new()
        {
            Content = content, MinWidth = width, Height = 30, Background = Brush(color), Foreground = Brushes.White, BorderBrush = Brush("#4B5263"),
            Template = FlatButton, BorderThickness = new Thickness(1), FontWeight = FontWeights.Bold, FontSize = 13, Padding = new Thickness(10, 0, 10, 0), Cursor = System.Windows.Input.Cursors.Hand
        };
        var main = Part(label, 104);
        main.ToolTip = state == ModState.On ? "Tıklayınca devre dışı kalır" : "Tıklayınca etkinleşir";
        main.Click += (_, _) => _ = SetStateAsync(item, state == ModState.On ? ModState.Off : ModState.On, false, game);
        var arrow = Part(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L8,0 L4,5 Z"), Fill = Brushes.White, VerticalAlignment = VerticalAlignment.Center }, 28);
        arrow.Padding = new Thickness(0); arrow.Margin = new Thickness(-1, 0, 8, 0);
        arrow.ToolTip = "Durumu değiştir";
        System.Windows.Automation.AutomationProperties.SetName(arrow, "Durumu değiştir");

        var list = new StackPanel();
        var popup = new System.Windows.Controls.Primitives.Popup { PlacementTarget = main, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, Child = new Border { Background = Brush("#14161D"), BorderBrush = Brush("#4B5263"), BorderThickness = new Thickness(1), Child = list } };
        foreach (ModState s in Enum.GetValues(typeof(ModState)))
        {
            var (name, shade) = Face(s);
            var choice = new Button { Template = FlatButton, Content = name, Width = 132, Height = 30, Background = Brush(shade), Foreground = Brushes.White, BorderThickness = new Thickness(0), FontSize = 13, FontWeight = s == state ? FontWeights.Bold : FontWeights.Normal, Cursor = System.Windows.Input.Cursors.Hand };
            choice.Click += (_, _) => { popup.IsOpen = false; if (s != state) _ = SetStateAsync(item, s, false, game); };
            list.Children.Add(choice);
        }
        arrow.Click += (_, _) => popup.IsOpen = true;

        var delete = MakeButton("Sil", (_, _) => _ = SetStateAsync(item, ModState.Gone, true, game));
        delete.Margin = new Thickness(0); delete.Height = 30;
        delete.ToolTip = item.Mod.Manager == "MO2" ? "Modu Geri Dönüşüm Kutusu'na gönderir" : "Modu ve indirilen arşivini Vortex'ten siler";
        var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(main); row.Children.Add(arrow); row.Children.Add(delete); row.Children.Add(popup);
        return row;
    }

    /// <summary>Önizleme: üç durumun kartı ve açılan seçenek listesi (gerçek modlara dokunmaz).</summary>
    internal static FrameworkElement SampleStates()
    {
        var game = BethesdaTrTranslator.Core.Models.GameType.SkyrimSE;
        var window = new ModLibraryWindow("Skyrim Special Edition", () => new(), () => { }, game);
        var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Background = window.Background };
        foreach (var (title, on, gone) in new[] { ("Açık Mod", true, false), ("Kapalı Mod", false, false), ("Kaldırılmış Mod", false, true) })
            row.Children.Add(window.BuildCard(new Card(new ManagedMod { Manager = "MO2", Name = title, Directory = title, ModListPath = "modlist.txt", Enabled = on }, new ModMetadata { Name = title }, 1 << 20,
                new ModTranslationDecision { Verdict = gone ? "KALDIRILDI" : "ÇEVRİLMEZ", Reason = "Örnek kart." }, title, "", "İĞÜŞÖÇ ığüşöç örnek açıklama.", null, gone ? new RemovedMod() : null)));
        row.Children.Add(window.BuildCard(new Card(new ManagedMod { Manager = "MO2", Name = "Örnek 18+", Directory = "x", ModListPath = "modlist.txt", Enabled = true }, new ModMetadata { Name = "Örnek 18+", Adult = true }, 1 << 20,
            new ModTranslationDecision { Verdict = "ÇEVRİLMEZ", Reason = "Örnek kart." }, "Örnek 18+ mod", "", "Resim tıklayana kadar bulanık.", FallbackArt("fallout4") as BitmapImage)));
        var panel = (WrapPanel)window.BuildStateRow(new Card(new ManagedMod { Manager = "MO2" }, new ModMetadata(), 0, new ModTranslationDecision(), "", "", "", null), game);
        var popup = panel.Children.OfType<System.Windows.Controls.Primitives.Popup>().First();
        var list = (FrameworkElement)popup.Child;
        popup.Child = null;
        list.HorizontalAlignment = HorizontalAlignment.Left; list.VerticalAlignment = VerticalAlignment.Top; list.Margin = new Thickness(20);
        row.Children.Add(list);
        return row;
    }

    /// <summary>Durumu modun kendi yöneticisinde değiştirir; oyun açıkken hiçbir şey yapmaz.</summary>
    private async Task SetStateAsync(Card item, ModState wanted, bool delete, BethesdaTrTranslator.Core.Models.GameType game)
    {
        var (mod, title) = (item.Mod, item.Title);
        bool vortex = mod.Manager == "Vortex";
        string head = vortex ? "Vortex" : "Mod Organizer 2";
        void Say(string message, MessageBoxImage icon = MessageBoxImage.Information) => MessageBox.Show(this, message, head, MessageBoxButton.OK, icon);
        bool Ask(string message) => MessageBox.Show(this, message, head, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        if (_stateBusy) { Say("Önceki istek sürüyor. Bitince yeniden dene."); return; }
        if (BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(GameCatalog.GetByType(game))) { Say("Oyun açık. Oyunu kapatıp yeniden dene.", MessageBoxImage.Warning); return; }
        if (!vortex && Mo2ModState.IsRunning()) { Say("Mod Organizer 2 açık. Kapatıp yeniden dene; açıkken kendi listesini üstüne yazar.", MessageBoxImage.Warning); return; }
        string? risk = wanted == ModState.On || item.Gone != null || InstallPath.Length == 0 ? null : await Task.Run(() => ModRemovalCheck.Warning(game, InstallPath, mod.Directory));
        bool hasSaves = BethesdaTrTranslator.Core.Deployment.Health.SaveSafetyService.GetSaveDirectory(game) is { } saveFolder && Directory.Exists(saveFolder)
            && Directory.EnumerateFiles(saveFolder, "*.?ss").Concat(Directory.EnumerateFiles(saveFolder, "*.fos")).Any();
        string note = risk == null ? string.Empty : "\n\nDİKKAT: " + risk + (hasSaves ? "\n\nDevam edersen önce kayıtlarının yedeği alınır." : string.Empty);
        if (wanted == ModState.Off && risk != null && !Ask($"\"{title}\" devre dışı bırakılsın mı?{note}")) return;
        if (delete && !Ask(vortex
                ? $"\"{title}\" tamamen silinsin mi?\n\nMod ve indirilen arşivi Vortex'ten silinir. Geri almak için yeniden indirmen gerekir.{note}"
                : $"\"{title}\" silinsin mi?\n\nModun klasörü Geri Dönüşüm Kutusu'na gönderilir.{note}")) return;
        if (vortex && !delete && wanted == ModState.Gone && !Ask($"\"{title}\" kaldırılsın mı?\n\nModun kurulu dosyaları silinir. İndirilen arşiv Vortex'te kalırsa \"Etkin\" seçerek yeniden kurabilirsin.{note}")) return;
        if (!vortex && !delete && wanted == ModState.Gone && risk != null && !Ask($"\"{title}\" kaldırılsın mı?{note}")) return;

        _stateBusy = true;
        try
        {
            if (risk != null && AppDataRoot.Length > 0)
                try { await Task.Run(() => BethesdaTrTranslator.Core.Deployment.Health.SaveSafetyService.AutoBackup(game, InstallPath, AppDataRoot)); }
                catch (Exception ex) // yedek alınamadıysa karar kullanıcının
                {
                    if (!Ask($"Kayıtlarının yedeği alınamadı: {ex.Message}\n\nYedek olmadan yine de devam edilsin mi?")) return;
                }
            if (vortex) await VortexStateAsync(item, wanted, delete, game, Say);
            else if (!await Task.Run(() => Mo2State(item, wanted, delete, game))) Say("Mod Organizer 2 listesinde değişiklik yapılamadı.", MessageBoxImage.Warning);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException or InvalidOperationException)
        {
            Say("Değişiklik yapılamadı: " + ex.Message, MessageBoxImage.Warning);
        }
        finally
        {
            _stateBusy = false;
            Notice(string.Empty);
            _ = RefreshAsync();
        }
    }

    private bool Mo2State(Card item, ModState wanted, bool delete, BethesdaTrTranslator.Core.Models.GameType game)
    {
        var mod = item.Mod;
        if (delete)
        {
            var gone = item.Gone ?? Mo2ModState.Remove(mod, game);
            Remember(item, gone); // silme yarıda kalırsa kart "Kaldırıldı" olarak durur, mod kaybolmaz
            if (Directory.Exists(gone.Kept))
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(gone.Kept, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            RemovedModStore.Forget(gone);
            return true;
        }
        if (wanted == ModState.Gone) { Remember(item, Mo2ModState.Remove(mod, game)); return true; }
        if (item.Gone is { } back)
        {
            if (!Mo2ModState.Restore(back, wanted == ModState.On, game)) return false;
            RemovedModStore.Forget(back);
        }
        else if (!Mo2ModState.SetEnabled(mod, wanted == ModState.On, game)) return false;
        RemovedModStore.SetOffByUser(mod, wanted == ModState.Off);
        return true;
    }

    private void Remember(Card item, RemovedMod gone) =>
        RemovedModStore.Add(gone with { Game = _gameName, Manager = item.Mod.Manager, Name = item.Mod.Name, Title = item.Meta.Name, NexusId = item.Meta.NexusId, Directory = item.Mod.Directory });

    private async Task VortexStateAsync(Card item, ModState wanted, bool delete, BethesdaTrTranslator.Core.Models.GameType game, Action<string, MessageBoxImage> say)
    {
        bool changed = await Task.Run(() => VortexBridge.Install());
        bool running = VortexBridge.IsVortexRunning();
        if (running && (changed || !VortexBridge.IsReady()))
        {
            say("Vortex bağlantısı kuruldu. Vortex'i bir kez kapatıp aç, sonra yeniden dene.", MessageBoxImage.Information);
            return;
        }
        Notice(running ? $"Vortex çalışıyor: {item.Title}" : "Vortex açılıyor. Bu ilk seferde bir dakika sürebilir.");
        if (!running) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(VortexBridge.VortexExe()!) { UseShellExecute = true })?.Dispose();
        var action = delete ? VortexAction.Delete : wanted switch { ModState.On => VortexAction.Enable, ModState.Off => VortexAction.Disable, _ => VortexAction.Remove };
        // Kaldırılmış mod önce arşivinden kurulur; "Devre Dışı" istendiyse ardından kapatılır.
        string archive = item.Gone?.Kept ?? string.Empty, domain = GameDetector.GetVortexGameDomain(game);
        if (item.Gone != null && action == VortexAction.Disable) { say("Mod kaldırılmış. Önce \"Etkin\" seçip yeniden kur.", MessageBoxImage.Information); return; }
        var reply = await VortexBridge.SendAsync(action, domain, item.Mod.Name, TimeSpan.FromMinutes(item.Gone != null ? 15 : 4), archive: archive);
        if (!reply.Ok) { say("Vortex isteği yapamadı: " + reply.Error, MessageBoxImage.Warning); return; }
        if (action == VortexAction.Remove && reply.Archive.Length > 0) Remember(item, new RemovedMod { Kept = reply.Archive });
        else if (item.Gone != null) RemovedModStore.Forget(item.Gone);
        if (!reply.Deployed)
            say($"\"{item.Title}\" Vortex'te değişti.\n\nOyuna da işlenmesi için Vortex'te {_gameName} oyununu açıp modları dağıt." + (reply.Warning.Length > 0 ? "\n" + reply.Warning : string.Empty), MessageBoxImage.Information);
    }
    private void Notice(string text)
    {
        _notice.Text = text;
        _notice.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static Button MakeButton(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(8, 0, 0, 0) };
        b.Click += click;
        return b;
    }

    private static SolidColorBrush Brush(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
