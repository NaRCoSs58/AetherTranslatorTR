using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App
{
    public partial class PerformancePanel
    {
        /// <summary>Seçili oyunun bir satırını bulup elle düzeltme penceresi.</summary>
        private void ShowLineFix()
        {
            if (GameCombo.SelectedItem is not Option o) return;
            var family = GameCatalog.GetFamily(o.Profile.GameType);
            var cache = GameDataIsolation.GetTranslationCachePath(o.Profile.GameType, o.Path);

            var search = new TextBox { Height = 28, VerticalContentAlignment = VerticalAlignment.Center };
            var find = new Button { Content = "Bul", Padding = new Thickness(18, 4, 18, 4), Margin = new Thickness(8, 0, 0, 0), IsDefault = true };
            var results = new ListBox { DisplayMemberPath = "Source", Margin = new Thickness(0, 10, 0, 10) };
            ScrollViewer.SetHorizontalScrollBarVisibility(results, ScrollBarVisibility.Disabled);
            var source = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Height = 66, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var target = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 66, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var save = new Button { Content = "Kaydet", Padding = new Thickness(18, 5, 18, 5), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0), IsEnabled = false };
            var status = Line("İngilizce ya da Türkçe bir parça yazıp Bul'a bas. Düzeltme, yama yeniden kurulunca oyuna girer.");

            var top = new DockPanel();
            DockPanel.SetDock(find, Dock.Right);
            top.Children.Add(find);
            top.Children.Add(search);
            var bottom = new StackPanel();
            bottom.Children.Add(Line("İngilizce"));
            bottom.Children.Add(source);
            bottom.Children.Add(Line("Türkçe"));
            bottom.Children.Add(target);
            bottom.Children.Add(save);
            bottom.Children.Add(status);
            var root = new DockPanel { Margin = new Thickness(16) };
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(top);
            root.Children.Add(bottom);
            root.Children.Add(results);

            find.Click += async (_, _) =>
            {
                if (search.Text.Trim().Length < 2) { status.Text = "En az iki harf yaz."; return; }
                try
                {
                    find.IsEnabled = false;
                    status.Text = "Aranıyor…";
                    var text = search.Text.Trim();
                    var lines = await System.Threading.Tasks.Task.Run(() => LineFixes.Search(cache, family, text));
                    results.ItemsSource = lines;
                    status.Text = lines.Count == 0 ? "Bu oyunun çeviri hafızasında bulunamadı." : $"{lines.Count} satır.";
                }
                catch (Exception ex) when (ex is IOException or Microsoft.Data.Sqlite.SqliteException) { status.Text = "Aranamadı: " + ex.Message; }
                finally { find.IsEnabled = true; }
            };
            results.SelectionChanged += (_, _) =>
            {
                var line = results.SelectedItem as LineFixes.Line;
                source.Text = line?.Source ?? "";
                target.Text = line?.Translation ?? "";
                save.IsEnabled = line != null;
            };
            save.Click += (_, _) =>
            {
                if (results.SelectedItem is not LineFixes.Line line || target.Text.Trim().Length == 0) return;
                try
                {
                    LineFixes.Save(family, line.Source, target.Text);
                    status.Text = "Kaydedildi. Oyuna girmesi için bu oyunun yamasını yeniden kur.";
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "Kaydedilemedi: " + ex.Message; }
            };

            new Window
            {
                Title = "Satır düzelt · " + o.Label, Content = root, Width = 780, Height = 560, Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.FromRgb(15, 20, 26))
            }.ShowDialog();
        }
    }
}
