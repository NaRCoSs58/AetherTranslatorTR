using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    public enum GraphicsPreset { Smooth, Balanced, Quality }

    /// <summary>Elle ayarlanabilen satır: şimdiki değer ve üç basamağın değerleri.</summary>
    public sealed record GraphicsOption(string Section, string Key, string Now, string Low, string Medium, string High);

    public sealed record IniChange(string File, string Section, string Key, string? Before, string After);

    /// <summary>
    /// Oyunların kendi grafik ayar dosyalarını donanıma göre düzenler. Yalnız listedeki anahtarlar değişir; dosyanın geri kalanı,
    /// sırası ve yazı kodlaması aynı kalır. Fallout 76'nın ayar dosyalarına hiç dokunulmaz (özel ayarlar kullanıcıya aittir).
    /// </summary>
    public static class GraphicsTuner
    {
        private sealed record Rule(string Section, string Key, string Smooth, string Balanced, string Quality, bool Heavy = false); // Heavy: kartı en çok yoran satırlar

        // Değerler oyunların kendi başlatıcılarının Düşük/Orta/Yüksek aralığındadır; fizik hızını bozan kare sınırı anahtarlarına dokunulmaz.
        private static readonly Rule[] SkyrimSe =
        {
            new("Display", "iShadowMapResolution", "1024", "2048", "2048"),
            new("Display", "fShadowDistance", "2000.0000", "3000.0000", "6000.0000"),
            new("Display", "fInteriorShadowDistance", "2000.0000", "3000.0000", "3000.0000"),
            new("Display", "iShadowMaskQuarter", "3", "4", "4"),
            new("Display", "iVolumetricLightingQuality", "0", "0", "1"),
            new("Display", "bVolumetricLightingEnable", "0", "1", "1"),
            new("Display", "bSAOEnable", "0", "1", "1"),
            new("Display", "bScreenSpaceReflectionEnabled", "0", "1", "1"),
            new("Display", "bUse64bitsHDRRenderTarget", "0", "0", "1"),
            new("Display", "iMaxAnisotropy", "4", "16", "16"),
            new("Grass", "fGrassStartFadeDistance", "1500.0000", "3500.0000", "7000.0000"),
            new("Imagespace", "bDoDepthOfField", "0", "0", "1"),
            new("LOD", "fLODFadeOutMultObjects", "5.0000", "10.0000", "12.0000"),
            new("LOD", "fLODFadeOutMultItems", "3.0000", "8.0000", "10.0000"),
            new("LOD", "fLODFadeOutMultActors", "5.0000", "10.0000", "12.0000"),
            new("TerrainManager", "fBlockLevel0Distance", "15000.0000", "25000.0000", "35000.0000"),
            new("TerrainManager", "fBlockLevel1Distance", "25000.0000", "40000.0000", "70000.0000"),
            new("TerrainManager", "fBlockMaximumDistance", "100000.0000", "150000.0000", "250000.0000"),
            new("TerrainManager", "fTreeLoadDistance", "25000.0000", "75000.0000", "75000.0000"),
            // 5'ten büyük değerde, modların değiştirdiği büyük kayaların uzak ve bulanık kopyası yakındaki asıl kayanın üstünde kalır.
            new("General", "uLargeRefLODGridSize", "5", "5", "5"),
            new("Display", "iNumFocusShadow", "1", "2", "4"),
            new("Particles", "iMaxDesired", "500", "750", "750"),
        };

        private static readonly Rule[] SkyrimLe =
        {
            new("Display", "iShadowMapResolution", "1024", "2048", "4096"),
            new("Display", "fShadowDistance", "2500.0000", "4000.0000", "8000.0000"),
            new("Display", "iMaxAnisotropy", "4", "16", "16"),
            new("Display", "iMultiSample", "0", "4", "8"),
            new("Grass", "fGrassStartFadeDistance", "3000.0000", "7000.0000", "7000.0000"),
            new("LOD", "fLODFadeOutMultObjects", "5.0000", "10.0000", "15.0000"),
            new("LOD", "fLODFadeOutMultItems", "3.0000", "8.0000", "15.0000"),
            new("LOD", "fLODFadeOutMultActors", "6.0000", "10.0000", "15.0000"),
        };

        // Basamaklar oyunun kendi Low / Medium / High dosyalarındaki aralıktadır.
        private static readonly Rule[] Fallout4 =
        {
            new("Display", "iShadowMapResolution", "1024", "2048", "2048"),
            new("Display", "fShadowDistance", "2000.0000", "3000.0000", "6000.0000", true),
            new("Display", "fDirShadowDistance", "2000.0000", "3000.0000", "6000.0000", true),
            new("Display", "uiOrthoShadowFilter", "1", "2", "3", true),
            new("Display", "uiShadowFilter", "1", "2", "3", true),
            new("Display", "iVolumetricLightingQuality", "0", "0", "1"),
            new("Display", "bVolumetricLightingEnable", "0", "1", "1", true),
            new("Display", "bSAOEnable", "0", "1", "1"),
            new("Display", "iMaxAnisotropy", "4", "16", "16"),
            new("LightingShader", "bScreenSpaceSubsurfaceScattering", "0", "0", "1"),
            new("LightingShader", "bScreenSpaceReflections", "0", "1", "1", true),
            new("Imagespace", "bMBEnable", "0", "0", "1"),
            new("Imagespace", "bDoDepthOfField", "0", "0", "1"),
            new("Grass", "fGrassStartFadeDistance", "1500.0000", "3500.0000", "7000.0000"),
            new("LOD", "fLODFadeOutMultObjects", "5.0000", "6.0000", "9.0000"),
            new("LOD", "fLODFadeOutMultItems", "2.0000", "3.0000", "6.0000"),
            new("LOD", "fLODFadeOutMultActors", "5.0000", "6.0000", "9.0000"),
            new("TerrainManager", "fBlockLevel0Distance", "15000.0000", "20000.0000", "30000.0000"),
            new("TerrainManager", "fBlockLevel1Distance", "25000.0000", "32000.0000", "60000.0000"),
            new("TerrainManager", "fBlockLevel2Distance", "75000.0000", "80000.0000", "110000.0000"),
            new("TerrainManager", "fBlockMaximumDistance", "100000.0000", "100000.0000", "180000.0000"),
            new("TerrainManager", "fSplitDistanceMult", "0.5000", "1.1000", "1.1000"),
            // En Yüksek ayarda bu iki değer sınırsızdır (9999999): uzaktaki her nesne tam ayrıntıyla çizilir, işlemci ve kart boşuna yorulur.
            new("Display", "fMeshLODLevel1FadeDist", "4000.0000", "4000.0000", "6000.0000"),
            new("Display", "fMeshLODLevel2FadeDist", "1600.0000", "3000.0000", "4000.0000"),
            new("TerrainManager", "fTreeLoadDistance", "25000.0000", "75000.0000", "75000.0000"),
            new("Display", "iMaxFocusShadows", "1", "2", "4"),
            new("Display", "iMaxDecalsPerFrame", "10", "30", "100"),
            new("Display", "iTexMipMapSkip", "1", "0", "0"),
            new("NVFlex", "bNVFlexEnable", "0", "0", "0"), // yeni kartlarda çökme nedeni
        };

        private static readonly Rule[] Gamebryo =
        {
            new("Display", "iMultiSample", "0", "2", "4"),
            new("Display", "iMaxAnisotropy", "4", "16", "16"),
            new("Display", "iShadowMapResolution", "512", "1024", "2048"),
            new("Display", "iActorShadowCountInt", "2", "4", "6"),
            new("Display", "iActorShadowCountExt", "1", "2", "4"),
            new("Display", "bTransparencyMultisampling", "0", "0", "1"),
            new("Imagespace", "bDoDepthOfField", "0", "0", "1"),
            new("Water", "iWaterReflectWidth", "256", "512", "1024"),
            new("Water", "iWaterReflectHeight", "256", "512", "1024"),
            new("Grass", "fGrassStartFadeDistance", "2000.0000", "5000.0000", "7000.0000"),
            new("LOD", "fLODFadeOutMultObjects", "5.0000", "10.0000", "15.0000"),
            new("LOD", "fLODFadeOutMultItems", "4.0000", "8.0000", "15.0000"),
            new("LOD", "fLODFadeOutMultActors", "6.0000", "10.0000", "15.0000"),
        };

        private static readonly Rule[] Oblivion =
        {
            new("Display", "iActorShadowCountInt", "2", "6", "10"),
            new("Display", "iActorShadowCountExt", "1", "3", "6"),
            new("Display", "iShadowFilter", "0", "1", "2"),
            new("Water", "bUseWaterReflectionsMisc", "0", "0", "1"),
            new("Water", "bUseWaterReflectionsTrees", "0", "1", "1"),
            new("Grass", "iMinGrassSize", "120", "80", "80"),
            new("LOD", "fLODFadeOutMultActors", "8.0000", "12.0000", "15.0000"),
            new("LOD", "fLODFadeOutMultItems", "5.0000", "10.0000", "15.0000"),
            new("LOD", "fLODFadeOutMultObjects", "8.0000", "15.0000", "15.0000"),
        };

        private static (string Folder, string File, Rule[] Rules)? For(GameType game) => game switch
        {
            GameType.SkyrimSE => ("Skyrim Special Edition", "SkyrimPrefs.ini", SkyrimSe),
            GameType.SkyrimLE => ("Skyrim", "SkyrimPrefs.ini", SkyrimLe),
            GameType.Fallout4 => ("Fallout4", "Fallout4Prefs.ini", Fallout4),
            GameType.FalloutNV => ("FalloutNV", "FalloutPrefs.ini", Gamebryo),
            GameType.Fallout3 => ("Fallout3", "FalloutPrefs.ini", Gamebryo),
            GameType.OblivionClassic => ("Oblivion", "Oblivion.ini", Oblivion),
            _ => null
        };

        public static bool Supports(GameType game) => For(game) != null;

        public static string? FileFor(GameType game, string? documents = null) => For(game) is { } g
            ? Path.Combine(documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", g.Folder, g.File) : null;

        /// <summary>Donanımın bu oyundaki karşılığı; her oyunun gereksinimi ayrıdır (GameNeeds).</summary>
        public static GraphicsPreset Recommend(GameType game, HardwareInfo hardware) => GameNeeds.For(game)?.Fit(hardware) ?? GraphicsPreset.Balanced;

        /// <summary>Listedeki bir kartın güçlü bir bilgisayarda bu oyunda alacağı ayar.</summary>
        public static GraphicsPreset ForCard(GameType game, int row) => Recommend(game, new HardwareInfo { Cores = 8, Memory = 16L << 30, Gpus = new[] { new GpuInfo("Kart", 0, (long)CardList[row].Gb << 30, 0, "") } });

        /// <summary>Kullanıcıya gösterilen liste: ekran belleği, örnek kartlar ve ayar. Sıra, HardwareInfo.GpuLevel basamağıdır.</summary>
        public static readonly IReadOnlyList<(string Memory, string Cards, int Gb)> CardList = new[]
        {
            ("3 GB ve altı", "GTX 750 / 960 / 1050, MX serisi, GTX 1060 3 GB", 2),
            ("4 - 6 GB", "RTX 3050 Laptop / 2060, GTX 1050 Ti / 1650 / 1660, RX 570 / 580 / 6500 XT, Arc A380", 4),
            ("8 GB", "RTX 2070 / 3060 Ti / 4060 / 5050 / 5060, GTX 1070 / 1080, RX 5700 / 6600 / 7600 / 9060 XT", 8),
            ("10 GB ve üstü", "RTX 3060 12 GB / 3080 / 4070 / 5070 ve üstü, RX 6700 XT / 7800 XT / 9070 ve üstü, Arc B580", 12),
        };

        /// <summary>Uygulanırsa değişecek satırlar; hiçbir şey yazılmaz.</summary>
        /// <param name="hardware">Verilirse önerilen ayarda her satır, yorduğu parçanın (ekran kartı, ekran belleği, işlemci) kaldırdığı basamakta yazılır.</param>
        public static List<IniChange> Plan(GameType game, GraphicsPreset preset, string? documents = null, HardwareInfo? hardware = null)
        {
            bool light = GameNeeds.For(game)?.Light == true;
            var budget = hardware != null && Recommend(game, hardware) == preset ? GraphicsBudget.For(hardware, light) : null;
            // Kullanıcının kendi seçtiği ayar da pilde bir basamak hafifler; fiş takılınca geri gelir.
            int chosen = hardware?.OnBattery == true && !light ? Math.Max(0, (int)preset - 1) : (int)preset;
            var changes = new List<IniChange>();
            if (For(game) is not { } g || FileFor(game, documents) is not { } file || !File.Exists(file)) return changes;
            var ini = IniText.Load(file);
            foreach (var r in g.Rules)
            {
                string after = (budget?.Limit(CostOf(r.Key) | (r.Heavy ? GraphicsCost.Heavy : 0)) ?? chosen) switch { 0 => r.Smooth, 1 => r.Balanced, _ => r.Quality };
                string? before = ini.Get(r.Section, r.Key);
                if (before == null || Same(before, after)) continue; // oyunun yazmadığı anahtar eklenmez
                changes.Add(new IniChange(file, r.Section, r.Key, before, after));
            }
            return changes;
        }

        /// <summary>Oyunun ayar dosyasında bulunan ve elle değiştirilebilen satırlar.</summary>
        public static List<GraphicsOption> Options(GameType game, string? documents = null)
        {
            if (For(game) is not { } g || FileFor(game, documents) is not { } file || !File.Exists(file)) return new();
            var ini = IniText.Load(file);
            return g.Rules.Select(r => (Rule: r, Now: ini.Get(r.Section, r.Key))).Where(x => x.Now != null)
                .Select(x => new GraphicsOption(x.Rule.Section, x.Rule.Key, x.Now!, x.Rule.Smooth, x.Rule.Balanced, x.Rule.Quality)).ToList();
        }

        /// <summary>Kullanıcının elle seçtiği değerler; yalnız bilinen satırlar ve bilinen basamaklar yazılır.</summary>
        public static int ApplyCustom(GameType game, IReadOnlyDictionary<string, string> chosen, string appDataRoot, string? documents = null) =>
            Write(game, Options(game, documents).Where(o => chosen.TryGetValue(o.Key, out var v) && !Same(o.Now, v) && (v == o.Low || v == o.Medium || v == o.High))
                .Select(o => new IniChange(FileFor(game, documents)!, o.Section, o.Key, o.Now, chosen[o.Key])).ToList(), appDataRoot);

        public static int Apply(GameType game, GraphicsPreset preset, string appDataRoot, string? documents = null, HardwareInfo? hardware = null) => Write(game, Plan(game, preset, documents, hardware), appDataRoot);

        /// <summary>Satırın yorduğu parça. Gölge mesafesi hem kartı hem işlemciyi, uzak arazi en çok belleği yorar.</summary>
        internal static GraphicsCost CostOf(string key) => key switch
        {
            "iShadowMapResolution" or "bUse64bitsHDRRenderTarget" or "iMultiSample" or "iWaterReflectWidth" or "iWaterReflectHeight" => GraphicsCost.Gpu | GraphicsCost.Memory,
            "iTexMipMapSkip" or "fSplitDistanceMult" or "fBlockLevel0Distance" or "fBlockLevel1Distance" or "fBlockLevel2Distance" or "fBlockMaximumDistance" or "uLargeRefLODGridSize" => GraphicsCost.Memory,
            "fTreeLoadDistance" or "iMaxDesired" => GraphicsCost.Memory | GraphicsCost.Cpu,
            "fShadowDistance" or "fDirShadowDistance" or "fInteriorShadowDistance" or "iNumFocusShadow" or "iMaxFocusShadows" or "iActorShadowCountInt" or "iActorShadowCountExt" => GraphicsCost.Gpu | GraphicsCost.Cpu,
            "fLODFadeOutMultItems" or "fLODFadeOutMultActors" => GraphicsCost.Cpu,
            "fMeshLODLevel1FadeDist" or "fMeshLODLevel2FadeDist" => GraphicsCost.Cpu | GraphicsCost.Gpu,
            "fLODFadeOutMultObjects" => GraphicsCost.Cpu | GraphicsCost.Memory,
            "bUseWaterReflectionsMisc" or "bUseWaterReflectionsTrees" => GraphicsCost.Gpu | GraphicsCost.Cpu,
            _ => GraphicsCost.Gpu
        };

        /// <summary>
        /// Başka bir program (NVIDIA App gibi) oyunun ayarını topluca değiştirmişse seçilen ayarı geri yazar. Birkaç satırlık fark kullanıcının
        /// kendi değişikliği sayılır, dokunulmaz.
        /// </summary>
        public static int Keep(GameType game, GraphicsPreset preset, string appDataRoot, string? documents = null, HardwareInfo? hardware = null) =>
            Plan(game, preset, documents, hardware) is { Count: >= 5 } changes ? Write(game, changes, appDataRoot) : 0;

        /// <summary>Önce dosyanın yedeği alınır, sonra yalnız değişen satırlar yazılır.</summary>
        private static int Write(GameType game, List<IniChange> changes, string appDataRoot)
        {
            if (changes.Count == 0) return 0;
            string file = changes[0].File, first = BackupFile(game, appDataRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(first)!);
            if (!File.Exists(first)) File.Copy(file, first); // ilk yedek kullanıcının kendi ayarıdır, üstüne yazılmaz
            var ini = IniText.Load(file);
            foreach (var c in changes) ini.Set(c.Section, c.Key, c.After);
            ini.Save(file);
            return changes.Count;
        }

        public static bool HasBackup(GameType game, string appDataRoot) => File.Exists(BackupFile(game, appDataRoot));

        /// <summary>Yalnız programın değiştirebildiği grafik satırları geri döner; oyunda sonradan yapılan diğer ayarlar korunur.</summary>
        public static int Restore(GameType game, string appDataRoot, string? documents = null)
        {
            string backup = BackupFile(game, appDataRoot);
            if (For(game) is not { } g || FileFor(game, documents) is not { } file || !File.Exists(backup) || !File.Exists(file)) return 0;
            var old = IniText.Load(backup);
            var ini = IniText.Load(file);
            int count = 0;
            foreach (var r in g.Rules)
                if (old.Get(r.Section, r.Key) is { } value && ini.Get(r.Section, r.Key) is { } now && now != value) { ini.Set(r.Section, r.Key, value); count++; }
            if (count > 0) ini.Save(file);
            File.Delete(backup);
            return count;
        }

        private static string BackupFile(GameType game, string appDataRoot) => Path.Combine(appDataRoot, "Performans", game.ToString(), "ilk_" + (For(game)?.File ?? "yok"));

        public static bool IsSame(string a, string b) => Same(a, b);

        private static bool Same(string a, string b) => a.Trim() == b ||
            double.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x) &&
            double.TryParse(b, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double y) && Math.Abs(x - y) < 0.0001;
    }

    /// <summary>Satır sırasını, yorumları ve kodlamayı bozmadan INI okur/yazar.</summary>
    internal sealed class IniText
    {
        private readonly List<string> _lines;
        private IniText(List<string> lines) => _lines = lines;

        public static IniText Load(string file) => new(Encoding.Latin1.GetString(File.ReadAllBytes(file)).Split('\n').ToList());

        private int Find(string section, string key)
        {
            bool inside = false;
            for (int i = 0; i < _lines.Count; i++)
            {
                string t = _lines[i].Trim();
                if (t.StartsWith('[')) { inside = t.Equals($"[{section}]", StringComparison.OrdinalIgnoreCase); continue; }
                int eq = t.IndexOf('=');
                if (inside && eq > 0 && t[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public string? Get(string section, string key) => Find(section, key) is >= 0 and var i ? _lines[i][(_lines[i].IndexOf('=') + 1)..].Trim() : null;

        public void Set(string section, string key, string value)
        {
            int i = Find(section, key);
            if (i >= 0) _lines[i] = _lines[i][..(_lines[i].IndexOf('=') + 1)] + value + (_lines[i].EndsWith('\r') ? "\r" : string.Empty);
        }

        public void Save(string file)
        {
            string temp = file + ".aether_yeni";
            File.WriteAllBytes(temp, Encoding.Latin1.GetBytes(string.Join('\n', _lines)));
            File.Move(temp, file, overwrite: true);
        }
    }
}
