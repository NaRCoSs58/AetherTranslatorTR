using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App
{
    // Fallout 76'nın Türkçesi: kurma, kaldırma ve arka planda sessizce güncel tutma. Bildirim çıkmaz; yalnız günlüğe yazılır.
    public partial class MainWindow
    {
        private const int OnlineLinesPerRound = 2000;
        private bool _onlineBusy;
        private DateTime _onlineTranslated;

        private async Task InstallOnlineTurkishAsync(string install)
        {
            if (_onlineBusy) return;
            string? patch = OnlineTurkish.FindPatch(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            if (patch == null && !OnlineTurkish.HasMemory(_appDataRoot))
            {
                var pick = new Microsoft.Win32.OpenFileDialog { Title = "Fallout 76 Türkçe metin yamasını seç", Filter = "Türkçe yama (*.zip;*.ba2)|*.zip;*.ba2" };
                if (pick.ShowDialog(this) != true) return;
                patch = pick.FileName;
            }
            var answer = MessageBox.Show(
                "Fallout 76 çevrim içi bir oyundur. Bethesda mod ve üçüncü taraf dosyaları desteklemez; yalnız metin değiştirmenin riski düşük görünür ama sıfır değildir.\n\n" +
                "Data\\strings klasörüne Türkçe metin yazılır ve oyunun resmî metin arşivi (SeventySix - Localization.ba2) Türkçesiyle değiştirilir. Özgün dosyalar saklanır, yamayı kaldırınca geri gelir. Modlarda yalnız Türkçeyi bozan eski metin tabloları düzeltilir.\n\n" +
                (patch == null ? "" : $"Kaynak yama: {Path.GetFileName(patch)}\n\n") + "Türkçe yama kurulsun mu?",
                "Fallout 76 Türkçe Yama", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;
            _onlineBusy = true;
            (TranslationJobCard Card, IDisposable Turn)? work = null;
            bool done = false;
            try
            {
                work = await EnterOnlineTurnAsync("Fallout 76");
                if (work == null) return;
                AppendLog("Fallout 76: Türkçe metinler hazırlanıyor…");
                var report = await Task.Run(() =>
                {
                    if (patch != null) OnlineTurkish.Learn(install, _appDataRoot, patch);
                    return OnlineTurkish.Install(install, _appDataRoot, replaceArchive: true);
                });
                string pack = await Task.Run(() => OnlineTurkish.BuildPack(install, _appDataRoot));
                AppendLog($"Fallout 76: menü yazıları ve Türkçe harfler oyuna kondu. Terminal oyunlarının yazı tipi için isteğe bağlı paket: {pack}.");
                _onlineTranslated = default;
                AppendLog($"Fallout 76: Türkçe yama kuruldu; çevrilecek yazıların %{report.Texts.Percent:0.0}'i Türkçe. {report.Lines:N0} satır: {report.Texts}. Kalan {report.Waiting.Count:N0} yazı arka planda çevrilecek; oyun güncellenince yama kendiliğinden yenilenir.");
                work.Value.Card.Detail = $"Yazıların %{report.Texts.Percent:0.0}'i Türkçe; kalan {report.Waiting.Count:N0} yazı arka planda çevrilecek.";
                done = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
            {
                work?.Turn.Dispose(); // pencere açık kalsa da sıradaki oyun başlar
                AppendLog("Fallout 76: yama kurulamadı: " + ex.Message);
                MessageBox.Show(ex.Message, "Fallout 76 Türkçe Yama", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { _onlineBusy = false; if (work is { } w) LeaveOnlineTurn(w, done); }
        }

        private async Task RemoveOnlineTurkishAsync(string install)
        {
            if (_onlineBusy) { AppendLog("Fallout 76: arka plandaki iş bitince yeniden dene."); return; }
            if (!OnlineTurkish.IsInstalled(_appDataRoot)) { MessageBox.Show("Bu programla kurulmuş bir Fallout 76 Türkçe yaması yok.", "Fallout 76", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (MessageBox.Show("Fallout 76 metinleri Türkçe yamadan önceki hâline dönsün mü?", "Fallout 76 Türkçe Yamayı Kaldır", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            _onlineBusy = true;
            try { int n = await Task.Run(() => { OnlineCovers.Disable(install, _appDataRoot); return OnlineTurkish.Remove(install, _appDataRoot); }); AppendLog($"Fallout 76: {n} metin dosyası yamadan önceki hâline döndü."); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MessageBox.Show(ex.Message, "Fallout 76", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { _onlineBusy = false; }
        }

        /// <summary>
        /// Oyun izleme turunda çağrılır. Değişiklik yoksa yalnız dosya tarihine bakar. Herhangi bir oyun açıkken ne çeviri yapılır ne dosya yazılır:
        /// arkada çalışan çeviri oyunu yavaşlatıyordu (27.12.2026).
        /// </summary>
        private async Task KeepOnlineTurkishAsync(string install, bool running)
        {
            if (_onlineBusy || _isClosing || App.IsPreview || running || !OnlineTurkish.IsInstalled(_appDataRoot)) return;
            _onlineBusy = true;
            var stop = _onlineCts = new CancellationTokenSource();
            try
            {
                var (result, report) = await Task.Run(() => OnlineTurkish.Keep(install, _appDataRoot, force: _onlineFresh));
                if (result == OnlineTurkish.KeepResult.Renewed)
                {
                    AppendLog($"Fallout 76: Türkçe metinler oyunun güncel sürümüne göre yenilendi (%{report!.Texts.Percent:0.0}; {report.Texts}).");
                    if (report.ArchiveUpdated) AppendLog("Fallout 76 UYARI: oyun metin dosyasını güncellemiş. Eski yama üstüne yazılmadı; dosya yeni özgünden yeniden üretildi.");
                    if (!_onlineFresh) _onlineTranslated = default; // oyun güncellendi: yeni satırlar beklemeden çevrilir
                    _onlineFresh = false;
                }
                if (result == OnlineTurkish.KeepResult.Busy) return;
                if (await Task.Run(() => OnlineCovers.Keep(install, _appDataRoot))) AppendLog("Fallout 76: Türkçe dergi kapakları Quick Configuration listesinde hazır; Deploy deyince oyuna girer.");
                if (_translationJobs.Count > 0 || DateTime.UtcNow - _onlineTranslated < TimeSpan.FromMinutes(30)) return;
                _onlineTranslated = DateTime.UtcNow;
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedForFamily(GameFamily.Fallout76);
                using var translator = new KeylessOnlineTranslator();
                int count = await Task.Run(() => OnlineTurkish.TranslateWaitingAsync(install, _appDataRoot, translator, OnlineLinesPerRound, glossary, stop.Token));
                if (count > 0) { _onlineFresh = true; _onlineTranslated = default; } // sıradaki tur beklemeden gelir, bitince yarım saatte bire iner
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Net.Http.HttpRequestException or OperationCanceledException)
            { _onlineTranslated = DateTime.UtcNow; } // Steam dosyayı yazıyor ya da internet yok: sonraki turda denenir
            finally { _onlineCts = null; _onlineBusy = false; }
        }

        private CancellationTokenSource? _onlineCts;
        private bool _onlineFresh; // hafızada oyuna henüz yazılmamış yeni çeviri var
    }
}
