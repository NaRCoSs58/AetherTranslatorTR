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

        /// <summary>Sol alttaki küçük oyun geçiş düğmeleri; en çok oynanan oyun başta.</summary>
        private void BuildGameSwitcher()
        {
            try
            {
                if (GameSwitcherPanel == null || GameProfileCombo.Items.Count == 0) return;
                var play = ReadSteamPlaytimes();
                var options = GameProfileCombo.Items.OfType<GameFamilyOption>()
                    .OrderByDescending(o => play.TryGetValue(o.Family, out long v) ? v : 0).ToList();
                GameSwitcherPanel.Children.Clear();
                foreach (var opt in options)
                {
                    var family = opt.Family;
                    long mins = play.TryGetValue(family, out long pm) ? pm : 0;
                    var img = new Image
                    {
                        Width = 30, Height = 30, Stretch = Stretch.Uniform,
                        Source = new BitmapImage(new Uri("pack://application:,,,/AetherTranslatorTR;component/Assets/" + SwitcherIconUri(family)))
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    var btn = new Button
                    {
                        Content = img, Width = 38, Height = 38, Margin = new Thickness(2),
                        Padding = new Thickness(3), Cursor = System.Windows.Input.Cursors.Hand,
                        Background = Brushes.Transparent, BorderThickness = new Thickness(1),
                        ToolTip = ShortGameName(family) + (mins > 0 ? $" • {mins / 60.0:0.#} saat" : ""),
                        Tag = family
                    };
                    btn.SetResourceReference(Control.BorderBrushProperty, "BorderSubtle");
                    btn.Click += (s, _) =>
                    {
                        var target = GameProfileCombo.Items.OfType<GameFamilyOption>().FirstOrDefault(o => o.Family == family);
                        if (target != null && !ReferenceEquals(GameProfileCombo.SelectedItem, target))
                            GameProfileCombo.SelectedItem = target;
                    };
                    GameSwitcherPanel.Children.Add(btn);
                }
            }
            catch (Exception) { }
        }
    }
}
