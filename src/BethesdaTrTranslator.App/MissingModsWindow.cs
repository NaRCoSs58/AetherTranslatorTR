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

namespace BethesdaTrTranslator.App;

/// <summary>
/// "Eksik modlar": kurulu modların istediği ama bulunmayan dosyaları listeler. Kapalı modu açar, inmiş arşivi Vortex'e verir
/// ya da Nexus sayfasını açar. Oyun dosyasına yazmaz; kurulumu mod yöneticisi yapar.
/// </summary>
public sealed class MissingModsWindow : Window
{
    private readonly GameProfile _profile;
    private readonly Func<List<MissingMod>> _find;
    private readonly StackPanel _list = new() { Margin = new Thickness(14, 4, 14, 14) };
    private readonly TextBlock _summary = new() { Foreground = Brush("#BAC4D2"), FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    public MissingModsWindow(GameProfile profile, Func<List<MissingMod>> find)
    {
        _profile = profile;
        _find = find;
        Title = $"Eksik Modlar — {profile.DisplayName}";
        Width = 860; Height = 620; MinWidth = 560; MinHeight = 360;
        Background = Brush("#0E1015");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var root = new DockPanel();
        var bar = new DockPanel { Margin = new Thickness(14, 12, 14, 8) };
        DockPanel.SetDock(bar, Dock.Top);
        var again = new Button { Content = "Yeniden tara", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(10, 0, 0, 0) };
        again.Click += async (_, _) => await RefreshAsync();
        DockPanel.SetDock(again, Dock.Right);
        bar.Children.Add(again);
        bar.Children.Add(_summary);
        root.Children.Add(bar);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _list });
        Content = root;
        Loaded += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        _summary.Text = "Modlar denetleniyor...";
        _list.Children.Clear();
        List<MissingMod> items;
        try { items = await Task.Run(_find); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _summary.Text = "Modlar okunamadı: " + ex.Message; return; }
        _summary.Text = items.Count == 0
            ? "Eksik mod yok. Kurulu modların istediği bütün dosyalar yerinde."
            : $"{items.Count} eksik bulundu. Kurulumu mod yöneticiniz yapar; bitince \"Yeniden tara\"ya basın.";
        foreach (var item in items) _list.Children.Add(Row(item));
    }

    private UIElement Row(MissingMod item)
    {
        var text = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        text.Children.Add(new TextBlock { Text = item.Title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
        if (!item.Requirement.Equals(item.Title, StringComparison.OrdinalIgnoreCase)) text.Children.Add(Line("Eksik dosya: " + item.Requirement));
        text.Children.Add(Line(item.Reason));
        text.Children.Add(Line("İsteyen: " + string.Join(", ", item.NeededBy.Take(4)) + (item.NeededBy.Count > 4 ? $" ve {item.NeededBy.Count - 4} dosya daha" : "")));
        var status = Line(item.State switch
        {
            MissingModState.Disabled => $"Kurulu ama kapalı: {item.DisabledMod!.Label}",
            MissingModState.Downloaded => (item.ArchiveVerified ? "İndirilmiş, kurulmamış: " : "İndirilenlerde adı benzeyen dosya: ") + Path.GetFileName(item.ArchivePath),
            _ => "Bilgisayarda bulunamadı."
        });
        status.Foreground = Brush(item.State == MissingModState.NotFound ? "#FCA5A5" : "#FCD34D");
        text.Children.Add(status);

        var actions = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 190 };
        if (item.State == MissingModState.Disabled && item.DisabledMod!.ModListPath.Length > 0)
            actions.Children.Add(Action("Etkinleştir", async () =>
            {
                if (ModManagerLocator.SetMo2ModEnabled(item.DisabledMod, true)) await RefreshAsync();
                else status.Text = "Açılamadı. Mod Organizer açıksa kapatıp yeniden deneyin.";
            }));
        else if (item.State == MissingModState.Disabled)
            status.Text += ". Vortex'te bu modu açın.";
        if (item.State == MissingModState.Downloaded)
        {
            actions.Children.Add(Action("Vortex'e ekle", async () =>
            {
                string archive = item.ArchivePath;
                bool inVortex = archive.Contains(@"\Vortex\downloads\", StringComparison.OrdinalIgnoreCase);
                bool ok = inVortex || await Task.Run(() => ModManagerLocator.TryCopyZipToVortexDownloads(_profile, archive));
                status.Text = ok
                    ? "Vortex'in İndirilenler bölümünde duruyor. Orada \"Kur\"a basın."
                    : "Vortex'e eklenemedi. Dosyayı mod yöneticinize sürükleyin: " + archive;
            }));
        }
        if (item.State != MissingModState.Disabled)
            actions.Children.Add(Action(item.NexusId > 0 ? "Nexus'tan indir" : "Nexus'ta ara", () =>
            {
                string domain = NexusBrowserWindow.DomainFor(_profile.DisplayName);
                string url = item.NexusId > 0
                    ? $"https://www.nexusmods.com/{domain}/mods/{item.NexusId}?tab=files"
                    : $"https://www.nexusmods.com/games/{domain}/mods?keyword={Uri.EscapeDataString(item.SearchText)}";
                new NexusBrowserWindow(_profile.DisplayName, url) { Owner = this }.Show();
                return Task.CompletedTask;
            }));

        var row = new DockPanel();
        DockPanel.SetDock(actions, Dock.Right);
        row.Children.Add(actions);
        row.Children.Add(text);
        return new Border { Background = Brush("#171A22"), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), Child = row };
    }

    private static Button Action(string text, Func<Task> run)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 3, 0, 3) };
        b.Click += async (_, _) => await run();
        return b;
    }

    private static TextBlock Line(string s) => new() { Text = s, FontSize = 12, Foreground = Brush("#BAC4D2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private static SolidColorBrush Brush(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
