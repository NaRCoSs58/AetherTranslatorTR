namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Menü/arayüz ($anahtar) çevirileri için topluluk yaması referansı: Fallout 4 (Nexus 81731) ve Skyrim modları (OStim, Nexus 176220).
    /// Yazarının dağıtım izni olmadığı için depoya ve EXE'ye konmaz; yalnızca kullanıcının kendi bilgisayarındaki
    /// %LocalAppData%\ArvelionTranslator\Yerel\fallout4_ui_community_tr.txt ya da skyrim_ui_community_tr.txt dosyası varsa okunur (ANAHTAR, sekme, Türkçe).
    /// Yalnızca anahtar eşleşirse ve kalite denetimi geçerse kullanılır; aksi halde normal çeviri akışı sürer.
    /// </summary>
    public static class CommunityUiReference
    {
        private static readonly Lazy<Dictionary<string, string>> Fallout4 = new(() => Load("fallout4_ui_community_tr.txt")), Skyrim = new(() => Load("skyrim_ui_community_tr.txt"));

        public static bool TryGet(Models.GameFamily family, string key, out string translation)
        {
            translation = string.Empty;
            var map = family switch { Models.GameFamily.Fallout4 => Fallout4, Models.GameFamily.Skyrim => Skyrim, _ => null };
            return map != null && !string.IsNullOrEmpty(key) && map.Value.TryGetValue(key, out translation!);
        }

        private static Dictionary<string, string> Load(string name)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppIdentity.DataFolder, "Yerel", name);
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
