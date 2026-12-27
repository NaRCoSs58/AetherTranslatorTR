using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ScreenPacingTests
    {
        private static double[] Times(int count, params int[] steps)
        {
            var t = new List<double> { 1 };
            for (int i = 0; i < count; i++) t.Add(t[^1] + steps[i % steps.Length] / 144.0);
            return t.ToArray();
        }

        [Fact]
        public void FreezesAreSeenAndNotBlamedOnTheGraphicsSetting()
        {
            var smooth = ScreenPacing.Summarize(Times(900, 3), 144);
            Assert.Equal((48, 0, 100), ((int)Math.Round(smooth.Fps), (int)smooth.FreezesPerMinute, (int)Math.Round(smooth.Even)));
            Assert.EndsWith("Akıcı.", ScreenPacing.Explain(smooth, 30));

            var frozen = ScreenPacing.Summarize(Times(900, 2, 3, 2, 3, 13), 144);
            Assert.InRange(frozen.FreezesPerMinute, 300, 400);
            Assert.InRange(frozen.LongestMs, 90, 91);
            Assert.Contains("grafik ayarından gelmiyor", ScreenPacing.Explain(frozen, 30));
            Assert.Contains("alt grafik ayarı", ScreenPacing.Explain(frozen, 97));
            Assert.Contains("eşit bölünmüyor", ScreenPacing.Explain(ScreenPacing.Summarize(Times(900, 2, 3, 2, 3, 2), 144), 30));
        }

        [Fact]
        public void SessionUsesScreenSamplesWhenFramesWereNotMeasured()
        {
            var start = new DateTime(2026, 12, 26, 18, 0, 0);
            var recorder = new SessionRecorder(("Balanced-1", "Balanced"), null, start);
            recorder.Add(new LoadSample(20, null, 8, 16, 30, null, null, null, null, null, null), null);
            Assert.Null(recorder.Screen);
            recorder.Add(new ScreenStats(10, 60, 40, 30, 0, 50, 144));
            recorder.Add(new ScreenStats(30, 40, 20, 97, 8, 40, 144));
            var s = recorder.Finish(start.AddMinutes(5))!;
            Assert.Equal((45d, 25d, 6d), (s.Fps, s.Low1, s.StuttersPerMinute));
            Assert.True(s.Measured);
        }

        [Fact]
        public void IdleCardKeepsItsSettingWhenOnlyFreezesRemain()
        {
            var pc = new HardwareInfo { Cores = 8, Memory = 16L << 30, Gpus = new[] { new GpuInfo("Kart", 0x10DE, 4L << 30, 0, "") } };
            PlaySession Played(double fps, double gpu) => new(DateTime.Now, "Balanced-1", "Balanced", 10, fps, 20, 12, gpu, null, 20, 50, pc.CardKey);
            Assert.Equal(GraphicsPreset.Balanced, BestSettings.For(GameType.Fallout4, pc, new[] { Played(59, 30) }).Preset);
            Assert.Equal(GraphicsPreset.Smooth, BestSettings.For(GameType.Fallout4, pc, new[] { Played(59, 96) }).Preset);
            Assert.Equal(GraphicsPreset.Smooth, BestSettings.For(GameType.Fallout4, pc, new[] { Played(38, 30) }).Preset);
        }

        [Fact]
        public void KeepingTheIdleUnitAwakeStartsAndStopsCleanly()
        {
            bool first = ScreenPacing.KeepAwake();
            Assert.Equal(first, ScreenPacing.KeepAwake()); // ikinci çağrı yenisini açmaz
            ScreenPacing.Rest();
            ScreenPacing.Rest();
        }
    }
}
