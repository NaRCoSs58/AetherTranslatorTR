using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.App
{
    /// <summary>Oyunu doğru yerden başlatma: Mod Organizer 2, Vortex, script yükleyicisi, Quick Configuration ya da normal.</summary>
    public partial class PerformancePanel
    {
        private int _launchRun;
        private bool _launchLoading, _measuring;

        internal event Action<GameProfile, string, LaunchChoice>? PlayRequested;
        internal Func<string, IReadOnlyList<string>>? ExtraModFolders;

        internal void ShowPlayNote(string text) => FpsDetail.Text = CompareNote.Text = AutoStatus.Text = text;

        private async Task ShowLaunchAsync()
        {
            if (GameCombo.SelectedItem is not Option o) return;
            int run = ++_launchRun;
            foreach (var b in new[] { PlayButton, ComparePlayButton, AutoPlayButton }) { b.Content = $"Başlat: {o.Label}"; b.IsEnabled = false; }
            var extra = ExtraModFolders?.Invoke(o.Path) ?? Array.Empty<string>();
            List<LaunchChoice> choices;
            try { choices = await Task.Run(() => GameLauncher.Choices(o.Profile, o.Path, extra)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { choices = new() { new(LaunchKind.Normal, "Okunamadı", "", "", "", "Oyun klasörü okunamadı: " + ex.Message) }; }
            if (run != _launchRun) return;
            _launchLoading = true;
            LaunchCombo.ItemsSource = choices;
            LaunchCombo.SelectedItem = (_settings.Launch.TryGetValue(o.Profile.GameType.ToString(), out var kind) ? choices.FirstOrDefault(c => c.Kind == kind && c.Problem == null) : null) ?? choices[0];
            _launchLoading = false;
            LaunchCombo.IsEnabled = choices.Count > 1;
            foreach (var b in new[] { PlayButton, ComparePlayButton, AutoPlayButton }) b.IsEnabled = true;
            DescribeLaunch();
        }

        private void DescribeLaunch()
        {
            if (!_measuring && LaunchCombo.SelectedItem is LaunchChoice c) FpsDetail.Text = c.Problem ?? "Önce FPS ölçümü açılır (Windows izin sorar), sonra oyun başlar.";
        }

        private void ChooseLaunch()
        {
            if (_launchLoading || GameCombo.SelectedItem is not Option o || LaunchCombo.SelectedItem is not LaunchChoice c) return;
            string game = o.Profile.GameType.ToString();
            if (LaunchCombo.SelectedIndex == 0) _settings.Launch.Remove(game); else _settings.Launch[game] = c.Kind; // ilk sıra en uygunudur, sabitlenmez
            _settings.Save(_root);
            DescribeLaunch();
        }

        private void Play()
        {
            if (GameCombo.SelectedItem is Option o && LaunchCombo.SelectedItem is LaunchChoice c) PlayRequested?.Invoke(o.Profile, o.Path, c);
        }
    }
}