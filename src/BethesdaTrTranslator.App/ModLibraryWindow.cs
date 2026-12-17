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
    private readonly WrapPanel _cards = new() { Margin = new Thickness(10) };
    private readonly TextBlock _summary = new() { Foreground = Brush("#BAC4D2"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    public ModLibraryWindow(string gameName, Func<List<ManagedMod>> loader, Action addFolder)
    {
        _loader = loader;
        _addFolder = addFolder;
        Title = $"Mod Kütüphanesi — {gameName}";
        Width = 1040; Height = 720; MinWidth = 640; MinHeight = 420;
        Background = Brush("#0E1015");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new DockPanel();
        var bar = new DockPanel { Margin = new Thickness(14, 10, 14, 6) };
        DockPanel.SetDock(bar, Dock.Top);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Right);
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
    }

    private async Task RefreshAsync()
    {
        _summary.Text = "Modlar taranıyor...";
        _cards.Children.Clear();
        List<(ManagedMod Mod, ModMetadata Meta, long Size)> items;
        try
        {
            items = await Task.Run(() => _loader()
                .Select(m => (m, ModMetadata.Read(m.Directory), DirSize(m.Directory)))
                .OrderByDescending(t => t.m.HasUpdate)
                .ThenBy(t => t.m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _summary.Text = "Modlar okunamadı: " + ex.Message;
            return;
        }

        int upd = items.Count(i => i.Mod.HasUpdate);
        int on = items.Count(i => i.Mod.Enabled);
        _summary.Text = items.Count == 0
            ? "Vortex / MO2 ile kurulu mod bulunamadı. Taşınabilir kurulum için \"Mod klasörü ekle\" kullanın."
            : $"{items.Count} mod ({on} etkin) • {upd} güncelleme var • Güncelleme MO2/Vortex içinden yapılır; sürüm değişince çeviri yeniden üretilir.";
        foreach (var (mod, meta, size) in items)
            _cards.Children.Add(BuildCard(mod, meta, size));
    }

    private static long DirSize(string dir)
    {
        try { return new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }

    private static string FormatSize(long b) =>
        b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" :
        b >= 1L << 20 ? $"{b / (double)(1L << 20):0} MB" : $"{Math.Max(1, b / 1024)} KB";

    private UIElement BuildCard(ManagedMod mod, ModMetadata meta, long size)
    {
        var card = new Border
        {
            Width = 480, Height = 200, Margin = new Thickness(6), Opacity = mod.Enabled ? 1.0 : 0.6,
            Background = Brush("#1C1E26"), CornerRadius = new CornerRadius(6),
            BorderBrush = Brush(mod.HasUpdate ? "#F59E0B" : "#2C2F3A"), BorderThickness = new Thickness(1)
        };
        var grid = new Grid { Margin = new Thickness(10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(BuildImage(mod, meta));

        var text = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
        Grid.SetColumn(text, 1);
        text.Children.Add(new TextBlock
        {
            Text = meta.Name, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        string ver = mod.Version.Length > 0 ? $" • v{mod.Version}" : string.Empty;
        string cat = meta.Category.Length > 0 && meta.Category != "0" ? $" • {meta.Category}" : string.Empty;
        text.Children.Add(new TextBlock
        {
            Text = $"{mod.Manager}{ver}{cat} • {FormatSize(size)}", FontSize = 11.5, Foreground = Brush("#8FB4FF"), Margin = new Thickness(0, 2, 0, 5),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        string desc = Regex.Replace(meta.Description ?? string.Empty, "<[^>]+>|\\[/?[a-z]+[^\\]]*\\]", " ");
        desc = Regex.Replace(WebUtility(desc), @"\s+", " ").Trim();
        text.Children.Add(new TextBlock
        {
            Text = desc.Length > 0 ? desc : "Açıklama yok (MO2 \"Nexus bilgilerini al\" ile eklenebilir).",
            FontSize = 11.5, Foreground = Brush("#BAC4D2"), TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 62
        });

        var badges = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        if (mod.HasUpdate) badges.Children.Add(Badge($"GÜNCELLEME → v{mod.LatestVersion}", "#F59E0B", "#1A1203"));
        if (meta.IsFramework) badges.Children.Add(Badge("ÇERÇEVE — ÇEVRİLMEZ", "#3B4252", "#E2E8F0"));
        else if (meta.IsTranslationMod) badges.Children.Add(Badge("ZATEN ÇEVİRİ MODU", "#3B4252", "#E2E8F0"));
        else if (meta.IsNonTextCategory) badges.Children.Add(Badge("METİN YOK", "#3B4252", "#E2E8F0"));
        else badges.Children.Add(Badge("ÇEVRİLEBİLİR", "#166534", "#DCFCE7"));
        if (!mod.Enabled) badges.Children.Add(Badge("KAPALI", "#7F1D1D", "#FEE2E2"));
        text.Children.Add(badges);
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
        grid.Children.Add(text);

        card.Child = grid;
        card.ToolTip = mod.Directory;
        return card;
    }

    private static string WebUtility(string s) => System.Net.WebUtility.HtmlDecode(s);

    private static UIElement BuildImage(ManagedMod mod, ModMetadata meta)
    {
        var frame = new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Background = Brush("#2A2D3A") };
        if (meta.ImagePath.Length > 0)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 240;
                bmp.UriSource = new Uri(meta.ImagePath);
                bmp.EndInit();
                bmp.Freeze();
                frame.Child = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                return frame;
            }
            catch (Exception ex) when (ex is NotSupportedException or IOException or UriFormatException or InvalidOperationException) { }
        }
        string initials = new string(meta.Name.Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();
        frame.Child = new TextBlock
        {
            Text = initials.Length > 0 ? initials : "?", FontSize = 34, FontWeight = FontWeights.Bold,
            Foreground = Brush("#6B7280"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        return frame;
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
