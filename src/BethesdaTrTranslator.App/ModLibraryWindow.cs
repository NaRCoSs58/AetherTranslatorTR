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
/// Salt okunur; modlara dokunmaz. Görsel yalnızca mod klasöründeki yerel dosyalardan gelir (ağ sorgusu yok).
/// </summary>
public sealed class ModLibraryWindow : Window
{
    private readonly Func<List<ManagedMod>> _loader;
    private readonly Action _addFolder;
    private readonly string _gameName;
    // Her zaman 2 sütun: pencere tam ekran da olsa küçük de olsa aynı düzen (kartlar genişliğe yayılır).
    private readonly System.Windows.Controls.Primitives.UniformGrid _cards = new() { Margin = new Thickness(10), Columns = 3 };
    private readonly TextBlock _summary = new() { Foreground = Brush("#BAC4D2"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    private readonly BethesdaTrTranslator.Core.Models.GameType? _gameType;

    public ModLibraryWindow(string gameName, Func<List<ManagedMod>> loader, Action addFolder, BethesdaTrTranslator.Core.Models.GameType? gameType = null)
    {
        _gameType = gameType;
        _gameName = gameName;
        _loader = loader;
        _addFolder = addFolder;
        Title = $"Mod Kütüphanesi — {gameName}";
        Width = 1300; Height = 800; MinWidth = 1100; MinHeight = 420;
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
        bar.Children.Add(buttons);
        bar.Children.Add(_summary);
        root.Children.Add(bar);

        root.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _cards
        });
        Content = root;
        Loaded += async (_, _) => await RefreshAsync();
        Closed += (_, _) => NexusImageCache.Shutdown();
    }

