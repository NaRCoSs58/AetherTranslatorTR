using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModAutoTranslatorTests
    {
        [Fact]
        public void Fallout76_And_Remastered_Unsupported()
        {
            Assert.False(ModAutoTranslator.IsSupported(GameType.Fallout76));
            Assert.False(ModAutoTranslator.IsSupported(GameType.OblivionRemastered));
            Assert.True(ModAutoTranslator.IsSupported(GameType.SkyrimSE));
            Assert.True(ModAutoTranslator.IsSupported(GameType.Fallout4));
            Assert.True(ModAutoTranslator.IsSupported(GameType.OblivionClassic));
        }

        [Fact]
        public async Task RunAsync_Fallout76_ReturnsUnsupported()
        {
            var r = await ModAutoTranslator.RunAsync(new GameProfile { GameType = GameType.Fallout76 }, "x",
                (_, _, _) => Task.FromResult<string?>(null), null, CancellationToken.None);
            Assert.Equal(AutoModRunStatus.Unsupported, r.Status);
        }

        [Fact]
        public void Decide_Skips_WhenTranslatedHashMatches()
        {
            var e = new ModLedgerEntry { OriginalHash = "A", TranslatedHash = "B" };
            Assert.Equal(ModLedgerAction.SkipAlreadyTranslated, ModLedger.Decide(e, "B", true));
            Assert.Equal(ModLedgerAction.SkipAlreadyTranslated, ModLedger.Decide(e, "b", false));
        }

        [Fact]
        public void Decide_Retranslates_WhenModUpdatedOrRestored()
        {
            var e = new ModLedgerEntry { OriginalHash = "A", TranslatedHash = "B" };
            Assert.Equal(ModLedgerAction.Translate, ModLedger.Decide(e, "C", true));  // mod updated
            Assert.Equal(ModLedgerAction.Translate, ModLedger.Decide(e, "A", true));  // restored original
            Assert.Equal(ModLedgerAction.Translate, ModLedger.Decide(null, "A", true)); // never translated
        }

        [Fact]
        public void Decide_AdvisorNo_NotTranslatable()
        {
            Assert.Equal(ModLedgerAction.SkipNotTranslatable, ModLedger.Decide(null, "A", false));
            var e = new ModLedgerEntry { OriginalHash = "A", TranslatedHash = "B" };
            Assert.Equal(ModLedgerAction.SkipNotTranslatable, ModLedger.Decide(e, "C", false));
        }

        [Fact]
        public void Ledger_RoundTrips_AndDetectsGameUpdate()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ledger_" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = ModLedger.DefaultPathFor(GameType.SkyrimSE, dir);
                var l = new ModLedger(path);
                l.Load();
                Assert.False(l.UpdateGameSignature("1.0|10|1")); // first run: just records
                l.Record(@"C:\Mods\A.esp", "O", "T", "bk");
                l.Save();

                var l2 = new ModLedger(path);
                l2.Load();
                Assert.Equal("T", l2.Get(@"c:\mods\a.esp")!.TranslatedHash);
                Assert.False(l2.UpdateGameSignature("1.0|10|1"));
                Assert.True(l2.UpdateGameSignature("1.1|11|2"));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Fact]
        public void HashFiles_ChangesWhenFileChanges()
        {
            string f = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(f, new byte[] { 1, 2, 3 });
                string h1 = ModLedger.HashFiles(new[] { f });
                File.WriteAllBytes(f, new byte[] { 1, 2, 4 });
                Assert.NotEqual(h1, ModLedger.HashFiles(new[] { f }));
            }
            finally { File.Delete(f); }
        }
    }
}
