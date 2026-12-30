using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32;

namespace BethesdaTrTranslator.App
{
    public partial class MainWindow
    {
        private static string ShortGameName(GameFamily family) => family switch
        {
            GameFamily.Skyrim => "Skyrim",
            GameFamily.Fallout4 => "Fallout 4",
            GameFamily.Fallout76 => "Fallout 76",
            GameFamily.Fallout3 => "Fallout 3",
            GameFamily.FalloutNV => "Fallout: New Vegas",
            GameFamily.OblivionClassic => "Oblivion",
            GameFamily.OblivionRemastered => "Oblivion Remastered",
            _ => family.ToString()
        };

        private static readonly Dictionary<GameFamily, string[]> SteamAppIds = new()
        {
            [GameFamily.Skyrim] = new[] { "489830", "72850", "611670" },
            [GameFamily.Fallout4] = new[] { "377160", "611660" },
            [GameFamily.Fallout76] = new[] { "1151340" },
            [GameFamily.Fallout3] = new[] { "22300", "22370" },
            [GameFamily.FalloutNV] = new[] { "22380" },
            [GameFamily.OblivionClassic] = new[] { "22330", "22320" },
            [GameFamily.OblivionRemastered] = new[] { "2623190" }
        };

        /// <summary>Steam'deki oyun süresi (dakika), oyun ailesi başına. Okunamazsa boş.</summary>
        private static Dictionary<GameFamily, long> ReadSteamPlaytimes()
        {
            var result = new Dictionary<GameFamily, long>();
            try
            {
                string? steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (string.IsNullOrEmpty(steam)) return result;
                string userdata = Path.Combine(steam, "userdata");
                if (!Directory.Exists(userdata)) return result;
                var minutes = new Dictionary<string, long>();
                foreach (string cfg in Directory.GetFiles(userdata, "localconfig.vdf", SearchOption.AllDirectories))
                {
                    string text;
                    try { text = File.ReadAllText(cfg); } catch (IOException) { continue; }
                    foreach (var kv in SteamAppIds)
                        foreach (string id in kv.Value)
                        {
                            var m = Regex.Match(text, "\"" + id + "\"\\s*\\{[^{}]*?\"Playtime\"\\s*\"(\\d+)\"", RegexOptions.Singleline);
                            if (m.Success && long.TryParse(m.Groups[1].Value, out long v))
                                minutes[id] = Math.Max(minutes.TryGetValue(id, out long o) ? o : 0, v);
                        }
                }
                foreach (var kv in SteamAppIds)
                    result[kv.Key] = kv.Value.Sum(id => minutes.TryGetValue(id, out long v) ? v : 0);
            }
            catch (Exception) { }
            return result;
        }

        private List<GameFamilyOption> _switcherOptions = new();
        private Dictionary<GameFamily, long> _switcherPlay = new();
        private int _switcherPage;
        private const int SwitcherPageSize = 4;

        private static string SwitcherHeroUri(GameFamily family) => family switch
        {
            GameFamily.Skyrim => "kutu_skyrim.jpg",
            GameFamily.Fallout4 => "kutu_fallout4.jpg",
            GameFamily.Fallout76 => "kutu_fallout76.jpg",
            GameFamily.Fallout3 => "kutu_fallout3.jpg",
            GameFamily.FalloutNV => "kutu_fallout_nv.jpg",
            GameFamily.OblivionRemastered => "kutu_oblivion_remastered.jpg",
            _ => "kutu_oblivion.jpg"
        };

        /// <summary>Seçilen ya da üstüne gelinen kartın yazısı oyunun kendi rengini alır.</summary>
        private static Color SwitcherColor(GameFamily family) => family switch
        {
            GameFamily.Skyrim => Color.FromRgb(0xA9, 0xC4, 0xD8),
            GameFamily.Fallout4 => Color.FromRgb(0x3F, 0x8E, 0xE8),
            GameFamily.Fallout76 => Color.FromRgb(0xF6, 0xD0, 0x52),
            GameFamily.Fallout3 => Color.FromRgb(0x8F, 0xC2, 0x7A),
            GameFamily.FalloutNV => Color.FromRgb(0xFF, 0x8A, 0x2B),
            GameFamily.OblivionRemastered => Color.FromRgb(0xE0, 0x36, 0x2C),
            _ => Color.FromRgb(0xD8, 0xBC, 0x78)
        };

        /// <summary>Sol alttaki resimli oyun kartları: sayfada 4 oyun, en çok oynanan başta.</summary>
        private void BuildGameSwitcher()
        {
            try
            {
                if (GameSwitcherPanel == null || GameProfileCombo.Items.Count == 0) return;
                // Steam localconfig.vdf taraması (özyinelemeli dizin + büyük dosya regex) UI'ı dondurmasın:
                // önce mevcut/önbellek süreleriyle çiz, sonra arka planda oku ve yeniden sırala.
                if (_steamPlaytimeCache != null) _switcherPlay = _steamPlaytimeCache;
                _switcherOptions = GameProfileCombo.Items.OfType<GameFamilyOption>()
                    .OrderByDescending(o => _switcherPlay.TryGetValue(o.Family, out long v) ? v : 0).ToList();
                _switcherPage = 0;
                SizeChanged -= SwitcherWindowSizeChanged; SizeChanged += SwitcherWindowSizeChanged;
                RenderGameSwitcher();
                if (_steamPlaytimeCache == null && !_steamPlaytimeLoading)
                    _ = LoadSteamPlaytimesAsync();
            }
            catch (Exception) { }
        }

