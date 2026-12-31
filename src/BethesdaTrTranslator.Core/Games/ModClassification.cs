using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>Bir modun türü: kategori, alt dal, ne işe yaradığı ve hangi ana modun parçası olduğu.</summary>
    public sealed record ModClass(string Category, string SubCategory, string Purpose, string Parent);

    /// <summary>Eklentide kayıt türüne göre yeni ve değiştirilen kayıt sayısı ile ana dosya listesi.</summary>
    public sealed class PluginRecordSummary
    {
        public List<string> Masters { get; } = new();
        public Dictionary<string, int> New { get; } = new();
        public Dictionary<string, int> Changed { get; } = new();
    }

    public static class ModClassifier
    {
        public const string Unknown = "Belirsiz";

        /// <summary>Kayıt başlıklarını gezer, verileri okumaz. Okunamayan ya da TES4 olmayan dosyada null.</summary>
        public static PluginRecordSummary? ReadRecords(string pluginPath)
        {
            try
            {
                using var s = File.OpenRead(pluginPath);
                var head = new byte[24];
                if (Fill(s, head, 24) < 24 || Encoding.ASCII.GetString(head, 0, 4) != "TES4") return null;
                // Oblivion'da başlık 20 bayttır: HEDR 20. baytta başlar.
                int size = Encoding.ASCII.GetString(head, 20, 4) == "HEDR" ? 20 : 24;
                var summary = new PluginRecordSummary();
                long end = size + (long)BitConverter.ToUInt32(head, 4);
                if (end > s.Length) return null;
                s.Position = size;
                while (s.Position + 6 <= end)
                {
                    if (Fill(s, head, 6) < 6) return null;
                    int len = BitConverter.ToUInt16(head, 4);
                    if (Encoding.ASCII.GetString(head, 0, 4) == "MAST")
                    {
                        var name = new byte[len];
                        if (Fill(s, name, len) < len) return null;
                        summary.Masters.Add(Encoding.Latin1.GetString(name).TrimEnd('\0'));
                    }
                    else s.Position += len;
                }
                s.Position = end;
                while (s.Position + size <= s.Length)
                {
                    if (Fill(s, head, size) < size) break;
                    string type = Encoding.ASCII.GetString(head, 0, 4);
                    if (type == "GRUP") continue; // grubun içine gir
                    var map = head[15] >= summary.Masters.Count ? summary.New : summary.Changed;
                    map[type] = map.TryGetValue(type, out int n) ? n + 1 : 1;
                    s.Position += BitConverter.ToUInt32(head, 4);
                }
                return summary;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        private static int Fill(Stream s, byte[] buffer, int count)
        {
            int total = 0, read;
            while (total < count && (read = s.Read(buffer, total, count - total)) > 0) total += read;
            return total;
        }

        private static readonly (string Category, string[] Types)[] Families =
        {
            ("Silah", new[] { "WEAP", "AMMO", "OMOD" }),
            ("Zırh ve kıyafet", new[] { "ARMO" }),
            ("Büyü", new[] { "SPEL", "ENCH" }),
            ("Karakter", new[] { "NPC_", "RACE", "HDPT" }),
            ("Görev ve diyalog", new[] { "QUST", "DIAL", "INFO" }),
            ("Mekân", new[] { "CELL", "WRLD" }),
            ("Eşya", new[] { "MISC", "ALCH", "BOOK", "INGR", "KEYM", "COBJ" }),
        };

        private static bool IsBaseGame(string master)
        {
            string m = master.ToLowerInvariant();
            return m is "skyrim.esm" or "update.esm" or "dawnguard.esm" or "hearthfires.esm" or "dragonborn.esm"
                    or "fallout4.esm" or "falloutnv.esm" or "fallout3.esm" or "oblivion.esm"
                    or "deadmoney.esm" or "honesthearts.esm" or "oldworldblues.esm" or "lonesomeroad.esm" or "gunrunnersarsenal.esm"
                || m.StartsWith("dlc", StringComparison.Ordinal) || m.StartsWith("cc", StringComparison.Ordinal)
                || m.StartsWith("unofficial ", StringComparison.Ordinal);
        }

        /// <summary>Kategoriyi Nexus kategorisinden, alt dalı kayıt türlerinden, ana modu ana dosyalardan çıkarır.</summary>
        public static ModClass Classify(string nexusCategory, bool categoryIsGuess, IReadOnlyList<PluginRecordSummary> plugins,
            IReadOnlyCollection<string>? ownFiles = null)
        {
            int New(params string[] t) => plugins.Sum(p => t.Sum(x => p.New.GetValueOrDefault(x)));
            int Changed(params string[] t) => plugins.Sum(p => t.Sum(x => p.Changed.GetValueOrDefault(x)));
            int All(params string[] t) => New(t) + Changed(t);
            int total = plugins.Sum(p => p.New.Values.Sum() + p.Changed.Values.Sum());

            // Tahmin edilmiş Nexus kategorisi kayıt türlerinden zayıftır.
            string category = categoryIsGuess ? "" : nexusCategory;
            if (category.Length == 0)
            {
                // Yeni kayıtlar modun asıl işini gösterir; yeni yoksa değiştirilenlere bakılır.
                var best = Families.Select(f => (f.Category, Count: New(f.Types))).OrderByDescending(f => f.Count).First();
                if (best.Count == 0) best = Families.Select(f => (f.Category, Count: Changed(f.Types))).OrderByDescending(f => f.Count).First();
                category = best.Count > 0 ? best.Category
                    : total > 0 && All("GMST", "GLOB") == total ? "Oynanış"
                    : nexusCategory.Length > 0 ? nexusCategory : Unknown;
            }

            string head = category.Split(" - ")[0];
            bool weapon = head.StartsWith("Silah", StringComparison.OrdinalIgnoreCase);
            bool armor = head.StartsWith("Zırh", StringComparison.OrdinalIgnoreCase) || head.StartsWith("Kıyafet", StringComparison.OrdinalIgnoreCase);
            string sub = Unknown;
            if (total > 0)
            {
                if (weapon && New("WEAP") > 0) sub = "yeni silah";
                else if (armor && New("ARMO") > 0) sub = "yeni zırh/kıyafet";
                else if (weapon && New("OMOD") > 0) sub = "silah parçası";
                else if (All("SNDR", "SOUN", "SNCT") == total) sub = "ses";
                else if (All("TXST", "STAT", "MSWP", "ARMA") == total) sub = "görünüm";
                else if (All("GMST", "GLOB") == total || (weapon && Changed("WEAP", "AMMO") > 0 && New("WEAP", "OMOD") == 0)
                         || (armor && Changed("ARMO") > 0 && New("ARMO") == 0)) sub = "denge";
                else if (head == "Büyü" && New("SPEL") > 0) sub = "yeni büyü";
                else if (New("NPC_") > 0 && head == "Karakter") sub = "yeni karakter";
                else if (New("QUST") > 0 && head.StartsWith("Görev", StringComparison.Ordinal)) sub = "yeni görev";
                else if (New("CELL", "WRLD") > 0 && head == "Mekân") sub = "yeni mekân";
            }
            if (sub == Unknown && category.Contains(" - ")) sub = category.Substring(head.Length + 3);

            var own = new HashSet<string>(ownFiles ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var parents = plugins.SelectMany(p => p.Masters).Where(m => !IsBaseGame(m) && !own.Contains(m))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            string parent = plugins.Count == 0 ? Unknown : parents.Count == 0 ? "Ana oyun" : string.Join(", ", parents);

            return new ModClass(head, sub, Describe(head, sub, parent), parent);
        }

        /// <summary>Tek cümlelik açıklama; bilinmeyeni uydurmaz.</summary>
        public static string Describe(string category, string sub, string parent)
        {
            if (category == Unknown) return "Ne işe yaradığı dosyalarından anlaşılamadı.";
            string what = sub switch
            {
                "yeni silah" => "Oyuna yeni silah ekler",
                "yeni zırh/kıyafet" => "Oyuna yeni zırh veya kıyafet ekler",
                "silah parçası" => "Silahlara yeni parça ekler",
                "görünüm" => "Oyundaki nesnelerin görünümünü değiştirir",
                "ses" => "Oyun seslerini değiştirir",
                "denge" => "Oyunun denge değerlerini değiştirir",
                "yeni büyü" => "Oyuna yeni büyü ekler",
                "yeni karakter" => "Oyuna yeni karakter ekler",
                "yeni görev" => "Oyuna yeni görev ekler",
                "yeni mekân" => "Oyuna yeni mekân ekler",
                _ => $"\"{category}\" alanında bir mod"
            };
            return parent is "Ana oyun" or Unknown ? what + "." : $"{what}; {parent} gerektirir.";
        }
    }

    /// <summary>Kullanıcının elle seçtiği kategoriler. Tarama seçiminden ayrı dosyada durur.</summary>
    public static class ModCategoryStore
    {
        public sealed record Choice(string Category, string SubCategory);

        private static readonly object Gate = new();
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        public static string FilePath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "mod_kategorileri.json");

        private static Dictionary<string, Choice> Read()
        {
            try
            {
                var map = JsonSerializer.Deserialize<Dictionary<string, Choice>>(File.ReadAllText(FilePath));
                return new Dictionary<string, Choice>(map ?? new(), StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(StringComparer.OrdinalIgnoreCase); }
        }

        public static Choice? Get(string key) { lock (Gate) return Read().GetValueOrDefault(key); }

        /// <summary>null: elle seçim silinir, otomatik sınıflandırmaya dönülür.</summary>
        public static void Set(string key, Choice? choice)
        {
            lock (Gate)
            {
                var map = Read();
                if (choice == null) map.Remove(key); else map[key] = choice;
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(map, Json));
                File.Move(FilePath + ".tmp", FilePath, true);
            }
        }

        public static ModClass Apply(string key, ModClass auto)
        {
            var c = Get(key);
            return c == null ? auto : auto with
            {
                Category = c.Category,
                SubCategory = c.SubCategory,
                Purpose = ModClassifier.Describe(c.Category, c.SubCategory, auto.Parent)
            };
        }
    }
}
