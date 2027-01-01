using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BethesdaTrTranslator.Core.Performance;

namespace BethesdaTrTranslator.App
{
    public partial class PerformancePanel
    {
        /// <summary>Eski sürücü penceresi: hiçbiri seçili gelmez, korunan sınıflar seçilemez, silmeden önce yedek ve onay.</summary>
        private async Task ShowOldDriversAsync()
        {
            DriversButton.IsEnabled = false;
            DriversButton.Content = "Taranıyor…";
            List<OldDrivers.Package> found;
            try { found = await Task.Run(OldDrivers.Scan); }
            catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
            {
                MessageBox.Show("Sürücüler okunamadı: " + ex.Message, "Eski sürücüler");
                return;
            }
            finally { DriversButton.IsEnabled = true; DriversButton.Content = "Eski sürücüler"; }

            var list = new StackPanel { Margin = new Thickness(16) };
            list.Children.Add(Line(found.Count == 0
                ? "Silinebilecek eski sürücü bulunamadı."
                : $"{found.Count} eski sürücü, toplam {found.Sum(p => p.Bytes) / 1048576.0:0} MB. Gri olanlar (ekran, ses, ağ, yonga, disk) korunur."));
            var boxes = new List<CheckBox>();
            foreach (var p in found.OrderBy(p => p.Protected).ThenByDescending(p => p.Bytes))
            {
                var box = new CheckBox
                {
                    Content = Line($"{p.Original} · {p.Provider} · {p.ClassName} · {p.VersionText} · {p.Bytes / 1048576.0:0.0} MB"),
                    IsEnabled = !p.Protected, Opacity = p.Protected ? 0.45 : 1, Tag = p, Margin = new Thickness(0, 6, 0, 0)
                };
                boxes.Add(box);
                list.Children.Add(box);
            }

            var delete = new Button { Content = "Yedekle ve sil", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Right, IsEnabled = false };
            foreach (var box in boxes)
                box.Click += (_, _) => delete.IsEnabled = boxes.Any(b => b.IsChecked == true);
            var root = new DockPanel();
            DockPanel.SetDock(delete, Dock.Bottom);
            root.Children.Add(delete);
            root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var window = new Window
            {
                Title = "Eski sürücüler", Content = root, Width = 780, Height = 460, Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.FromRgb(15, 20, 26))
            };

            delete.Click += async (_, _) =>
            {
                var chosen = boxes.Where(b => b.IsChecked == true).Select(b => (OldDrivers.Package)b.Tag).ToList();
                var backup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ArvelionTranslator", "SurucuYedek", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                if (MessageBox.Show(window, $"{chosen.Count} sürücü paketi önce şuraya yedeklenecek, sonra silinecek:\n{backup}\n\nWindows yönetici onayı isteyecek. Sürdürülsün mü?",
                        "Eski sürücüler", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                delete.IsEnabled = false;
                try
                {
                    var left = await Task.Run(() => { OldDrivers.BackUpAndDelete(chosen, backup); return OldDrivers.Scan(); });
                    int gone = chosen.Count(c => left.All(l => l.Published != c.Published));
                    MessageBox.Show(window, $"{gone} / {chosen.Count} paket silindi.", "Eski sürücüler");
                    window.Close();
                }
                catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
                {
                    MessageBox.Show(window, "Silinemedi: " + ex.Message, "Eski sürücüler");
                }
            };
            window.ShowDialog();
        }

        private static TextBlock Line(string text) => new() { Text = text, Foreground = Brushes.WhiteSmoke, TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
    }
}
