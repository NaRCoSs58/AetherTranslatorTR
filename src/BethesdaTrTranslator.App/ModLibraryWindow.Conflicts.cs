using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;

namespace BethesdaTrTranslator.App;

public sealed partial class ModLibraryWindow
{
    public GameProfile? Profile { get; init; }

    public Func<IEnumerable<string>?>? ExtraModFolders { get; init; }

    /// <summary>Performans ekranındaki taramanın aynısı; yalnız okur, hiçbir modu değiştirmez.</summary>
    private async Task ShowConflictsAsync(Button button)
    {
        if (Profile is not { } profile || string.IsNullOrEmpty(InstallPath)) return;
        string install = InstallPath, data = AppDataRoot ?? string.Empty;
        button.IsEnabled = false;
        button.Content = "Taranıyor…";
        try
        {
            var found = await Task.Run(() => ConflictScanner.Scan(profile.GameType, install)
                .Concat(ModDoctor.Examine(profile.GameType, install))
                .Concat(FileConflicts.Scan(profile, install))
                .Concat(CrashCatcher.Latest(profile.GameType, data) is { } crash ? new[] { CrashCatcher.Explain(crash) } : Array.Empty<ModProblem>())
                .OrderByDescending(p => p.Level).ToList());
            var list = new StackPanel { Margin = new Thickness(16) };
            if (found.Count == 0) list.Children.Add(Line("Sorun bulunmadı.", "#DCFCE7", true));
            foreach (var p in found)
            {
                list.Children.Add(Line($"{p.LevelText}: {p.Title}", p.Level == ProblemLevel.Critical ? "#FCA5A5" : "#FDE68A", true));
                list.Children.Add(Line(p.Detail, "#D1D5DB", false));
            }
            if (profile.GameType is GameType.SkyrimSE or GameType.Fallout4) list.Children.Insert(0, FixPanel(profile, install, data));
            new Window
            {
                Title = $"Mod çakışmaları — {_gameName}", Owner = this, Width = 760, Height = 560,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brush("#0E1015"),
                Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list }
            }.Show();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(this, "Tarama yapılamadı: " + ex.Message, "Mod Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            button.Content = "Çakışmaları tara";
            button.IsEnabled = true;
        }
    }

    /// <summary>Kapalı ana dosyaları açar (yedekli, geri alınabilir); sıralama hatasını LOOT düzeltir. Mod kapatmaz, silmez.</summary>
    private StackPanel FixPanel(GameProfile profile, string install, string data)
    {
        var panel = new StackPanel();
        var result = Line(string.Empty, "#D1D5DB", false);
        string? backup = null;
        Button undo = null!;
        bool Busy()
        {
            if (!BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(profile)
                && System.Diagnostics.Process.GetProcessesByName("Vortex").Length == 0) return false;
            result.Text = "Oyunu ve Vortex'i kapatıp yeniden dene.";
            return true;
        }
        var fix = MakeButton("Tek tıkla düzelt", (_, _) =>
        {
            if (Busy()) return;
            try
            {
                var (enabled, old) = ConflictScanner.EnableMasters(profile.GameType, install, data);
                backup = old ?? backup;
                undo.IsEnabled = backup != null;
                result.Text = enabled.Count == 0 ? "Açılacak kapalı ana dosya yok. Sıralama uyarısı varsa \"LOOT ile sırala\" düzeltir."
                    : $"Açıldı ve listeden doğrulandı: {string.Join(", ", enabled)}. Sıralama için \"LOOT ile sırala\".";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { result.Text = "Düzeltilemedi: " + ex.Message; }
        });
        undo = MakeButton("Geri al", (_, _) =>
        {
            if (backup == null || Busy()) return;
            try
            {
                ConflictScanner.UndoEnableMasters(profile.GameType, backup);
                result.Text = "Eski eklenti listesi geri kondu.";
                undo.IsEnabled = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { result.Text = "Geri alınamadı: " + ex.Message; }
        });
        undo.IsEnabled = false;
        var row = new WrapPanel();
        row.Children.Add(fix);
        row.Children.Add(undo);
        panel.Children.Add(row);
        panel.Children.Add(result);
        return panel;
    }

    private void RunLoot()
    {
        if (Profile is not { } profile || string.IsNullOrEmpty(InstallPath)) return;
        if (LootLauncher.Launch(profile.GameType, InstallPath, autoSort: true) is { } problem)
            MessageBox.Show(this, problem, "LOOT", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>Performans ekranındaki taramanın aynısı: yalnız okur, tam listeyi rapor dosyasına yazıp açar.</summary>
    private async Task FindEnglishAsync(Button button)
    {
        if (Profile is not { } profile || string.IsNullOrEmpty(InstallPath)) return;
        string install = InstallPath, data = AppDataRoot;
        button.IsEnabled = false;
        button.Content = "Okunuyor…";
        try
        {
            string file = Path.Combine(data, "Raporlar", $"{profile.GameType}_ingilizce_kalanlar.txt");
            var report = await Task.Run(() =>
            {
                var found = BethesdaTrTranslator.Core.Automation.LeftoverFixer.Read(profile, install, ExtraModFolders?.Invoke(), data);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, found.ToText(_gameName), new System.Text.UTF8Encoding(true));
                return found;
            });
            _notice.Text = report.All.English == 0 ? "İngilizce kalan satır bulunmadı." : $"%{report.All.TurkishPercent} Türkçe. {report.All.English:N0} satır İngilizce kalmış.";
            _notice.Visibility = Visibility.Visible;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(this, "Tarama yapılamadı: " + ex.Message, "Mod Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            button.Content = "İngilizce kalanları bul";
            button.IsEnabled = true;
        }
    }
    /// <summary>Modların İngilizce yazılarını seçilen dile çevirip ayrı bir mod klasörü üretir; oyuna ve Türkçe dosyalara dokunmaz.</summary>
    private async Task TranslateModsAsync(Button button, BethesdaTrTranslator.Core.Translation.ModLanguagePack.Language language)
    {
        if (Profile is not { } profile || string.IsNullOrEmpty(InstallPath)) return;
        string install = InstallPath, output = Path.Combine(AppDataRoot, "Diller", language.Code, profile.GameType.ToString());
        object label = button.Content;
        button.IsEnabled = false;
        button.Content = "Çevriliyor…";
        try
        {
            using var translator = new BethesdaTrTranslator.Core.Translation.LanguageTranslator(language);
            if (!await translator.CheckInternetAsync()) { _notice.Text = "Çeviri hizmetine ulaşılamadı."; return; }
            var progress = new Progress<string>(s => _notice.Text = "Çevriliyor " + s);
            _notice.Visibility = Visibility.Visible;
            var (files, lines) = await BethesdaTrTranslator.Core.Translation.ModLanguagePack.BuildAsync(profile, install, output, language, translator, progress);
            _notice.Text = files == 0 ? "Çevrilecek İngilizce mod yazısı bulunmadı." : $"{files} dosya, {lines:N0} satır çevrildi. Klasörü mod yöneticisine mod olarak ekle: {output}";
            if (files > 0) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(output) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            MessageBox.Show(this, "Çeviri yapılamadı: " + ex.Message, "Mod Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _notice.Visibility = Visibility.Visible;
            button.Content = label;
            button.IsEnabled = true;
        }
    }
    private static TextBlock Line(string text, string color, bool bold) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Brush(color),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, bold ? 10 : 2, 0, 0)
    };
}
