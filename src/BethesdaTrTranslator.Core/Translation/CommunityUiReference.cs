namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Fallout 4 menü/arayüz ($anahtar) çevirileri için topluluk yaması (Nexus 81731) referansı.
    /// Yazarının dağıtım izni olmadığı için depoya ve EXE'ye konmaz; yalnızca kullanıcının kendi bilgisayarındaki
    /// %LocalAppData%\AetherTranslatorTR\Yerel\fallout4_ui_community_tr.txt dosyası varsa okunur (ANAHTAR, sekme, Türkçe).
    /// Yalnızca anahtar eşleşirse ve kalite denetimi geçerse kullanılır; aksi halde normal çeviri akışı sürer.
    /// </summary>
    public static class CommunityUiReference
    {
        private static readonly Lazy<Dictionary<string, string>> Map = new(Load);

        public static bool TryGet(string key, out string translation)
        {
            translation = string.Empty;
            return !string.IsNullOrEmpty(key) && Map.Value.TryGetValue(key, out translation!);
        }

        private static Dictionary<string, string> Load()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AetherTranslatorTR", "Yerel", "fallout4_ui_community_tr.txt");
                if (!File.Exists(path)) return d;
                using var r = new StreamReader(path);
                string? line;
                while ((line = r.ReadLine()) != null)
                {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    d[line[..tab].Trim()] = line[(tab + 1)..].Trim();
                }
            }
            catch (IOException) { }
            return d;
        }
    }
}
