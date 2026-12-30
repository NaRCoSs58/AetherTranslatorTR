using System.Buffers.Binary;
using System.Text;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>
    /// Oyuncunun en son kaydından birkaç bilgi. Kayıt yalnız okunur, hiçbir yere gönderilmez; okunamayan kayıt null döner.
    /// Oyunlar oyuncunun kaç kez öldüğünü kayda yazmaz. Oblivion'daki sayı dünyada ölen herkestir. New Vegas ve Fallout 3'te yalnız başlık okunur.
    /// </summary>
    public sealed record SaveFacts(string Player, int Level, string Location, TimeSpan? Played, DateTime SavedAt, IReadOnlyDictionary<string, int> Stats)
    {
        private const int Limit = 8 << 20; // istatistikler dosyanın başındadır, büyük kaydın tamamı okunmaz
        public const string WorldDeaths = "World Deaths";

        /// <summary>Kaydın bağlı olduğu eklentiler (Skyrim SE, Fallout 4, New Vegas ve Oblivion; Fallout 3 gerçek örnekle doğrulanmadı; okunamazsa boş).</summary>
        public IReadOnlyList<string> Plugins { get; init; } = Array.Empty<string>();

        public int this[string stat] => Stats.TryGetValue(stat, out int v) ? v : 0;

        /// <param name="folder">"My Games" altındaki klasör: Skyrim Special Edition, Fallout4, Oblivion, FalloutNV, Fallout3.</param>
        public static SaveFacts? Latest(string folder, string? documents = null)
        {
            try
            {
                var saves = new DirectoryInfo(Path.Combine(documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", folder, "Saves"));
                var file = !saves.Exists ? null : saves.EnumerateFiles().Where(f => f.Extension.ToLowerInvariant() is ".ess" or ".fos").MaxBy(f => f.LastWriteTimeUtc);
                if (file == null) return null;
                using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var head = new byte[(int)Math.Min(stream.Length, Limit)];
                int read = 0, n;
                while (read < head.Length && (n = stream.Read(head, read, head.Length - read)) > 0) read += n;
                return Read(head, file.LastWriteTime);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return null; }
        }

        public static SaveFacts? Read(byte[] data, DateTime savedAt)
        {
            try
            {
                string magic = Encoding.ASCII.GetString(data, 0, Math.Min(13, data.Length));
                var facts = magic.StartsWith("TESV_SAVEGAME", StringComparison.Ordinal) ? Modern(data, 13, true, savedAt)
                    : magic.StartsWith("FO4_SAVEGAME", StringComparison.Ordinal) ? Modern(data, 12, false, savedAt)
                    : magic.StartsWith("TES4SAVEGAME", StringComparison.Ordinal) ? Oblivion(data, savedAt)
                    : magic.StartsWith("FO3SAVEGAME", StringComparison.Ordinal) ? OldFallout(data, savedAt) : null;
                return facts is { Level: > 0 and < 10000 } ? facts : null;
            }
            catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or OverflowException) { return null; }
        }

        private static SaveFacts Modern(byte[] b, int at, bool skyrim, DateTime savedAt)
        {
            int size = Int(b, at), version = Int(b, at + 4), p = at + 12;
            string name = Text(b, ref p);
            int level = Int(b, p); p += 4;
            string place = Text(b, ref p);
            var stats = new Dictionary<string, int>();
            var plugins = new List<string>();
            var facts = new SaveFacts(name, level, place, null, savedAt, stats) { Plugins = plugins };
            try
            {
                int end = checked(at + 4 + size);
                bool packed = skyrim && version >= 12; // Special Edition: başlığın son iki baytı sıkıştırma türü
                int dims = end - (packed ? 10 : 8), kind = packed ? BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(end - 2)) : 0;
                int body = checked(end + Int(b, dims) * Int(b, dims + 4) * (packed || !skyrim ? 4 : 3)), start = body;
                if (kind == 2) { b = Unpack(b, body + 8, Math.Min(Int(b, body), 4 << 20)); p = 0; }
                else if (kind != 0) return facts;
                else { p = body; start = 0; }
                int format = b[p++];
                if (!skyrim) Text(b, ref p); // oyun sürümü
                int list = p + 4;
                p = checked(list + Int(b, p)); // eklenti listesi
                ReadPlugins(b, list, p, light: format >= (skyrim ? 78 : 68), plugins);
                int misc = checked(Int(b, p + 8) - start);
                if (Int(b, misc) != 0) return facts; // 0 = genel istatistikler
                int count = Int(b, misc + 8); p = misc + 12;
                for (int i = 0; i < count && i < 1000; i++)
                {
                    string key = Text(b, ref p);
                    stats[key] = Int(b, p + 1);
                    p += 5;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or OverflowException) { stats.Clear(); }
            return facts;
        }

        private static void ReadPlugins(byte[] b, int p, int end, bool light, List<string> plugins)
        {
            var read = new List<string>();
            for (int n = b[p++]; n > 0 && p < end; n--) read.Add(Text(b, ref p));
            if (light && p + 2 <= end)
            {
                int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p)); p += 2;
                for (; n > 0 && p < end; n--) read.Add(Text(b, ref p));
            }
            if (p == end) plugins.AddRange(read); // uzunluk tutmuyorsa biçim bilinmiyordur
        }

        private static SaveFacts Oblivion(byte[] b, DateTime savedAt)
        {
            int size = Int(b, 34), p = 42;
            string name = Short(b, ref p);
            int level = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p)); p += 2;
            string place = Short(b, ref p);
            var stats = new Dictionary<string, int>();
            var list = new List<string>();
            var facts = new SaveFacts(name, level, place, TimeSpan.FromMilliseconds((uint)Int(b, p + 4)), savedAt, stats) { Plugins = list };
            try
            {
                p = checked(38 + size);
                var names = new List<string>();
                for (int plugins = b[p++]; plugins > 0; plugins--) names.Add(Short(b, ref p));
                if (names.All(IsPluginName)) list.AddRange(names); // ad bozuksa biçim bilinmiyordur
                p += 12 + 12 + 16; // sayaçlar, dünya, oyuncunun yeri
                p += 2 + 8 * BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p)) + 2;
                int kinds = Int(b, p), total = 0; p += 4;
                if (kinds is < 0 or > 50000) return facts;
                for (int i = 0; i < kinds; i++) total += BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p + i * 6 + 4));
                stats[WorldDeaths] = total;
            }
            catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or OverflowException) { stats.Clear(); }
            return facts;
        }

        /// <summary>Fallout 3 ve New Vegas: alanlar '|' ile ayrılır; New Vegas'ta sürümden sonra 64 baytlık dil alanı vardır.</summary>
        private static SaveFacts OldFallout(byte[] b, DateTime savedAt)
        {
            int p = 15 + 5;
            bool newVegas = b[p + 4] != '|';
            if (newVegas) p += 65;
            int width = Int(b, p), height = Int(b, p + 5);
            p += 15; // genişlik, yükseklik, sıra
            string Field() { int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p)); string s = Old(b, p + 3, n); p += 3 + n + 1; return s; }
            string name = Field();
            Field(); // karma unvanı
            int level = Int(b, p); p += 5;
            string place = Field();
            var time = Field().Split('.');
            TimeSpan? played = time.Length == 3 && int.TryParse(time[0], out int h) && int.TryParse(time[1], out int m) && int.TryParse(time[2], out int s) ? new TimeSpan(h, m, s) : null;
            var plugins = new List<string>();
            if (newVegas)
                try { OldPlugins(b, checked(15 + Int(b, 11) + width * height * 3), plugins); }
                catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or OverflowException) { }
            return new SaveFacts(name, level, place, played, savedAt, new Dictionary<string, int>()) { Plugins = plugins };
        }

        /// <summary>Ekran görüntüsünden sonra: sürüm baytı, uzunluk, sayı, '|' ve her biri "uzunluk|ad|" olan eklentiler.</summary>
        private static void OldPlugins(byte[] b, int at, List<string> plugins)
        {
            int end = checked(at + 5 + Int(b, at + 1)), p = at + 7;
            var read = new List<string>();
            for (int n = b[at + 5]; n > 0 && p < end; n--)
            {
                int length = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p));
                read.Add(Old(b, p + 3, length));
                p += length + 4;
            }
            if (p == end && read.All(IsPluginName)) plugins.AddRange(read);
        }

        private static bool IsPluginName(string name) => name.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".esp", StringComparison.OrdinalIgnoreCase);

        private static int Int(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
        private static string Text(byte[] b, ref int p) { int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p)); string s = Encoding.UTF8.GetString(b, p + 2, n); p += 2 + n; return s; }
        private static string Short(byte[] b, ref int p) { int n = b[p]; string s = Old(b, p + 1, n); p += 1 + n; return s; }

        static SaveFacts() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        private static string Old(byte[] b, int at, int n) => Encoding.GetEncoding(1254).GetString(b, at, n).TrimEnd('\0');

        /// <summary>LZ4 bloğunun yalnız baş kısmını açar.</summary>
        private static byte[] Unpack(byte[] s, int i, int length)
        {
            if (length < 0) throw new ArgumentException("boyut");
            var o = new byte[length];
            int w = 0;
            while (w < length)
            {
                int token = s[i++], run = Size(token >> 4);
                for (; run > 0 && w < length; run--) o[w++] = s[i++];
                if (w >= length) break;
                int back = s[i] | s[i + 1] << 8; i += 2;
                if (back == 0) throw new ArgumentException("uzaklık");
                for (run = Size(token & 15) + 4; run > 0 && w < length; run--, w++) o[w] = o[w - back];
            }
            return o;
            int Size(int n) { if (n == 15) { byte more; do n += more = s[i++]; while (more == 255); } return n; }
        }
    }
}
