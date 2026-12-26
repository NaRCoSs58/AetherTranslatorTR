using System.Text;
using System.Xml.Linq;
using BethesdaTrTranslator.Core.Automation;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Fallout 76 dergi kapakları. Dokular başka bir modundur, programla dağıtılmaz: uygulama klasöründeki "kapak" kopyası varsa Quick Configuration'a
    /// sıradan bir mod olarak girer ve eksilen dosyası geri konur. Oyuna Quick Configuration kurar (Deploy).
    /// </summary>
    public static class OnlineCovers
    {
        public const string Title = "AetherTR_Kapaklar";
        private static string Store(string app) => Path.Combine(app, "Performans", "Fallout76", "turkce", "kapak");
        private static string List(string install) => Path.Combine(install, "Mods", "managed.xml");
        private static string _seen = string.Empty;

        /// <summary>Kapakları yerinde ve listede tutar. Program açıkken listesini bellekte tuttuğu için liste o kapanınca yazılır. Dönen: bir şey değişti mi.</summary>
        public static bool Keep(string install, string app)
        {
            string store = Store(app), list = List(install), target = Path.Combine(install, "Mods", Title);
            if (!Directory.Exists(store) || !File.Exists(list)) return false;
            string now = $"{list}|{File.GetLastWriteTimeUtc(list).Ticks}|{Directory.Exists(target)}";
            if (now == _seen) return false;
            bool changed = false;
            foreach (string file in Directory.GetFiles(store, "*.dds", SearchOption.AllDirectories))
            {
                string to = Path.Combine(target, Path.GetRelativePath(store, file));
                if (File.Exists(to) && new FileInfo(to).Length == new FileInfo(file).Length) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to, true);
                changed = true;
            }
            if (!Listed(list, out bool enabled) || !enabled)
            {
                if (ModAutoTranslator.IsProcessRunning("Fo76ini")) return changed; // kapanınca yeniden denenir
                Enable(list, app, true);
                changed = true;
            }
            _seen = $"{list}|{File.GetLastWriteTimeUtc(list).Ticks}|True";
            return changed;
        }

        /// <summary>Yama kaldırılınca mod listede kapatılır; Quick Configuration sonraki kuruluşta (Deploy) oyundan çıkarır.</summary>
        public static void Disable(string install, string app)
        {
            string list = List(install);
            _seen = string.Empty;
            if (!File.Exists(list) || !Listed(list, out bool enabled) || !enabled) return;
            if (ModAutoTranslator.IsProcessRunning("Fo76ini")) throw new IOException("Quick Configuration açık; kapatıp yeniden dene.");
            Enable(list, app, false);
        }

        private static XElement? Find(XDocument doc) => doc.Root?.Elements("Mod").FirstOrDefault(m => (string?)m.Element("Title") == Title);

        private static bool Listed(string list, out bool enabled)
        {
            var mod = Find(XDocument.Load(list));
            enabled = (string?)mod?.Element("DiskState")?.Element("Pending")?.Attribute("isEnabled") == "true";
            return mod != null;
        }

        private static void Enable(string list, string app, bool on)
        {
            var doc = XDocument.Load(list, LoadOptions.PreserveWhitespace);
            if (doc.Root == null) return;
            var mod = Find(doc);
            if (mod == null)
            {
                if (!on) return;
                XElement State(string name, string attribute, string value, string root) => new(name, new XAttribute(attribute, value), new XElement("InstallationMethod", "SeparateBA2"),
                    new XElement("ArchiveName", Title + ".ba2"), new XElement("ArchiveFormat", "Auto"), new XElement("ArchiveCompression", "Auto"), new XElement("RootFolder", root));
                var current = State("Current", "isDeployed", "false", ".");
                current.Add(new XElement("InstalledLooseFiles"));
                doc.Root.Add(mod = new XElement("Mod", new XAttribute("guid", Guid.NewGuid()), new XElement("Title", Title), new XElement("Folder", Title), new XElement("Version", "1.0"),
                    new XElement("NexusMods", new XAttribute("id", "-1"), new XElement("URL", "")),
                    new XElement("DiskState", current, State("Pending", "isEnabled", "true", "Data"),
                        new XElement("FrozenData", new XAttribute("isFrozen", "false"), new XAttribute("freeze", "false"), new XElement("ArchiveFormat", "Auto"), new XElement("ArchiveCompression", "Auto"))),
                    new XElement("Notes", "")));
            }
            mod.Element("DiskState")?.Element("Pending")?.SetAttributeValue("isEnabled", on ? "true" : "false");
            string backup = Path.Combine(app, "Performans", "Fallout76", "qc_yedek_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(backup);
            File.Copy(list, Path.Combine(backup, "managed.xml"), true);
            string temp = list + ".aether_yeni";
            using (var writer = new StreamWriter(temp, false, new UTF8Encoding(true))) doc.Save(writer);
            File.Move(temp, list, true);
        }
    }
}
