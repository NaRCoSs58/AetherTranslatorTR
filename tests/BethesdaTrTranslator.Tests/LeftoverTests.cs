using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    [Collection("oyun sureci")] // oyun açık mı denetimi ortak ve değiştirilebilir; bu testler aynı anda koşmaz
    public sealed class LeftoverTests
    {
        private static LeftoverRules Rules(char code = 'F') => new(new[] { "F=\tMetal Scrap\tHurda Metal", "F~\tReactor şu anda\tReaktör şu anda", "S~\tKing\tKral", "*!\tPiper Wright" }, code);

        [Theory]
        [InlineData(" Metal Scrap ", " Hurda Metal ")]
        [InlineData("Metal Scrap yığını", "Metal Scrap yığını")]
        [InlineData("Dikkat: Reactor şu anda kapalı", "Dikkat: Reaktör şu anda kapalı")]
        [InlineData("Reactor şu andaki", "Reactor şu andaki")]
        [InlineData("King", "King")]
        public void OnlyTheListedTextOfThatGameChanges(string text, string expected) => Assert.Equal(expected, Rules().Fix(text));

        [Fact]
        public void KeptNamesAreRemovedBeforeLookingForEnglish() => Assert.DoesNotContain("Piper", Rules().WithoutKept("Bunu Piper Wright söyledi"));

        [Theory]
        [InlineData(GameType.Fallout4), InlineData(GameType.SkyrimSE), InlineData(GameType.OblivionClassic)]
        public void ShippedTableLoadsAndNeverUndoesItself(GameType game)
        {
            var rules = LeftoverRules.For(game);
            using var s = typeof(LeftoverRules).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.kalanlar_tr.txt")!;
            char code = game == GameType.SkyrimSE ? 'S' : game == GameType.OblivionClassic ? 'O' : 'F';
            var rows = new StreamReader(s, Encoding.UTF8).ReadToEnd().Replace("\r", "").Split('\n').Where(l => l.Length > 0 && l[0] == code && l[1] != '!').Select(l => l.Split('\t')).ToList();
            Assert.NotEmpty(rows);
            var unstable = rows.Where(r => rules.Fix(rules.Fix(r[1])) != rules.Fix(r[1])).Select(r => r[1]).ToList();
            Assert.True(unstable.Count == 0, string.Join(" | ", unstable));
        }

        [Fact]
        public void FixWritesTheLineKeepsTheDateAndStoresABackup()
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_kalan_" + Guid.NewGuid().ToString("N"));
            try
            {
                string rel = Path.Combine("Interface", "Translate_en.txt"), file = Path.Combine(root, "oyun", "Data", rel);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, "$DIRT\t\t\tDIRT\r\n$TAMAM\tTamam\r\n", Encoding.Unicode);
                var date = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(file, date);
                byte[] old = File.ReadAllBytes(file);
                var report = new RemainingEnglishReport();
                report.All.Total = 10;
                report.Fixable.Add((new TranslatableEntry { SourceKind = TextSourceKind.InterfaceText, InterfaceKey = "$DIRT", StringsFilePathInOutput = rel, OriginalText = "\t\tDIRT" }, "\t\tDIRT", "\t\tKİR"));

                var result = LeftoverFixer.Apply(GameCatalog.GetByType(GameType.Fallout4), Path.Combine(root, "oyun"), report, Path.Combine(root, "veri"));

                Assert.Equal((1, 1), (result.Lines, result.Files));
                Assert.Equal("$DIRT\t\t\tKİR\r\n$TAMAM\tTamam\r\n", File.ReadAllText(file, Encoding.Unicode));
                Assert.Equal(date, File.GetLastWriteTimeUtc(file));
                Assert.Equal(old, File.ReadAllBytes(Path.Combine(result.Backup, rel)));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Fact]
        public void BackgroundCompletionReadsOnlyWhenSomethingChanged()
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_tamam_" + Guid.NewGuid().ToString("N")), install = Path.Combine(root, "oyun");
            try
            {
                Directory.CreateDirectory(Path.Combine(install, "Data", "Interface"));
                var game = GameCatalog.GetByType(GameType.Fallout4);
                Assert.NotNull(LeftoverFixer.CompleteIfChanged(game, install, null, root));
                Assert.Null(LeftoverFixer.CompleteIfChanged(game, install, null, root));
                File.WriteAllText(Path.Combine(install, "Data", "Interface", "Translate_en.txt"), "$TAMAM\tTamam\r\n", Encoding.Unicode);
                Assert.NotNull(LeftoverFixer.CompleteIfChanged(game, install, null, root));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Fact]
        public void GameWithoutATurkishPatchIsLeftAlone()
        {
            var report = new RemainingEnglishReport();
            report.All.Total = 10; report.All.English = 8;
            report.Fixable.Add((new TranslatableEntry(), "a", "b"));
            var result = LeftoverFixer.Apply(GameCatalog.GetByType(GameType.Fallout4), Path.GetTempPath(), report, Path.GetTempPath());
            Assert.Equal(0, result.Files);
            Assert.Single(result.Skipped);
        }
    }
}