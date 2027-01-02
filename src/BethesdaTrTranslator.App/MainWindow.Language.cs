using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App
{
    public partial class MainWindow
    {
        // Hedef dil: Türkçe tam, Rusça yalnız mod menü yazıları. Otomatikte program dili izlenir; hedefi olmayan dilde Türkçe.
        private static readonly string[] Targets = { "tr", "ru" };

        private string TargetLanguage
        {
            get
            {
                string code = UiTexts.Default.Resolve(_userSettings.TargetLanguageCode == UiTexts.Auto ? _userSettings.ApplicationLanguageCode : _userSettings.TargetLanguageCode,
                    UiLanguage.Windows ?? CultureInfo.CurrentUICulture);
                return Targets.Contains(code) ? code : "tr";
            }
        }

        private void StartLanguage()
        {
            UiLanguage.Start(App.IsPreview ? App.PreviewLanguage : _userSettings.ApplicationLanguageCode);
            FillLanguageLists();
        }

        private void FillLanguageLists()
        {
            Fill(ApplicationLanguageCombo, _userSettings.ApplicationLanguageCode, _ => true);
            Fill(TargetLanguageCombo, _userSettings.TargetLanguageCode, c => c == UiTexts.Auto || Targets.Contains(c));
            void Fill(ComboBox box, string selected, Func<string, bool> allow)
            {
                box.Items.Clear();
                foreach (var (code, name) in UiLanguage.Choices().Where(c => allow(c.Code)))
                    box.Items.Add(new ComboBoxItem { Content = box == TargetLanguageCombo && code == "ru" ? name + " (yalnız mod menüleri)" : name, Tag = code });
                box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == selected.Split('-')[0]) ?? box.Items[0];
            }
        }

        private static string PickedLanguage(ComboBox box, string current) => (box.SelectedItem as ComboBoxItem)?.Tag as string ?? current;

        private void BtnLanguage_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (var (code, name) in UiLanguage.Choices())
            {
                var item = new MenuItem { Header = name, IsChecked = code == _userSettings.ApplicationLanguageCode.Split('-')[0] };
                item.Click += (_, _) =>
                {
                    try { _userSettings = _userSettingsStore.SaveLanguages(code, _userSettings.TargetLanguageCode); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
                    { MessageBox.Show("Ayarlar kaydedilemedi: " + ex.Message, "Dil / Language", MessageBoxButton.OK, MessageBoxImage.Warning); }
                    UiLanguage.Use(code);
                };
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }

        /// <summary>Hedef Türkçe değilse Türkçe çeviri başlatılmaz; hazır olan yol gösterilir.</summary>
        private bool TargetNotReady()
        {
            if (TargetLanguage == "tr") return false;
            MessageBox.Show("Rusça hedefte yalnız modların menü yazıları hazır: Mod Kütüphanesi'ndeki \"Rusça mod çevirisi\" düğmesini kullan.\n\nOyunun kendi Rusçası için Steam'de oyunun Özellikler > Dil bölümünden Rusça seç.\n\nTürkçe çeviri için Ayarlar > Genel > Çeviri hedef dili: Türkçe.",
                "Çeviri hedef dili", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }
    }
}