using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Deployment.Health;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Skyrim SE / Fallout 4: oyunun "Genel altyazı" ve "Diyalog altyazısı" seçeneklerini açar (yalnızca kapalıysa; yedek alınır).
    /// Ayrıca fMaxSubtitleDistance (altyazı görünme mesafesi) Custom.ini içinde ~100 metreye çıkarılır.
    /// </summary>
    public static class SubtitleSettings
    {
        public static void EnableIfOff(GameType type)
        {
            try
            {
                string? customFile = type switch { GameType.SkyrimSE => "SkyrimCustom.ini", GameType.Fallout4 => "Fallout4Custom.ini", _ => null };
                string? file = type switch
                {
                    GameType.SkyrimSE => "SkyrimPrefs.ini",
                    GameType.Fallout4 => "Fallout4Prefs.ini",
                    _ => null
                };
                if (file == null) return;
                string? saves = SaveSafetyService.GetSaveDirectory(type);
                if (saves == null) return;
                string path = Path.Combine(Path.GetDirectoryName(saves)!, file);
                if (customFile != null) SetInterfaceKey(Path.Combine(Path.GetDirectoryName(saves)!, customFile), "fMaxSubtitleDistance", "7000.0000");
                if (!File.Exists(path)) return;
                string text = File.ReadAllText(path);
                string updated = Regex.Replace(text, @"(?m)^(bGeneralSubtitles|bDialogueSubtitles)=0\s*$", "$1=1");
                if (updated == text) return;
                string bak = path + ".aether.bak";
                if (!File.Exists(bak)) File.Copy(path, bak);
                File.WriteAllText(path, updated);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        /// <summary>
        /// Fallout 4 1.11: tam ekran (exclusive) kipinde arayüz zeminleri köşeli parantezlerin %2 kadar içine kayıyor.
        /// Kenarlıksız pencere aynı çözünürlükte aynı görüntüyü verir ve zeminler yerine oturur; ayar yalnızca tam ekransa değişir (yedek alınır).
        /// </summary>
        public static void AlignFallout4Backgrounds(GameType type)
        {
            if (type != GameType.Fallout4) return;
            try
            {
                string? saves = SaveSafetyService.GetSaveDirectory(type);
                if (saves == null) return;
                string path = Path.Combine(Path.GetDirectoryName(saves)!, "Fallout4Prefs.ini");
                if (!File.Exists(path)) return;
                string text = File.ReadAllText(path);
                string updated = UseBorderlessWindow(text);
                if (updated == text) return;
                string bak = path + ".aether.bak";
                if (!File.Exists(bak)) File.Copy(path, bak);
                File.WriteAllText(path, updated);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        internal static string UseBorderlessWindow(string prefs) =>
            !Regex.IsMatch(prefs, @"(?mi)^bFull Screen=1\s*$") ? prefs
                : Regex.Replace(Regex.Replace(prefs, @"(?mi)^bFull Screen=1", "bFull Screen=0"), @"(?mi)^bBorderless=0", "bBorderless=1");

        /// <summary>[Interface] bölümüne anahtarı ekler/günceller (Custom.ini oyunun ana ayarlarını geçersiz kılar; yedek alınır).</summary>
        private static void SetInterfaceKey(string path, string key, string value)
        {
            string text = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            string nl = text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n";
            string updated;
            if (Regex.IsMatch(text, @"(?m)^" + key + "="))
                updated = Regex.Replace(text, @"(?m)^" + key + "=.*$", key + "=" + value);
            else if (Regex.IsMatch(text, @"(?mi)^\[Interface\]\s*$"))
                updated = Regex.Replace(text, @"(?mi)^\[Interface\]\s*$", "[Interface]" + nl + key + "=" + value, RegexOptions.None);
            else
                updated = text.TrimEnd() + (text.Length > 0 ? nl : "") + "[Interface]" + nl + key + "=" + value + nl;
            if (updated == text) return;
            if (File.Exists(path) && !File.Exists(path + ".aether.bak")) File.Copy(path, path + ".aether.bak");
            File.WriteAllText(path, updated);
        }
    }
}
