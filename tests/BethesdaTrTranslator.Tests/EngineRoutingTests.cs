using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class EngineRoutingTests
    {
        [Fact]
        public void Auto_PrefersFastClients5_WhenHealthyAndUnthrottled()
        {
            using var t = new KeylessOnlineTranslator();
            for (int i = 0; i < 6; i++)
                Assert.False(t.ShouldPreferBingFirst(TranslationEngineMode.AutoMultiEngine, true, true));
        }

        [Fact]
        public void BingOnly_AlwaysBing_GoogleOnly_NeverBing()
        {
            using var t = new KeylessOnlineTranslator();
            Assert.True(t.ShouldPreferBingFirst(TranslationEngineMode.BingOnly, true, false));
            Assert.False(t.ShouldPreferBingFirst(TranslationEngineMode.GoogleOnly, false, true));
        }

        [Fact]
        public void Clients5Failure_OpensBreaker_RoutesToBing()
        {
            using var t = new KeylessOnlineTranslator();
            t.SimulateClients5FailureForTest(throttled: false);
            Assert.True(t.ShouldPreferBingFirst(TranslationEngineMode.AutoMultiEngine, true, true));
        }

        [Fact]
        public void Clients5Throttle_StartsPacing_AndCapsBackoff()
        {
            using var t = new KeylessOnlineTranslator();
            t.SimulateClients5FailureForTest(throttled: true);
            Assert.Equal(250, t.Clients5PaceMsForTest);
            for (int i = 0; i < 10; i++) t.SimulateClients5FailureForTest(throttled: true);
            Assert.Equal(3000, t.Clients5PaceMsForTest);
            Assert.Equal(20, KeylessOnlineTranslator.CalculateExponentialBackoffSeconds(10, 2, 20));
        }

        [Theory]
        [InlineData("Bring <Alias=Item> here.", "<Alias=Item> buraya getir.", true)]
        [InlineData("Bring <Alias=Item> here.", "Buraya getir.", false)]
        [InlineData("You gained %d points.", "%d puan kazandın.", true)]
        [InlineData("You gained %d points.", "Puan kazandın.", false)]
        public void CacheGate_RejectsTokenLoss(string src, string tr, bool ok) =>
            Assert.Equal(ok, TranslationPipeline.IsCacheSafe(src, tr));
    }
}
