using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Voice;

namespace BethesdaTrTranslator.App;

/// <summary>"Eksik sesler": modların sessiz konuşmalarını listeler ve oyunun kendi İngilizce kayıtlarıyla tamamlar.</summary>
public sealed class MissingVoicesWindow : Window
{
    private readonly GameProfile _profile;
    private readonly string _gamePath, _modBackups, _voiceBackups;
    private readonly IReadOnlyList<string> _extraFolders;
    private readonly StackPanel _list = new() { Margin = new Thickness(14, 4, 14, 14) };
    private readonly TextBlock _summary = new() { Foreground = Brush("#BAC4D2"), FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _fill, _remove;
    private VoiceCompletion? _voices;
    private List<VoiceGap> _gaps = new();

    public MissingVoicesWindow(GameProfile profile, string gamePath, IReadOnlyList<string> extraFolders, string appDataRoot)
    {
        _profile = profile;
        _gamePath = gamePath;
        _extraFolders = extraFolders;
        _modBackups = Path.Combine(appDataRoot, "ModBackups");
        _voiceBackups = Path.Combine(appDataRoot, "VoiceBackups");
        Title = $"Eksik Sesler — {profile.DisplayName}";
        Width = 860; Height = 620; MinWidth = 560; MinHeight = 360;
        Background = Brush("#0E1015");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _fill = new Button { Content = "Sesleri ekle", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(10, 0, 0, 0), IsEnabled = false };
        _remove = new Button { Content = "Eklenen sesleri kaldır", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(10, 0, 0, 0), IsEnabled = false };
        _fill.Click += async (_, _) => await ChangeAsync(() => _gaps.Where(g => g.Ready.Count > 0).Sum(g => _voices!.Apply(g, _voiceBackups)), "ses eklendi");
        _remove.Click += async (_, _) => await ChangeAsync(() => VoiceCompletion.RemoveAll(_voiceBackups), "ses kaldırıldı");
        var root = new DockPanel();
        var bar = new DockPanel { Margin = new Thickness(14, 12, 14, 8) };
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(_remove, Dock.Right);
        DockPanel.SetDock(_fill, Dock.Right);
        bar.Children.Add(_remove);
        bar.Children.Add(_fill);
        bar.Children.Add(_summary);
        root.Children.Add(bar);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list });
        Content = root;
        Loaded += async (_, _) => await RefreshAsync(string.Empty);
    }

    private async Task ChangeAsync(Func<int> work, string done)
    {
        if (System.Diagnostics.Process.GetProcessesByName("SkyrimSE").Length > 0) { _summary.Text = "Önce oyunu kapatın."; return; }
        _fill.IsEnabled = _remove.IsEnabled = false;
        _summary.Text = "Ses dosyaları işleniyor...";
        string message;
        try { message = $"{await Task.Run(work)} {done}. "; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { message = "İşlem yarıda kaldı: " + ex.Message + " "; }
        await RefreshAsync(message);
    }

    private async Task RefreshAsync(string before)
    {
        _summary.Text = before + "Modların konuşmaları denetleniyor...";
        _list.Children.Clear();
        try
        {
            _gaps = await Task.Run(() =>
            {
                _voices ??= VoiceCompletion.Load(_gamePath);
                return PluginScanner.ScanPlugins(_profile, _gamePath, _extraFolders)
                    .Where(p => p.Category == PluginCategory.Mod && !p.IsTextCarrier)
                    .Select(p => _voices.Inspect(p, VoiceCompletion.ReadOriginal(p.FilePath, _modBackups)))
                    .Where(g => g.Silent.Count > 0).OrderByDescending(g => g.Silent.Count).ToList();
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { _summary.Text = before + "Modlar okunamadı: " + ex.Message; return; }
        int ready = _gaps.Sum(g => g.ReadyLines);
        _fill.IsEnabled = ready > 0;
        _remove.IsEnabled = Directory.Exists(_voiceBackups) && Directory.EnumerateDirectories(_voiceBackups).Any();
        _summary.Text = before + (_gaps.Count == 0 ? "Sessiz konuşma yok."
            : $"{_gaps.Sum(g => g.Silent.Count)} sessiz konuşma var; {ready} tanesi oyunun kendi sesleriyle tamamlanabilir.");
        foreach (var g in _gaps)
        {
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = g.Plugin.ModDisplayName is { Length: > 0 } n ? n : g.Plugin.FileName, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
            text.Children.Add(Line($"{g.TotalLines} konuşmanın {g.Silent.Count} tanesi sessiz", "#BAC4D2"));
            text.Children.Add(g.ReadyLines > 0
                ? Line($"{g.ReadyLines} konuşma karakterin orijinal sesiyle tamamlanabilir ({g.Ready.Count} ses dosyası)", "#86EFAC")
                : Line("Oyunda aynı cümlenin kaydı yok", "#FCA5A5"));
            _list.Children.Add(new Border { Background = Brush("#171A22"), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), Child = text });
        }
    }

    private static TextBlock Line(string s, string color) => new() { Text = s, FontSize = 12, Foreground = Brush(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private static SolidColorBrush Brush(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
