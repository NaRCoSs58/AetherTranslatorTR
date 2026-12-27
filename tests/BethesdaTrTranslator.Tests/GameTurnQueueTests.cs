using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class GameTurnQueueTests
    {
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task ThreeGamesRunOneAfterAnother_AndAFailureDoesNotStopTheRest()
        {
            var queue = new GameTurnQueue();
            var log = new List<string>();
            int running = 0, most = 0;
            async Task Run(string game, bool fails)
            {
                using var turn = await queue.EnterAsync(CancellationToken.None);
                lock (log) { log.Add(game); most = Math.Max(most, ++running); }
                await Task.Delay(30);
                lock (log) running--;
                if (fails) throw new InvalidOperationException(game);
            }
            var skyrim = Run("Skyrim", false);
            var fallout4 = Run("Fallout 4", true);
            var fallout3 = Run("Fallout 3", false);
            await Assert.ThrowsAsync<InvalidOperationException>(() => fallout4.WaitAsync(Limit));
            await Task.WhenAll(skyrim, fallout3).WaitAsync(Limit);
            Assert.Equal(new[] { "Skyrim", "Fallout 4", "Fallout 3" }, log);
            Assert.Equal(1, most);
            Assert.False(queue.IsBusy);
        }

        [Fact]
        public async Task CancelledWaitingGameLeavesTheQueue_NextOneStillStarts()
        {
            var queue = new GameTurnQueue();
            var first = await queue.EnterAsync(CancellationToken.None);
            using var stop = new CancellationTokenSource();
            var second = queue.EnterAsync(stop.Token);
            var third = queue.EnterAsync(CancellationToken.None);
            stop.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second.WaitAsync(Limit));
            Assert.False(third.IsCompleted);
            first.Dispose();
            first.Dispose(); // iki kez bırakmak sırayı bozmaz
            var turn = await third.WaitAsync(Limit);
            Assert.True(queue.IsBusy);
            turn.Dispose();
            Assert.False(queue.IsBusy);
        }

        [Theory]
        [InlineData(false, true)]  // modun kendi dosyası: bizim yazmadığımız dosya çeviriyi "tamamlanmadı" yapmaz
        [InlineData(true, false)]  // bizim yazdığımız dosya: bozuksa yakalanır
        public void DirectInstall_ChecksOnlyInterfaceFilesWeWrote(bool written, bool passes)
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_bom_" + Guid.NewGuid().ToString("N"));
            try
            {
                string dir = Path.Combine(root, "Data", "Interface", "Translations");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "Ornek_de.txt"), "$Ornek\tBeispiel");
                var backup = new BackupManifest();
                if (written) backup.Files.Add(new BackupFileRecord { RelativeDataPath = @"Interface\Translations\Ornek_de.txt" });
                var report = GameCompatibilityTester.VerifyDeployment(GameCatalog.GetByType(GameType.Fallout4), root,
                    new DeploymentResult { Mode = InstallMode.DirectInstall, OutputFolder = root, BackupCreated = backup }, new TranslationOptions());
                Assert.Equal(passes, !report.Summary.Contains("Ornek_de.txt"));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
