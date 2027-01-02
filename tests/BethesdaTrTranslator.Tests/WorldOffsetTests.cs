using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Çeviri dosyayı kaydırınca dünya kaydındaki hücre yerleri de güncellenmeli; yoksa harita gri ve boş kalır.</summary>
    [Collection("oyun sureci")]
    public class WorldOffsetTests
    {
        private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
        private static byte[] Sub(string type, byte[] data) => Join(Encoding.ASCII.GetBytes(type), BitConverter.GetBytes((ushort)data.Length), data);
        private static byte[] Text(string s) => Encoding.ASCII.GetBytes(s + "\0");
        private static byte[] Record(string type, uint id, int header, params byte[][] subs)
        {
            byte[] data = Join(subs);
            return Join(Encoding.ASCII.GetBytes(type), BitConverter.GetBytes((uint)data.Length), new byte[4], BitConverter.GetBytes(id), new byte[header - 16], data);
        }
        private static byte[] Group(byte[] label, int kind, int header, params byte[][] items)
        {
            byte[] data = Join(items);
            return Join(Encoding.ASCII.GetBytes("GRUP"), BitConverter.GetBytes((uint)(data.Length + header)), label, BitConverter.GetBytes(kind), new byte[header - 16], data);
        }
        private static byte[] Floats(float x, float y) => Join(BitConverter.GetBytes(x), BitConverter.GetBytes(y));
        private static byte[] Cell(uint id, string name, int x, int y, int header) =>
            Record("CELL", id, header, Sub("EDID", Text("C" + id)), Sub("FULL", Text(name)), Sub("XCLC", Join(BitConverter.GetBytes(x), BitConverter.GetBytes(y))));

        // 2x2 hücrelik dünya; sol üst köşe boş, tablo özgün dosyadaki gibi doğru.
        private static byte[] Plugin(int header)
        {
            byte[] head = Record("TES4", 0, header, Sub("HEDR", new byte[12]));
            byte[] world = Record("WRLD", 0x100, header, Sub("EDID", Text("Dunya")), Sub("FULL", Text("The Wasteland")), Sub("NAM0", Floats(-4096, -4096)), Sub("NAM9", Floats(0, 0)), Sub("OFST", new byte[16]));
            byte[] cells = Group(new byte[4], 4, header, Group(new byte[4], 5, header, Cell(0x101, "Old Town", -1, -1, header), Cell(0x102, "Long Road", 0, -1, header), Cell(0x103, "Hill", 0, 0, header)));
            byte[] file = Join(head, Group(Encoding.ASCII.GetBytes("WRLD"), 0, header, world, Group(BitConverter.GetBytes(0x100), 1, header, cells)));
            int start = Find(file, "WRLD", 1), table = Find(file, "OFST", 0) + 6;
            foreach (var (entry, cell) in new[] { (0, 0), (1, 1), (3, 2) })
                BitConverter.GetBytes(Find(file, "CELL", cell) - start).CopyTo(file, table + entry * 4);
            return file;
        }

        private static int Find(byte[] file, string type, int skip)
        {
            byte[] key = Encoding.ASCII.GetBytes(type);
            for (int i = 0; i + 4 <= file.Length; i++)
                if (file.AsSpan(i, 4).SequenceEqual(key) && skip-- == 0) return i;
            return -1;
        }

        private static void AssertOffsets(byte[] file)
        {
            int start = Find(file, "WRLD", 1), table = Find(file, "OFST", 0) + 6;
            Assert.Equal(new[] { Find(file, "CELL", 0) - start, Find(file, "CELL", 1) - start, 0, Find(file, "CELL", 2) - start },
                Enumerable.Range(0, 4).Select(i => BitConverter.ToInt32(file, table + i * 4)).ToArray());
        }

        [Theory]
        [InlineData(GameType.FalloutNV, 24)]
        [InlineData(GameType.Fallout3, 24)]
        [InlineData(GameType.OblivionClassic, 20)]
        public void TranslationKeepsTheCellPositionsOfTheWorldCorrect(GameType game, int header)
        {
            string path = Path.Combine(Path.GetTempPath(), "aether_ofst_" + Guid.NewGuid().ToString("N") + ".esm");
            try
            {
                byte[] original = Plugin(header);
                AssertOffsets(original);
                File.WriteAllBytes(path, original);
                var map = PluginRecordCodec.Extract(path, Encoding.Latin1, game).EmbeddedEntries
                    .ToDictionary(e => e.UniqueKey, e => e.OriginalText + " daha uzun bir ad");
                Assert.NotEmpty(map);

                byte[] translated = PluginRecordCodec.ApplyEmbeddedTranslations(path, map, Encoding.Latin1, game);

                Assert.NotEqual(original.Length, translated.Length);
                AssertOffsets(translated);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void RepairFixesAStaleTableAndLeavesACorrectOneAlone()
        {
            byte[] file = Plugin(24), good = file.ToArray();
            Assert.Equal(0, PluginRecordCodec.RepairWorldOffsets(file, GameType.FalloutNV));
            Assert.Equal(good, file);

            int table = Find(file, "OFST", 0) + 6;
            foreach (int entry in new[] { 0, 1, 3 }) BitConverter.GetBytes(BitConverter.ToInt32(file, table + entry * 4) - 365).CopyTo(file, table + entry * 4);
            Assert.Equal(3, PluginRecordCodec.RepairWorldOffsets(file, GameType.FalloutNV));
            Assert.Equal(good, file);
        }

        [Fact]
        public void OldInstallationWithAStaleTableIsRepairedOnceWithABackup()
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_harita_" + Guid.NewGuid().ToString("N"));
            try
            {
                string data = Path.Combine(root, "oyun", "Data"), file = Path.Combine(data, "FalloutNV.esm"), app = Path.Combine(root, "uygulama");
                Directory.CreateDirectory(data);
                byte[] good = Plugin(24), stale = good.ToArray();
                int table = Find(stale, "OFST", 0) + 6;
                BitConverter.GetBytes(BitConverter.ToInt32(stale, table) + 12).CopyTo(stale, table);
                File.WriteAllBytes(file, stale);
                var date = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(file, date);
                var profile = BethesdaTrTranslator.Core.Games.GameCatalog.GetByType(GameType.FalloutNV);

                int repaired = BethesdaTrTranslator.Core.Automation.LeftoverFixer.RepairMaps(profile, Path.Combine(root, "oyun"), app);
                if (BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(profile)) return;

                Assert.Equal(1, repaired);
                Assert.Equal(good, File.ReadAllBytes(file));
                Assert.Equal(date, File.GetLastWriteTimeUtc(file));
                Assert.Equal(stale, File.ReadAllBytes(Directory.GetFiles(Path.Combine(app, "ModLedger"), "FalloutNV.esm", SearchOption.AllDirectories).Single()));
                Assert.Equal(0, BethesdaTrTranslator.Core.Automation.LeftoverFixer.RepairMaps(profile, Path.Combine(root, "oyun"), app));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
