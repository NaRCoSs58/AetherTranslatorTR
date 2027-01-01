using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Automation
{
    /// <summary>
    /// Fallout: New Vegas, Fallout 3 ve klasik Oblivion'da eklentilere girmeyen yazıları Türkçeleştirir: menü XML dosyalarına
    /// gömülü sözcükler, Türkçesi kutusuna sığmayan onay penceresi ve üzerinde yazı bulunan resimler (Vit-o-Matic, sağlık formu,
    /// Pip-Boy düğmeleri, "Sen Özelsin" kitabı). Yalnız Türkçe yaması kurulu oyuna dokunur; modun kendi resmi varsa o kalır.
    /// </summary>
    public static class GamebryoMenuLocalizer
    {
        private const string ResourcePrefix = "BethesdaTrTranslator.Core.Resources.resim.";
        private const string StartMenu = @"menus\options\start_menu.xml";

        private static readonly Dictionary<string, (string En, string Tr)[]> FalloutXml = new(StringComparer.OrdinalIgnoreCase)
        {
            [@"menus\caravan_bet_menu.xml"] = new[]
            {
                ("Your Current Ante:", "Şu Anki Bahsin:"), ("Your Total Funds:", "Toplam Paran:"), ("Auto-Match", "Eşitle"),
                ("Raise", "Artır"), ("Accept", "Kabul Et"), ("Exit", "Çıkış")
            },
            [@"menus\caravan_builddeck_menu.xml"] = new[]
            {
                ("Cards in Deck:", "Destedeki Kart:"), ("Total Cards:", "Toplam Kart:"), ("Caravan Deck", "Karavan Destesi"),
                ("All Cards", "Tüm Kartlar"), ("Navigate", "Gezin"), ("Add", "Ekle"), ("Remove", "Çıkar"), ("Play Caravan", "Karavan Oyna")
            },
            [@"menus\lockpick_menu.xml"] = new[] { ("Sweet Spot", "Doğru Nokta"), ("Concentric", "Eş Merkezli") },
            [@"menus\select_menu.xml"] = new[] { ("Return", "Geri Dön") },
            [@"menus\options\main_menu.xml"] = new[] { ("[ PRESS START ]", "[ BAŞLAT'A BAS ]"), ("Version", "Sürüm") },
            [StartMenu] = Array.Empty<(string, string)>()
        };

        private static readonly Dictionary<string, (string En, string Tr)[]> OblivionXml = new(StringComparer.OrdinalIgnoreCase)
        {
            [@"menus\ingredient_select_menu.xml"] = new[] { ("Exit", "Çıkış"), ("Hammers:", "Çekiçler:") },
            [@"menus\chargen\birthsign_menu.xml"] = new[] { ("Done", "Tamam"), ("The Apprentice", "Çırak"), ("BirthSign Description", "Burç Açıklaması") },
            [@"menus\options\main_menu.xml"] = new[] { ("Version", "Sürüm") }
        };

        internal static Dictionary<string, (string En, string Tr)[]>? XmlRows(GameType type) => type switch
        {
            GameType.FalloutNV or GameType.Fallout3 => FalloutXml,
            GameType.OblivionClassic => OblivionXml,
            _ => null
        };

        internal static string LocalizeXml(string path, string xml, IEnumerable<(string En, string Tr)> rows)
        {
            foreach (var (en, tr) in rows)
                xml = Regex.Replace(xml, @"(<string>\s*)" + Regex.Escape(en) + @"(\s*</string>)", m => m.Groups[1].Value + tr + m.Groups[2].Value);
            return path.Equals(StartMenu, StringComparison.OrdinalIgnoreCase) ? WidenConfirmBox(xml) : xml;
        }

        /// <summary>
        /// "Evet/Hayır" kutusunun eni oyunun içinde "Yes/No" için sabittir ve kutu taşanı keser ("[ayır"). Kutu sola doğru
        /// 60 birim genişletilir, soru yazısı da aynı ölçüde kaydırılır.
        /// </summary>
        internal static string WidenConfirmBox(string xml)
        {
            const string mark = "<!-- aether: genis onay kutusu -->";
            if (xml.Contains(mark, StringComparison.Ordinal)) return xml;
            int start = xml.IndexOf("name=\"confirm_container\"", StringComparison.Ordinal);
            if (start < 0) return xml;
            int end = xml.IndexOf("</hotrect>", start, StringComparison.Ordinal);
            if (end < 0) return xml;
            string block = xml[start..end];
            string wide = Regex.Replace(block, @"(<include\s+src=""list_box\.xml""\s*/>)",
                "$1 " + mark + " <_item_offset> -60 </_item_offset> <clipwindow> &false; </clipwindow>");
            if (wide == block) return xml; // başka bir arayüz modunun yapısı
            int question = wide.IndexOf("name=\"confirm_question\"", StringComparison.Ordinal);
            if (question >= 0) wide = wide[..question] + new Regex(@"<x>\s*-20\s*</x>").Replace(wide[question..], "<x> -80 </x>", 1);
            return xml[..start] + wide + xml[end..];
        }

        private static byte[] Resource(string name)
        {
            using Stream s = typeof(GamebryoMenuLocalizer).Assembly.GetManifestResourceStream(ResourcePrefix + name)
                ?? throw new InvalidDataException("Eksik kaynak: " + name);
            using var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray();
        }

        internal static IReadOnlyList<TextureTextLocalizer.Recipe> Recipes() => TextureTextLocalizer.Parse(Encoding.UTF8.GetString(Resource("tarif.txt")));

        private static string Ledger(GameType type, string appDataRoot) => Path.Combine(appDataRoot, "ModLedger", $"menu_resim_{type}.txt");
        private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b));

        private static readonly Lazy<string> ContentVersion = new(() =>
        {
            using var sha = SHA256.Create();
            var names = typeof(GamebryoMenuLocalizer).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal);
            string text = string.Join("|", names.Select(n => n + Sha(Resource(n[ResourcePrefix.Length..])))) +
                          string.Join("|", FalloutXml.Concat(OblivionXml).SelectMany(f => f.Value.Select(r => f.Key + r.En + r.Tr))) + "v1";
            return Sha(Encoding.UTF8.GetBytes(text));
        });

        /// <summary>
        /// Fallout 3 / New Vegas, bu ayar kapalıyken arşivdeki eski resmi kullanır ve Data klasöründeki Türkçe resmi görmez.
        /// Ayar dosyası değişmeden önce yanına ".aether_yedek" kopyası bırakılır.
        /// </summary>
        internal static void EnableLooseFiles(GameType type, string installPath, string documents)
        {
            string? folder = type switch { GameType.FalloutNV => "FalloutNV", GameType.Fallout3 => "Fallout3", _ => null };
            if (folder == null) return;
            string ini = Path.Combine(documents, "My Games", folder, "Fallout.ini");
            if (!File.Exists(ini)) return;
            string text = File.ReadAllText(ini, Encoding.Latin1);
            string fixedText = Regex.Replace(text, @"(?im)^(bInvalidateOlderFiles[ \t]*=)[ \t]*0[ \t]*(?=\r?$)", "${1}1");
            if (!File.Exists(Path.Combine(installPath, "ArchiveInvalidation.txt")))
                fixedText = Regex.Replace(fixedText, @"(?im)^(SInvalidationFile[ \t]*=)[ \t]*ArchiveInvalidation\.txt[ \t]*(?=\r?$)", "$1");
            if (!Regex.IsMatch(fixedText, @"(?im)^bInvalidateOlderFiles[ \t]*="))
                fixedText = new Regex(@"(?im)^\[Archive\][ \t]*\r?$").Replace(fixedText, "[Archive]\r\nbInvalidateOlderFiles=1\r", 1);
            if (fixedText == text) return;
            if (!File.Exists(ini + ".aether_yedek")) File.Copy(ini, ini + ".aether_yedek");
            File.WriteAllText(ini, fixedText, Encoding.Latin1);
        }

        public static bool Applies(GameProfile profile, string installPath) =>
            XmlRows(profile.GameType) != null && File.Exists(Path.Combine(installPath, "Data", GamebryoUiText.PluginName));

        /// <summary>Kurulu dosyalardan biri değişmişse (Vortex yeniden dağıttıysa) ya da programdaki içerik yenilendiyse true.</summary>
        public static bool IsNeeded(GameProfile profile, string installPath, string appDataRoot)
        {
            if (!Applies(profile, installPath)) return false;
            string ledger = Ledger(profile.GameType, appDataRoot);
            if (!File.Exists(ledger)) return true;
            string[] lines = File.ReadAllLines(ledger);
            if (lines.Length == 0 || lines[0] != ContentVersion.Value) return true;
            string data = Path.Combine(installPath, "Data");
            return lines.Skip(1).Select(l => l.Split('\t')).Where(p => p.Length == 3)
                .Any(p => !File.Exists(Path.Combine(data, p[0])) || new FileInfo(Path.Combine(data, p[0])).Length.ToString() != p[2]);
        }

        public static TableRefreshReport Run(GameProfile profile, string installPath, string appDataRoot, Action<string>? log = null, bool write = true, string? documents = null)
        {
            var report = new TableRefreshReport();
            if (!Applies(profile, installPath) || ModAutoTranslator.IsGameRunning(profile)) return report;
            string data = Path.Combine(installPath, "Data"), ledger = Ledger(profile.GameType, appDataRoot);
            var ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(ledger)) foreach (string[] p in File.ReadLines(ledger).Skip(1).Select(l => l.Split('\t')).Where(p => p.Length == 3)) ours.Add(p[1]);

            var archives = new List<IArchiveReader>();
            try
            {
                // Yalnız oyunun kendi arşivleri: mod arşivindeki resim özgün sayılmaz.
                string prefix = profile.GameType == GameType.OblivionClassic ? "Oblivion - " : "Fallout - ";
                foreach (string bsa in Directory.GetFiles(data, prefix + "*.bsa"))
                {
                    string n = Path.GetFileName(bsa);
                    if (n.Contains("Mesh", StringComparison.OrdinalIgnoreCase) || n.Contains("Sound", StringComparison.OrdinalIgnoreCase) || n.Contains("Voice", StringComparison.OrdinalIgnoreCase)) continue;
                    archives.Add(ArchiveFactory.Open(bsa));
                }
                byte[]? Original(string path) => archives.FirstOrDefault(a => a.Contains(path))?.ReadFile(path);

                var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); // oyunda olması gereken son hâl
                Encoding enc = profile.GetStringsEncoding(false);
                foreach (var (path, rows) in XmlRows(profile.GameType)!)
                {
                    string loose = Path.Combine(data, path);
                    byte[]? source = File.Exists(loose) ? File.ReadAllBytes(loose) : Original(path);
                    if (source == null) continue;
                    byte[] result = enc.GetBytes(LocalizeXml(path, enc.GetString(source), rows));
                    if (File.Exists(loose) || !result.AsSpan().SequenceEqual(source)) files[path] = result;
                }
                if (profile.GameType != GameType.OblivionClassic)
                    foreach (var (path, bytes) in TextureTextLocalizer.Build(Recipes(), p => Original(@"textures\" + p), n => Resource(n + ".gz")))
                    {
                        string rel = @"textures\" + path, loose = Path.Combine(data, rel);
                        if (File.Exists(loose))
                        {
                            string sha = Sha(File.ReadAllBytes(loose));
                            if (sha != Sha(bytes) && !ours.Contains(sha)) continue; // doku modunun resmi
                        }
                        files[rel] = bytes;
                    }

                var changed = files.Where(f => !File.Exists(Path.Combine(data, f.Key)) || !File.ReadAllBytes(Path.Combine(data, f.Key)).AsSpan().SequenceEqual(f.Value)).ToList();
                foreach (var f in changed) report.Changes.Add((f.Key, 0, string.Empty, string.Empty, string.Empty));
                report.Files = report.Lines = changed.Count;
                if (!write) return report;
                if (changed.Count > 0)
                {
                    string temp = Path.Combine(Path.GetTempPath(), "aether_menu_" + Guid.NewGuid().ToString("N"));
                    try
                    {
                        foreach (var f in changed)
                        {
                            string target = Path.Combine(temp, f.Key);
                            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                            File.WriteAllBytes(target, f.Value);
                        }
                        if (ModAutoTranslator.IsGameRunning(profile)) return report;
                        var install = PluginGameInstaller.Install(temp, installPath, appDataRoot, log);
                        if (!install.Success) throw new IOException(install.Error);
                    }
                    finally { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); }
                }
                EnableLooseFiles(profile.GameType, installPath, documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                Directory.CreateDirectory(Path.GetDirectoryName(ledger)!);
                File.WriteAllLines(ledger, new[] { ContentVersion.Value }.Concat(files.Select(f => $"{f.Key}\t{Sha(f.Value)}\t{f.Value.Length}")));
                report.Finished = true;
                return report;
            }
            finally { foreach (var a in archives) a.Dispose(); }
        }
    }
}
