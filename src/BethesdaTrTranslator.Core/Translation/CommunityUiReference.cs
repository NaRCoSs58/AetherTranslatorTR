using System.Reflection;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Fallout 4 menü/arayüz ($anahtar) çevirileri için topluluk yaması (Nexus 81731) referansı.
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
                using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.fallout4_ui_community_tr.txt");
                if (s == null) return d;
                using var r = new StreamReader(s);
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
