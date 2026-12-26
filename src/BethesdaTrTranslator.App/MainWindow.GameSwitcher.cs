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
            GameFamily.Skyrim => "skyrim_hero.jpg",
            GameFamily.Fallout4 => "fallout4_hero.jpg",
            GameFamily.Fallout76 => "fallout76_hero.jpg",
            GameFamily.Fallout3 => "fallout3_hero.jpg",
            GameFamily.FalloutNV => "fallout_nv_hero.jpg",
            GameFamily.OblivionRemastered => "oblivion_remastered_hero.jpg",
            _ => "oblivion_classic_hero.jpg"
        };

        // Geniş resimde asıl figürün durduğu yer; küçük kart yalnız orayı gösterir.
        private static double SwitcherFocus(GameFamily family) => family switch
        {
            GameFamily.Skyrim => 0.727, GameFamily.Fallout4 => 0.53, GameFamily.Fallout76 => 0.557, GameFamily.Fallout3 => 0.668, _ => 0.5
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
            bmp.DecodePixelWidth = 900;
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
                    Text = ShortGameName(family), Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(3, 0, 3, 6)
                };
                // Resim kartın tamamını kaplar (fırça olarak): her kart aynı hücre boyunda, resim oranı farkı boşluk bırakmaz.
                // Pay kartın kendi oranı kadar geniş: boynuz, el, silah kenarda kesilmez.
                double cell = GameSwitcherPanel.ActualWidth > 40 && GameSwitcherPanel.ActualHeight > 40 ? GameSwitcherPanel.ActualWidth / GameSwitcherPanel.ActualHeight : 1.1;
                double part = Math.Min(1, Math.Clamp(cell, 1, 2) * heroSrc.PixelHeight / heroSrc.PixelWidth);
                var grid = new Grid
                {
                    Background = new ImageBrush(heroSrc)
                    {
                        Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center,
                        Viewbox = new Rect(Math.Clamp(SwitcherFocus(family) - part / 2, 0, 1 - part), 0, part, 1)
                    }
                };
                grid.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(220, 0, 0, 0), 90) });
                grid.Children.Add(label);
                var btn = new Border
                {
                    Child = grid, Margin = new Thickness(3), BorderThickness = new Thickness(2), Cursor = System.Windows.Input.Cursors.Hand,
                    HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                    ToolTip = ShortGameName(family) + (mins > 0 ? $" • {mins / 60.0:0.#} saat" : ""),
                    Tag = family
                };
                btn.SetResourceReference(Border.BorderBrushProperty, family == current?.Family ? "AccentGold" : "BorderSubtle");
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
