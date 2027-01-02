using System;
using BethesdaTrTranslator.Core;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace BethesdaTrTranslator.App;

/// <summary>
/// Gömülü Nexus Mods sayfası (Vortex "Browse" benzeri). Yalnızca normal web sayfasını gösterir; API/otomatik sorgu yok.
/// "Mod Yöneticisi ile İndir" (nxm://) bağlantıları Vortex/MO2'ye devredilir.
/// </summary>
public sealed class NexusBrowserWindow : Window
{
    private readonly WebView2 _view = new();
    private readonly string _startUrl;
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
    private static readonly string ModeFile = Path.Combine(Root, "nexus_download_mode.txt");
    private static readonly string DownloadDir = Path.Combine(Root, "ModDownloads");
    private bool _useVortex = !File.Exists(ModeFile) || File.ReadAllText(ModeFile).Trim() != "app";
    private readonly TextBlock _status = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xBA, 0xC4, 0xD2)), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };

    public static string DomainFor(string gameName)
    {
        string g = (gameName ?? string.Empty).ToLowerInvariant();
        var words = new System.Collections.Generic.HashSet<string>(System.Text.RegularExpressions.Regex.Split(g, "[^a-z0-9]+"));
        if (g.Contains("skyrim"))
            return words.Contains("special") || words.Contains("se") || words.Contains("ae") || words.Contains("vr")
                || words.Contains("anniversary") || words.Contains("skyrimse") || words.Contains("skyrimvr") ? "skyrimspecialedition" : "skyrim";
        if (words.Contains("fallout4") || g.Contains("fallout 4")) return "fallout4";
        if (g.Contains("new vegas") || words.Contains("falloutnv") || words.Contains("nv")) return "newvegas";
        if (words.Contains("fallout3") || g.Contains("fallout 3")) return "fallout3";
        if (words.Contains("fallout76") || g.Contains("fallout 76")) return "fallout76";
        if (g.Contains("oblivion")) return g.Contains("remaster") ? "oblivionremastered" : "oblivion";
        return "skyrimspecialedition";
    }

    public NexusBrowserWindow(string gameName, string? startUrl = null)
    {
        _startUrl = startUrl ?? $"https://www.nexusmods.com/games/{DomainFor(gameName)}/mods";
        Title = $"Nexus'ta Gözat — {gameName}";
        Width = 1200; Height = 800; MinWidth = 700; MinHeight = 450;
        Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x15));
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new DockPanel();
        var bar = new DockPanel { Margin = new Thickness(10, 6, 10, 6) };
        DockPanel.SetDock(bar, Dock.Top);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(buttons, Dock.Left);
        buttons.Children.Add(Btn("◀", (_, _) => { if (_view.CanGoBack) _view.GoBack(); }));
        buttons.Children.Add(Btn("▶", (_, _) => { if (_view.CanGoForward) _view.GoForward(); }));
        buttons.Children.Add(Btn("Mods", (_, _) => Go($"https://www.nexusmods.com/games/{DomainFor(gameName)}/mods")));
        buttons.Children.Add(Btn("Collections", (_, _) => Go($"https://www.nexusmods.com/games/{DomainFor(gameName)}/collections")));
        buttons.Children.Add(Btn("Tarayıcıda aç", (_, _) =>
        {
            string u = _view.Source?.ToString() ?? _startUrl;
            try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        }));
        var mode = new ComboBox { Margin = new Thickness(8, 0, 0, 0), MinWidth = 210, VerticalContentAlignment = VerticalAlignment.Center };
        mode.Items.Add("İndirme: Vortex ile kur");
        mode.Items.Add("İndirme: Uygulamaya kaydet");
        mode.SelectedIndex = _useVortex ? 0 : 1;
        mode.SelectionChanged += (_, _) =>
        {
            _useVortex = mode.SelectedIndex == 0;
            try { Directory.CreateDirectory(Root); File.WriteAllText(ModeFile, _useVortex ? "vortex" : "app"); } catch (IOException) { }
            _status.Text = _useVortex ? "Nexus'taki \"Mod Yöneticisi ile İndir\" Vortex'e gider." : "Dosyalar \"Manuel İndir\" ile " + DownloadDir + " klasörüne kaydedilir.";
        };
        buttons.Children.Add(mode);
        buttons.Children.Add(Btn("İndirilenler", (_, _) =>
        {
            try { Directory.CreateDirectory(DownloadDir); Process.Start(new ProcessStartInfo(DownloadDir) { UseShellExecute = true }); } catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception) { }
        }));
        bar.Children.Add(buttons);
        bar.Children.Add(_status);
        root.Children.Add(bar);
        root.Children.Add(_view);
        Content = root;
        Loaded += async (_, _) => await InitAsync();
    }

    private void Go(string url)
    {
        try { _view.CoreWebView2?.Navigate(url); } catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { }
    }

    private async System.Threading.Tasks.Task InitAsync()
    {
        try
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "NexusBrowser");
            Directory.CreateDirectory(root);
            var env = await CoreWebView2Environment.CreateAsync(null, root);
            await _view.EnsureCoreWebView2Async(env);
            var core = _view.CoreWebView2;
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (e.Uri.StartsWith("nxm:", StringComparison.OrdinalIgnoreCase)) { if (_useVortex) OpenNxm(e.Uri); else _status.Text = "Uygulamaya kaydet modu: \"Manuel İndir\" kullanın."; }
                else core.Navigate(e.Uri);
            };
            core.DownloadStarting += (_, e) =>
            {
                if (_useVortex) { e.Cancel = true; _status.Text = "Vortex modu: \"Mod Yöneticisi ile İndir\" düğmesini kullanın (ya da ayarı \"Uygulamaya kaydet\" yapın)."; return; }
                Directory.CreateDirectory(DownloadDir);
                e.ResultFilePath = Path.Combine(DownloadDir, Path.GetFileName(e.ResultFilePath));
                e.Handled = true;
                _status.Text = "İndiriliyor → " + e.ResultFilePath;
            };
            core.NavigationStarting += (_, e) =>
            {
                if (e.Uri.StartsWith("nxm:", StringComparison.OrdinalIgnoreCase)) { e.Cancel = true; if (_useVortex) OpenNxm(e.Uri); else _status.Text = "Uygulamaya kaydet modu: \"Manuel İndir\" kullanın."; }
            };
            core.DocumentTitleChanged += (_, _) => _status.Text = core.DocumentTitle;
            core.Navigate(_startUrl);
        }
        catch (Exception ex)
        {
            _status.Text = "Gömülü tarayıcı başlatılamadı (WebView2 gerekli): " + ex.Message;
        }
    }

    private void OpenNxm(string uri)
    {
        try
        {
            if (OneClick(uri) is { } vortex)
            {
                // Vortex'e "indir ve kur" denir; Vortex'in ayarı değişmez.
                var start = new ProcessStartInfo(vortex);
                start.ArgumentList.Add("-i");
                start.ArgumentList.Add(uri);
                Process.Start(start)?.Dispose();
                _status.Text = "Vortex indirip kuracak.";
                return;
            }
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            _status.Text = "İndirme Vortex/Mod Yöneticisi'ne gönderildi.";
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _status.Text = "nxm bağlantısını açacak bir mod yöneticisi (Vortex/MO2) kayıtlı değil.";
        }
    }

    /// <summary>
    /// Tek tık kurulum yalnız nxm bağlantıları Vortex'e kayıtlıysa, tek mod dosyasında ve oyun kapalıyken yapılır.
    /// Koleksiyonda, MO2'de ya da oyun açıkken bağlantı eskisi gibi yöneticiye bırakılır.
    /// </summary>
    private static string? OneClick(string uri)
    {
        if (!uri.Contains("/mods/", StringComparison.OrdinalIgnoreCase) || uri.Contains('"')) return null;
        string? handler = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"nxm\shell\open\command")?.GetValue(null) as string;
        if (handler == null || !handler.Contains("Vortex.exe", StringComparison.OrdinalIgnoreCase)) return null;
        string[] games = { "SkyrimSE", "TESV", "Fallout4", "FalloutNV", "Fallout3", "Oblivion", "Fallout76" };
        if (games.Any(g => Process.GetProcessesByName(g).Length > 0)) return null;
        return BethesdaTrTranslator.Core.Games.VortexBridge.VortexExe();
    }

    private static Button Btn(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        b.Click += click;
        return b;
    }
}
