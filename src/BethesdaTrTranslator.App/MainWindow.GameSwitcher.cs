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

        private static string SwitcherIconUri(GameFamily family) => family switch
        {
            GameFamily.Skyrim => "music_skyrim.png",
            GameFamily.Fallout4 => "fallout4_vaultboy_icon.png",
            GameFamily.Fallout76 => "music_fo76.png",
            GameFamily.Fallout3 => "music_fo3.png",
            GameFamily.FalloutNV => "music_nv.png",
            _ => "music_oblivion.png"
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
            _ => "oblivion_hero.jpg"
        };

        /// <summary>Sol alttaki resimli oyun kartları: sayfada 4 oyun, en çok oynanan başta.</summary>
        private void BuildGameSwitcher()
        {
            try
            {
                if (GameSwitcherPanel == null || GameProfileCombo.Items.Count == 0) return;
                _switcherPlay = ReadSteamPlaytimes();
                _switcherOptions = GameProfileCombo.Items.OfType<GameFamilyOption>()
                    .OrderByDescending(o => _switcherPlay.TryGetValue(o.Family, out long v) ? v : 0).ToList();
                _switcherPage = 0;
                SizeChanged -= SwitcherWindowSizeChanged; SizeChanged += SwitcherWindowSizeChanged;
                RenderGameSwitcher();
            }
            catch (Exception) { }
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

        private void RenderGameSwitcher()
        {
            GameSwitcherPanel.Children.Clear();
            bool multi = _switcherOptions.Count > SwitcherPageSize;
            GameSwitcherPrev.Visibility = GameSwitcherNext.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
            var current = GameProfileCombo.SelectedItem as GameFamilyOption;
            // Pencere yüksekliğine göre kart boyu: soldaki boşluğu doldurur.
            double cardH = Math.Clamp(150 + (ActualHeight - 966) / 2.0, 90, 280);
            foreach (var opt in _switcherOptions.Skip(_switcherPage * SwitcherPageSize).Take(SwitcherPageSize))
            {
                var family = opt.Family;
                long mins = _switcherPlay.TryGetValue(family, out long pm) ? pm : 0;
                var hero = new Image
                {
                    Stretch = Stretch.UniformToFill,
                    Source = new BitmapImage(new Uri("pack://application:,,,/AetherTranslatorTR;component/Assets/" + SwitcherHeroUri(family)))
                };
                RenderOptions.SetBitmapScalingMode(hero, BitmapScalingMode.HighQuality);
                var label = new TextBlock
                {
                    Text = ShortGameName(family), Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(3, 0, 3, 6)
                };
                var shade = new Border
                {
                    Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(220, 0, 0, 0), 90)
                };
                var grid = new Grid { Height = cardH };
                grid.Children.Add(hero); grid.Children.Add(shade); grid.Children.Add(label);
                var btn = new Button
                {
                    Content = grid, Margin = new Thickness(3), Padding = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                    Background = Brushes.Transparent, BorderThickness = new Thickness(family == current?.Family ? 2 : 1),
                    ToolTip = ShortGameName(family) + (mins > 0 ? $" • {mins / 60.0:0.#} saat" : ""),
                    Tag = family
                };
                btn.SetResourceReference(Control.BorderBrushProperty, family == current?.Family ? "AccentGold" : "BorderSubtle");
                btn.Click += (s, _) =>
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