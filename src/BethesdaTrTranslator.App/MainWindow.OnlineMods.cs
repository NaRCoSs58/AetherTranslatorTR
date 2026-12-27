using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App
{
    // Fallout 76 ekranı: Mod Organizer yerine Quick Configuration, yardımcı modların çevirisi.
    public partial class MainWindow
    {
        private bool _onlineGame, _onlineModsBusy;

        private string OnlineModBackupRoot => Path.Combine(ModBackupRoot, "Fallout76");

        private void ApplyManagerNames(bool online)
        {
            _onlineGame = online;
            string managers = online ? "Quick Configuration / Vortex" : "MO2 / Vortex";
            InstallBoxTitle.Text = $"Kurulum Yöntemi & Dil ({managers} / Manuel)";
            FirstManagerItem.Content = online ? "Quick Configuration" : "Mod Organizer 2";
            IncludeModsText.Text = online
                ? "Modları da Türkçe yap (Quick Configuration / Vortex) — yardımcı modlar çevrilir, hile modlarına dokunulmaz"
                : "Modları da Türkçe yap (MO2 / Vortex / Data) — küçük dosyalar yedeklenip değiştirilir, büyükler doğrudan yazılır";
            ChkIncludeMods.ToolTip = online
                ? "Yazısı olan yardımcı modlar MODLARI ÇEVİR düğmesiyle Türkçe olur. Önce yedek alınır."
                : "MO2 / Vortex ve Data klasöründeki modların eklenti, betik ve MCM metinleri çevrilir. Modların kendi dosyalarına dokunulmaz; çeviri ayrı bir mod olarak üretilir.";
            BtnModLibrary.ToolTip = $"{(online ? "Quick Configuration / Vortex" : "Vortex / MO2")} ile kurulu modları görselleriyle, sürüm ve güncelleme durumuyla göster. Mod klasörü eklemek de buradan.";
            BtnStartMods.ToolTip = online
                ? "Yazısı olan yardımcı modları çevirir. Hile modları atlanır."
                : "Sadece modların eklenti/betik/MCM metinlerini çevirir; oyun çevirisinden ayrıdır.";
            InstallModeCombo_SelectionChanged(InstallModeCombo, null!);
        }

        private void UpdateOnlineManagerStatus(GameProfile profile)
        {
            string install = _currentGame?.InstallPath ?? string.Empty;
            var mods = install.Length > 0 ? ModManagerLocator.Discover(profile, install) : new();
            int quick = mods.Count(m => m.Manager == OnlineMods.Manager), vortex = mods.Count(m => m.Manager == "Vortex");
            bool hasQuick = install.Length > 0 && OnlineMods.HasQuickConfiguration(install);
            ModManagerStatusText.Text = (hasQuick, vortex > 0) switch
            {
                (true, true) => $"Algılandı: Quick Configuration ({quick} etkin mod) + Vortex ({vortex} etkin mod).",
                (true, false) => $"Algılandı: Quick Configuration ({quick} etkin mod).",
                (false, true) => $"Algılandı: Vortex ({vortex} etkin mod).",
                _ => "Quick Configuration ya da Vortex ile kurulu mod bulunamadı."
            };
            if (quick == 0 || vortex > 0) return;
            bool before = _loadingManagerPref;
            _loadingManagerPref = true; // seçim yalnız gösterilir, kaydedilmiş tercih değişmez
            try { CmbManagerKind.SelectedIndex = 0; } finally { _loadingManagerPref = before; }
        }

        private async Task ShowOnlineModsAsync(GameProfile profile, GameDetectionResult game)
        {
            var extra = _extraModFolders.ToList();
            var verdicts = await Task.Run(() => ModManagerLocator.Discover(profile, game.InstallPath, extra).Select(m => OnlineMods.Decide(m.Name, m.Directory)).ToList());
            if (!_isClosing && ReferenceEquals(_currentGame, game)) ModScanSummaryText.Text = OnlineSummary(verdicts);
        }

        private static string OnlineSummary(System.Collections.Generic.List<ModTranslationDecision> verdicts)
        {
            if (verdicts.Count == 0) return "Etkin mod bulunamadı.";
            int todo = verdicts.Count(v => v.ShouldTranslate), cheats = verdicts.Count(v => v.Verdict.StartsWith("HİLE", StringComparison.Ordinal));
            return $"{verdicts.Count} etkin mod: {todo} çevrilecek, {cheats} hile modu atlanır, {verdicts.Count - todo - cheats} modda çevrilecek yazı yok.";
        }

        private async Task TranslateOnlineModsAsync(GameProfile profile, string install)
        {
            if (_onlineModsBusy) return;
            _onlineModsBusy = true;
            (TranslationJobCard Card, IDisposable Turn)? turn = null;
            bool finished = false;
            string work = Path.Combine(_appDataRoot, "Gecici", "Fallout76Mod_" + Guid.NewGuid().ToString("N"));
            try
            {
                var extra = _extraModFolders.ToList();
                var mods = await Task.Run(() => ModManagerLocator.Discover(profile, install, extra)
                    .Where(m => ModSelectionStore.Allows(m.Directory, m.Directory)).Select(m => (Mod: m, Decision: OnlineMods.Decide(m.Name, m.Directory))).ToList());
                string summary = OnlineSummary(mods.Select(m => m.Decision).ToList());
                AppendLog("Fallout 76 modları: " + summary);
                var todo = mods.Where(m => m.Decision.ShouldTranslate).Select(m => m.Mod).ToList();
                if (todo.Count == 0)
                {
                    MessageBox.Show(summary + "\n\nHangi modun neden atlandığı Mod Kütüphanesi'nde yazar.", "Fallout 76 Modları", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (ModAutoTranslator.IsGameRunning(profile))
                {
                    MessageBox.Show("Fallout 76 açık. Oyunu kapatınca modlar çevrilebilir.", "Fallout 76 Modları", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (MessageBox.Show("Çevrilecek yardımcı modlar:\n" + string.Join("\n", todo.Take(15).Select(m => "• " + m.Name)) + (todo.Count > 15 ? $"\n… ve {todo.Count - 15} mod daha" : "") +
                        "\n\nÖnce yedek alınır, yalnız bu modların yazıları değişir. Fallout 76 çevrim içi bir oyundur ve Bethesda mod desteği vermez; risk düşük görünür ama sıfır değildir.\n\nDevam edilsin mi?",
                        "Fallout 76 Modları", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

                BtnStartMods.IsEnabled = false;
                turn = await EnterOnlineTurnAsync("Fallout 76 — Mod Çevirisi");
                if (turn == null) return;
                var glossary = new TurkishGlossary();
                var targets = new System.Collections.Generic.List<ModInPlaceTarget>();
                int lines = 0;
                await Task.Run(() => glossary.LoadEmbeddedForFamily(GameFamily.Fallout76));
                foreach (var mod in todo)
                {
                    AppendLog($"Fallout 76: {mod.Name} çevriliyor…");
                    turn.Value.Card.Detail = $"{mod.Name} çevriliyor…";
                    turn.Value.Card.Percentage = 95.0 * todo.IndexOf(mod) / todo.Count;
                    var (files, count) = await Task.Run(() => OnlineMods.PrepareAsync(mod, Path.Combine(work, targets.Count.ToString()), glossary,
                        texts => _onlineTranslator.TranslateBatchAsync(texts, _autoModCts.Token), _autoModCts.Token));
                    targets.AddRange(files);
                    lines += count;
                }
                if (targets.Count == 0) { turn.Value.Turn.Dispose(); MessageBox.Show("Yazılar çevrilemedi. İnternet bağlantısını denetleyip yeniden dene.", "Fallout 76 Modları", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                if (ModAutoTranslator.IsGameRunning(profile)) { turn.Value.Turn.Dispose(); MessageBox.Show("Çeviri sürerken oyun açıldı; hiçbir dosya değiştirilmedi.", "Fallout 76 Modları", MessageBoxButton.OK, MessageBoxImage.Information); return; }
                var result = await Task.Run(() => ModInPlaceWriter.Apply(targets, OnlineModBackupRoot, GameType.Fallout76));
                foreach (string message in result.Messages.Take(10)) AppendLog("Fallout 76: " + message);
                string done = $"{result.Replaced} dosyada {lines} satır Türkçe oldu.";
                AppendLog("Fallout 76 modları: " + done);
                turn.Value.Card.Detail = done;
                turn.Value.Turn.Dispose();
                finished = true;
                MessageBox.Show(done + (todo.Any(m => m.Manager == OnlineMods.Manager) ? "\n\nOyunda görünmesi için Quick Configuration'da \"Deploy\" düğmesine bas." : "") + "\nGeri almak için \"Modları Kurtar\" düğmesini kullan.", "Fallout 76 Modları", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or System.Net.Http.HttpRequestException)
            {
                turn?.Turn.Dispose();
                AppendLog("Fallout 76 modları çevrilemedi: " + ex.Message);
                MessageBox.Show(ex.Message, "Fallout 76 Modları", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                _onlineModsBusy = false;
                if (turn is { } t) LeaveOnlineTurn(t, finished);
                if (!_isClosing) UpdateTranslationControlAvailability();
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