    private async Task RefreshAsync()
    {
        _summary.Text = "Modlar taranıyor...";
        _cards.Children.Clear();
        List<(ManagedMod Mod, ModMetadata Meta, long Size, ModTranslationDecision Decision)> items;
        try
        {
            items = await Task.Run(() => _loader()
                .AsParallel().WithDegreeOfParallelism(Math.Max(2, Environment.ProcessorCount - 1))
                .Select(m => ComputeItem(m, _gameType))
                .OrderByDescending(t => t.Mod.HasUpdate)
                .ThenByDescending(t => t.Decision.ShouldTranslate)
                .ThenBy(t => t.Meta.Name, StringComparer.OrdinalIgnoreCase)
                .ToList());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _summary.Text = "Modlar okunamadı: " + ex.Message;
            return;
        }

        _ = NexusImageCache.SyncAsync(NexusBrowserWindow.DomainFor(_gameName), items.Where(i => i.Meta.NexusId > 0).Select(i => i.Meta.NexusId).Distinct().ToList());
        _translatedNames = LoadTranslatedNames(_gameType);
        int upd = items.Count(i => i.Mod.HasUpdate);
        int on = items.Count(i => i.Mod.Enabled);
        int tr = items.Count(i => i.Decision.ShouldTranslate && i.Mod.Enabled && !i.Meta.PluginFiles.Any(p => _translatedNames.Contains(System.IO.Path.GetFileName(p))));
        _summary.Text = items.Count == 0
            ? "Vortex / MO2 / Data klasöründe mod bulunamadı. Taşınabilir kurulum için \"Mod klasörü ekle\" kullanın."
            : $"{items.Count} mod ({on} oyunda etkin) • {tr} tanesi çevrilecek • {upd} güncelleme var • Güncelleme MO2/Vortex içinden yapılır.";
        foreach (var (mod, meta, size, decision) in items)
            _cards.Children.Add(BuildCard(mod, meta, size, decision));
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
        var decision = ModTranslationAdvisor.Decide(meta, null, gameType);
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

    private UIElement BuildCard(ManagedMod mod, ModMetadata meta, long size, ModTranslationDecision decision)
    {
        var card = new Border
        {
            Margin = new Thickness(6), Opacity = mod.Enabled ? 1.0 : 0.6,
            Background = Brush("#1C1E26"), CornerRadius = new CornerRadius(6),
            BorderBrush = Brush(mod.HasUpdate ? "#F59E0B" : "#2C2F3A"), BorderThickness = new Thickness(1)
        };
        var grid = new Grid { Margin = new Thickness(10) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var img = BuildImage(mod, meta, _gameName);
        grid.Children.Add(img);

        var text = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        Grid.SetRow(text, 1);
        text.Children.Add(new TextBlock
        {
            Text = meta.Name, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        string manager = mod.Manager switch
        {
            "Vortex" => mod.Enabled ? "Vortex (oyunda etkin)" : "Vortex (oyuna dağıtılmamış / kapalı)",
            "MO2" => mod.Enabled ? "Mod Organizer 2 (etkin)" : "Mod Organizer 2 (kapalı)",
            "Data" => "Data klasörü (yöneticisiz)",
            _ => mod.Manager
        };
        string version = meta.Version.Length > 0 ? meta.Version : mod.Version;
        string nexus = meta.NexusId > 0 ? $" • Nexus #{meta.NexusId}" : string.Empty;
        text.Children.Add(Line($"Kaynak: {meta.SourceLabel}{nexus}", "#8FB4FF"));
        text.Children.Add(Line($"Kurulum: {manager} • {FormatSize(size)}", "#8FB4FF"));
        string cat = meta.CategoryLabel.Length > 0 ? meta.CategoryLabel + (meta.CategoryIsGuess ? " (tahmin)" : string.Empty)
                   : meta.Category.Length > 0 && meta.Category != "0" ? meta.Category : "bilinmiyor";
        text.Children.Add(Line($"Kategori: {cat}" + (meta.Author.Length > 0 ? $" • Yazar: {meta.Author}" : string.Empty) +
                               (version.Length > 0 ? $" • Sürüm: {version}" : string.Empty), "#C7D2FE"));
        string desc = meta.ShortDescription.Length > 0 ? meta.ShortDescription : meta.Description ?? string.Empty;
        desc = Regex.Replace(desc, "<[^>]+>|\\[/?[a-z*]+[^\\]]*\\]", " ");
        desc = Regex.Replace(WebUtility(desc), @"\s+", " ").Trim();
        text.Children.Add(new TextBlock
        {
            Text = desc.Length > 0 ? desc : "Açıklama yok.",
            FontSize = 11.5, Foreground = Brush("#BAC4D2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 48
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
        if (!mod.Enabled) badges.Children.Add(Badge("KAPALI", "#7F1D1D", "#FEE2E2"));
        text.Children.Add(badges);
        if (meta.NexusId == 0 && meta.SourceUrl.Length > 0)
        {
            var site = MakeButton("Mod sayfası", (_, _) => new NexusBrowserWindow(_gameName, meta.SourceUrl) { Owner = this }.Show());
            site.Margin = new Thickness(0, 6, 0, 0);
            site.HorizontalAlignment = HorizontalAlignment.Left;
            text.Children.Add(site);
        }
        if (mod.ModListPath.Length > 0)
        {
            var toggle = MakeButton(mod.Enabled ? "Devre dışı bırak" : "Etkinleştir", (_, _) =>
            {
                ModManagerLocator.SetMo2ModEnabled(mod, !mod.Enabled);
                _ = RefreshAsync();
            });
            toggle.Margin = new Thickness(0, 6, 0, 0);
            toggle.HorizontalAlignment = HorizontalAlignment.Left;
            text.Children.Add(toggle);
        }
        if (meta.NexusId > 0)
        {
            var page = MakeButton("Nexus sayfası (resim/açıklama)", (_, _) =>
                new NexusBrowserWindow(_gameName, $"https://www.nexusmods.com/{NexusBrowserWindow.DomainFor(_gameName)}/mods/{meta.NexusId}") { Owner = this }.Show());
            page.Margin = new Thickness(0, 6, 0, 0);
            page.HorizontalAlignment = HorizontalAlignment.Left;
            text.Children.Add(page);
        }
        grid.Children.Add(text);

        card.Child = grid;
        card.ToolTip = (mod.PluginPath.Length > 0 ? mod.PluginPath : mod.Directory) + "\nBilgi kaynağı: " + meta.InfoOrigin;
        return card;
    }

    private static TextBlock Line(string s, string color) => new()
    {
        Text = s, FontSize = 11.5, Foreground = Brush(color), Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static string WebUtility(string s) => System.Net.WebUtility.HtmlDecode(s);

    private static UIElement BuildImage(ManagedMod mod, ModMetadata meta, string gameName)
    {
        var frame = new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Background = Brush("#1C1E26"), VerticalAlignment = VerticalAlignment.Top };
        // Her kartta 16:9 sabit oran: resim tam sığar, hepsi eşit boyda.
        frame.SizeChanged += (_, e) => { if (e.WidthChanged) frame.Height = e.NewSize.Width * 9.0 / 16.0; };
        // Yerel resim yoksa Vortex'in kaydettiği Nexus resim adresi (yalnızca resim dosyası; API sorgusu yok).
        string domain = NexusBrowserWindow.DomainFor(gameName);
        string picture = meta.ImagePath.Length > 0 ? meta.ImagePath
            : meta.NexusId > 0 && NexusImageCache.Cached(domain, meta.NexusId) is { } cached ? cached
            : meta.PictureUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? meta.PictureUrl : string.Empty;
        var fb = new Image { Source = FallbackArt(gameName), Stretch = Stretch.Uniform };
        // Resim yokken oyun kapağı + modun adı görünür; gerçek resim gelince ad etiketi kalkar.
        var nameTag = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), VerticalAlignment = VerticalAlignment.Bottom, Padding = new Thickness(8, 4, 8, 4),
            Child = new TextBlock { Text = meta.Name, Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 40 }
        };
        var holder = new Grid(); holder.Children.Add(fb); holder.Children.Add(nameTag);
        frame.Child = holder;
        if (picture.Length > 0)
        {
            // Önce kapak resmi anında görünür; gerçek resim arka planda çözülüp dondurulur ve değişir.
            _ = Task.Run(() => LoadFrozen(picture)).ContinueWith(t =>
            {
                if (t.Result is { } b) fb.Dispatcher.BeginInvoke(new Action(() => { fb.Source = b; nameTag.Visibility = Visibility.Collapsed; }));
            }, TaskContinuationOptions.OnlyOnRanToCompletion);
            return frame;
        }
        if (meta.NexusId > 0)
        {
            // Gerçek Nexus resmini arka planda indir; gelince kartın resmini değiştir.
            _ = NexusImageCache.FetchAsync(domain, meta.NexusId).ContinueWith(t =>
            {
                if (t.Result is not { } path) return;
                if (LoadFrozen(path) is { } b) fb.Dispatcher.BeginInvoke(new Action(() => { fb.Source = b; nameTag.Visibility = Visibility.Collapsed; }));
            }, TaskContinuationOptions.OnlyOnRanToCompletion);
        }
        return frame;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, BitmapImage?> _imgCache = new();

    // Arka plan iş parçacığında çözülür, dondurulur, bellekte saklanır (ikinci açılış anında).
    private static BitmapImage? LoadFrozen(string src) => _imgCache.GetOrAdd(src, s =>
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 480;
            bmp.UriSource = new Uri(s);
            bmp.EndInit();
            if (bmp.IsDownloading) return null;
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or UriFormatException or InvalidOperationException) { return null; }
    });

    private static ImageSource? FallbackArt(string gameName)
    {
        string g = gameName.ToLowerInvariant();
        string file = g.Contains("skyrim") ? "skyrim_hero.jpg" : g.Contains("oblivion") ? "oblivion_hero.jpg"
            : g.Contains("76") ? "fallout76_hero.jpg" : g.Contains("vegas") || g.Contains("new") ? "fallout_nv_hero.jpg"
            : g.Contains("3") ? "fallout3_hero.jpg" : "fallout4_hero.jpg";
        try
        {
            var b = new BitmapImage(new Uri($"pack://application:,,,/AetherTranslatorTR;component/Assets/{file}", UriKind.Absolute));
            b.Freeze();
            return b;
        }
        catch (Exception ex) when (ex is IOException or UriFormatException or NotSupportedException) { return null; }
    }

    private static Border Badge(string text, string bg, string fg) => new()
    {
        Background = Brush(bg), CornerRadius = new CornerRadius(3), Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 6, 0),
        Child = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush(fg) }
    };

    private static Button MakeButton(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(8, 0, 0, 0) };
        b.Click += click;
        return b;
    }

    private static SolidColorBrush Brush(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}