        private static Dictionary<GameFamily, long>? _steamPlaytimeCache;
        private bool _steamPlaytimeLoading;

        private async System.Threading.Tasks.Task LoadSteamPlaytimesAsync()
        {
            _steamPlaytimeLoading = true;
            try
            {
                var play = await System.Threading.Tasks.Task.Run(ReadSteamPlaytimes);
                _steamPlaytimeCache = play;
                if (_isClosing || GameSwitcherPanel == null) return;
                _switcherPlay = play;
                _switcherOptions = GameProfileCombo.Items.OfType<GameFamilyOption>()
                    .OrderByDescending(o => _switcherPlay.TryGetValue(o.Family, out long v) ? v : 0).ToList();
                RenderGameSwitcher();
            }
            catch (Exception) { }
            finally { _steamPlaytimeLoading = false; }
        }

        private void SwitcherWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Math.Abs(e.NewSize.Height - e.PreviousSize.Height) > 1) RenderGameSwitcher();
        }

        private void GameSwitcherPage_Click(object sender, RoutedEventArgs e)
        {
            int dir = int.Parse((string)((Button)sender).Tag);
            int pages = Math.Max(1, (_switcherOptions.Count + SwitcherPageSize - 1) / SwitcherPageSize);
            _switcherPage = (_switcherPage + dir + pages) % pages;
            RenderGameSwitcher();
        }

        private static readonly Dictionary<string, BitmapImage> SwitcherArtCache = new();

        /// <summary>Küçük kart resmi: 480 px çözülür ve saklanır (tam boy resim her tıklamada yeniden çözülüp takılma yapıyordu).</summary>
        private static BitmapImage SwitcherArt(string file)
        {
            if (SwitcherArtCache.TryGetValue(file, out var cached)) return cached;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri("pack://application:,,,/AetherTranslatorTR;component/Assets/" + file);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return SwitcherArtCache[file] = bmp;
        }

        private void RenderGameSwitcher()
        {
            GameSwitcherPanel.Children.Clear();
            bool multi = _switcherOptions.Count > SwitcherPageSize;
            GameSwitcherPrev.Visibility = GameSwitcherNext.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
            var current = GameProfileCombo.SelectedItem as GameFamilyOption;
            foreach (var opt in _switcherOptions.Skip(_switcherPage * SwitcherPageSize).Take(SwitcherPageSize))
            {
                var family = opt.Family;
                long mins = _switcherPlay.TryGetValue(family, out long pm) ? pm : 0;
                var heroSrc = SwitcherArt(SwitcherHeroUri(family));
                var label = new TextBlock
                {
                    Text = family == GameFamily.OblivionClassic ? "Oblivion\nClassic" : family == GameFamily.OblivionRemastered ? "Oblivion\nRemastered" : family == GameFamily.FalloutNV ? "New Vegas" : ShortGameName(family),
                    Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(3, 0, 3, 6)
                };
                // Resimler kart için kare hazırlandı: figür ortada ve bütün, resim kartı boşluksuz doldurur.
                var grid = new Grid { Background = new ImageBrush(heroSrc) { Stretch = Stretch.UniformToFill } };
                RenderOptions.SetBitmapScalingMode(grid, BitmapScalingMode.HighQuality);
                grid.Children.Add(new Border { Background = new LinearGradientBrush(new GradientStopCollection { new(Colors.Transparent, 0.55), new(Color.FromArgb(215, 0, 0, 0), 1) }, 90) });
                grid.Children.Add(label);
                bool selected = family == current?.Family;
                Color own = SwitcherColor(family);
                var frame = new GameFrame(selected ? 3.5 : 2) { Opacity = selected ? 1 : 0.75, Plain = own };
                grid.Children.Add(frame);
                var btn = new Border
                {
                    Child = grid, Margin = new Thickness(3, 5, 3, 3), Cursor = System.Windows.Input.Cursors.Hand,
                    HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                    ToolTip = ShortGameName(family) + (mins > 0 ? $" • {mins / 60.0:0.#} saat" : ""),
                    Tag = family
                };
                // Seçili oyunun adı sarı: oyun rengi (Fallout 4'te mavi) kendi kapağının üstünde okunmuyor.
                if (selected)
                {
                    label.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD8, 0x4A));
                    label.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Opacity = 1 };
                }
                else
                {
                    btn.MouseEnter += (_, _) => { frame.Opacity = 1; frame.Thickness = 3; btn.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = own, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.8 }; };
                    btn.MouseLeave += (_, _) => { frame.Opacity = 0.75; frame.Thickness = 2; btn.Effect = null; };
                }
                btn.MouseLeftButtonUp += (s, _) =>
                {
                    var target = GameProfileCombo.Items.OfType<GameFamilyOption>().FirstOrDefault(o => o.Family == family);
                    if (target != null && !ReferenceEquals(GameProfileCombo.SelectedItem, target))
                        GameProfileCombo.SelectedItem = target;
                    RenderGameSwitcher();
                };
                GameSwitcherPanel.Children.Add(btn);
            }
        }
    }
}
