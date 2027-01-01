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

    private static TextBlock Line(string text, string color, bool bold) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Brush(color),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, bold ? 10 : 2, 0, 0)
    };
}
