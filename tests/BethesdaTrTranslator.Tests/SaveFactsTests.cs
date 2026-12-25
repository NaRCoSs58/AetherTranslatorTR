using System.Text;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class SaveFactsTests
    {
        private static readonly DateTime When = new(2026, 12, 25, 20, 0, 0);

        private static void Text(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s); w.Write((ushort)b.Length); w.Write(b); }

        private static byte[] PluginList()
        {
            using var m = new MemoryStream(); using var w = new BinaryWriter(m);
            w.Write((byte)3); Text(w, "Skyrim.esm"); Text(w, "Acik.esp"); Text(w, "Kapali.esp");
            w.Write((ushort)1); Text(w, "Silinmis.esl");
            return m.ToArray();
        }

        private static byte[] Body(string? gameVersion, int fileStart)
        {
            using var m = new MemoryStream(); using var w = new BinaryWriter(m);
            w.Write((byte)78); if (gameVersion != null) Text(w, gameVersion);
            byte[] list = PluginList(); w.Write(list.Length); w.Write(list);
            int misc = (int)m.Position + 100;
            w.Write(0); w.Write(0); w.Write(misc + fileStart); w.Write(new byte[88]);
            w.Write(0); w.Write(40); w.Write(2);
            Text(w, "People Killed"); w.Write((byte)3); w.Write(115);
            Text(w, "Books Read"); w.Write((byte)1); w.Write(181);
            return m.ToArray();
        }

        private static byte[] Modern(bool skyrim, bool broken = false)
        {
            using var h = new MemoryStream(); using var w = new BinaryWriter(h);
            w.Write(skyrim ? 12 : 15); w.Write(1); Text(w, "Işık"); w.Write(21); Text(w, "Ayaz Köyü"); w.Write(2); w.Write(2);
            if (skyrim) w.Write((ushort)2);
            using var f = new MemoryStream(); using var o = new BinaryWriter(f);
            o.Write(Encoding.ASCII.GetBytes(skyrim ? "TESV_SAVEGAME" : "FO4_SAVEGAME")); o.Write((int)h.Length); o.Write(h.ToArray()); o.Write(new byte[16]);
            int start = (int)f.Position;
            byte[] body = Body(skyrim ? null : "1.11", start);
            if (skyrim)
            {
                // yalnız düz bayt taşıyan LZ4 bloğu
                using var z = new MemoryStream(); z.WriteByte(0xF0); int left = body.Length - 15; while (left >= 255) { z.WriteByte(255); left -= 255; } z.WriteByte((byte)left); z.Write(body);
                o.Write(body.Length); o.Write((int)z.Length); o.Write(z.ToArray());
            }
            else o.Write(body);
            byte[] all = f.ToArray();
            return broken ? all[..(start + 20)] : all;
        }

        [Theory, InlineData(true), InlineData(false)]
        public void ModernSaveGivesNameLevelPlaceAndStatistics(bool skyrim)
        {
            var s = SaveFacts.Read(Modern(skyrim), When)!;
            Assert.Equal(("Işık", 21, "Ayaz Köyü"), (s.Player, s.Level, s.Location));
            Assert.Equal(115, s["People Killed"]);
            Assert.Equal(181, s["Books Read"]);
            Assert.Equal(0, s["Yok"]);
            Assert.Equal(new[] { "Skyrim.esm", "Acik.esp", "Kapali.esp", "Silinmis.esl" }, s.Plugins);
        }

        [Fact]
        public void SaveThatNeedsClosedOrDeletedPluginsIsReported()
        {
            string root = Path.Combine(Path.GetTempPath(), "kayit_" + Guid.NewGuid().ToString("N")), data = Path.Combine(root, "Data"), list = Path.Combine(root, "Skyrim Special Edition", "plugins.txt");
            string saves = Path.Combine(root, "My Games", "Skyrim Special Edition", "Saves");
            string? Check() => LaunchCheck.SaveWarning(Core.Models.GameType.SkyrimSE, root, root, root);
            try
            {
                foreach (string d in new[] { data, saves, Path.GetDirectoryName(list)! }) Directory.CreateDirectory(d);
                File.WriteAllBytes(Path.Combine(saves, "Autosave1.ess"), Modern(true));
                foreach (string p in new[] { "Skyrim.esm", "Acik.esp", "Kapali.esp" }) File.WriteAllText(Path.Combine(data, p), "");
                File.WriteAllText(list, "*Acik.esp\r\nKapali.esp\r\n");
                string note = Check()!;
                Assert.Contains("Kapalı: Kapali.", note);
                Assert.Contains("Silinmiş: Silinmis.", note);
                Assert.DoesNotContain("Skyrim,", note);
                Assert.DoesNotContain("Acik", note);
                File.WriteAllText(list, "*Acik.esp\r\n*Kapali.esp\r\n");
                File.WriteAllText(Path.Combine(root, "Skyrim.ccc"), "Silinmis.esl\r\n");
                File.WriteAllText(Path.Combine(data, "Silinmis.esl"), "");
                Assert.Null(Check());
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Theory, InlineData(true), InlineData(false)]
        public void HalfWrittenSaveKeepsOnlyTheHeader(bool skyrim)
        {
            var s = SaveFacts.Read(Modern(skyrim, broken: true), When)!;
            Assert.Equal(21, s.Level);
            Assert.Empty(s.Stats);
        }

        [Theory, InlineData(true), InlineData(false)]
        public void OldFalloutHeaderIsReadWithAndWithoutTheLanguageField(bool newVegas)
        {
            using var m = new MemoryStream(); using var w = new BinaryWriter(m);
            void Bar() => w.Write((byte)'|');
            void Field(string s) { w.Write((ushort)s.Length); Bar(); w.Write(Encoding.ASCII.GetBytes(s)); Bar(); }
            w.Write(Encoding.ASCII.GetBytes("FO3SAVEGAME")); w.Write(100); w.Write(48); Bar();
            if (newVegas) { w.Write(new byte[64]); Bar(); }
            w.Write(512); Bar(); w.Write(288); Bar(); w.Write(1); Bar();
            Field("Kurye"); Field("Avare"); w.Write(7); Bar(); Field("Goodsprings"); Field("012.05.19");
            var s = SaveFacts.Read(m.ToArray(), When)!;
            Assert.Equal(("Kurye", 7, "Goodsprings", (TimeSpan?)new TimeSpan(12, 5, 19)), (s.Player, s.Level, s.Location, s.Played));
        }

        [Fact]
        public void AnythingElseIsIgnored()
        {
            Assert.Null(SaveFacts.Read(Array.Empty<byte>(), When));
            Assert.Null(SaveFacts.Read(Encoding.ASCII.GetBytes("TESV_SAVEGAME"), When));
            Assert.Null(SaveFacts.Read(new byte[5000], When));
            Assert.Null(SaveFacts.Latest("Olmayan Oyun", Path.GetTempPath()));
        }
    }
}
