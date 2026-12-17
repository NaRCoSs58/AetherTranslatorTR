using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BethesdaTrTranslator.App
{
    /// <summary>Canlı arka plan için resim seçici: resimleri işaretle, kendi resmini ekle. Tek resim = sabit görüntü.</summary>
    public sealed class BackgroundPickerWindow : Window
    {
        private readonly string _customDir;
        private readonly List<Uri> _all;
        private readonly HashSet<string> _selected;
        private readonly WrapPanel _grid = new() { Margin = new Thickness(8) };
        private readonly TextBlock _info = new() { Margin = new Thickness(12, 8, 12, 0), Foreground = Brushes.Gainsboro };

        /// <summary>Seçilen resimlerin URI listesi (null: değişiklik yok).</summary>
        public List<string>? Result { get; private set; }

        public BackgroundPickerWindow(IEnumerable<Uri> all, IEnumerable<string>? selected, string customDir)
        {
            _customDir = customDir;
            _all = all.ToList();
            _selected = selected == null
                ? new HashSet<string>(_all.Select(u => u.ToString()))
                : new HashSet<string>(selected);

            Title = "Arka Plan Resimleri";
            Width = 760; Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(24, 24, 28));

            var root = new DockPanel();
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Right };
            var add = new Button { Content = "Resim ekle...", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            add.Click += (_, _) => AddImages();
            var selAll = new Button { Content = "Hepsini seç", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            selAll.Click += (_, _) => { foreach (var u in _all) _selected.Add(u.ToString()); Rebuild(); };
            var ok = new Button { Content = "Kaydet", Padding = new Thickness(18, 6, 18, 6), IsDefault = true };
            ok.Click += (_, _) =>
            {
                Result = _all.Select(u => u.ToString()).Where(_selected.Contains).ToList();
                DialogResult = true;
            };
            bar.Children.Add(add); bar.Children.Add(selAll); bar.Children.Add(ok);
            DockPanel.SetDock(bar, Dock.Bottom);
            DockPanel.SetDock(_info, Dock.Top);
            root.Children.Add(bar);
            root.Children.Add(_info);
            root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _grid });
            Content = root;
            Rebuild();
        }

        private void AddImages()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Resimler|*.jpg;*.jpeg;*.png;*.bmp", Multiselect = true };
            if (dlg.ShowDialog(this) != true) return;
            Directory.CreateDirectory(_customDir);
            foreach (var f in dlg.FileNames)
            {
                string dest = Path.Combine(_customDir, Path.GetFileName(f));
                try { if (!File.Exists(dest)) File.Copy(f, dest); } catch (IOException) { continue; }
                var uri = new Uri(dest);
                if (_all.All(u => u.ToString() != uri.ToString())) _all.Add(uri);
                _selected.Add(uri.ToString());
            }
            Rebuild();
        }

        private void Rebuild()
        {
            _grid.Children.Clear();
            foreach (var uri in _all)
            {
                var img = new Image { Width = 160, Height = 90, Stretch = Stretch.UniformToFill };
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = uri;
                    bmp.DecodePixelWidth = 160;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    img.Source = bmp;
                }
                catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException) { }

                string key = uri.ToString();
                var cb = new CheckBox { Content = "Göster", Foreground = Brushes.White, IsChecked = _selected.Contains(key), Margin = new Thickness(0, 4, 0, 0) };
                cb.Checked += (_, _) => { _selected.Add(key); UpdateInfo(); };
                cb.Unchecked += (_, _) => { _selected.Remove(key); UpdateInfo(); };
                var card = new StackPanel { Margin = new Thickness(6), Width = 160 };
                card.Children.Add(img);
                card.Children.Add(cb);
                _grid.Children.Add(card);
            }
            UpdateInfo();
        }

        private void UpdateInfo() =>
            _info.Text = _selected.Count == 1
                ? "1 resim seçili: sabit resim olarak gösterilir."
                : $"{_selected.Count} resim seçili: sırayla, hareketli gösterilir. (Hiç seçim yoksa hepsi kullanılır.)";
    }
}
