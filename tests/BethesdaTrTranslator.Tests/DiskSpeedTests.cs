using System;
using System.IO;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class DiskSpeedTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_disk_" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        [Fact]
        public void MeasuresBothWaysAndLeavesNothingBehind()
        {
            var speed = DiskSpeed.Measure(_root, 16);
            Assert.NotNull(speed);
            Assert.True(speed!.Write > 0 && speed.Read > 0);
            Assert.Empty(Directory.GetFiles(_root));
        }

        [Fact]
        public void BatteryNeverStartsAMeasurementButKeepsTheKnownOne()
        {
            Assert.Null(DiskSpeed.Remembered(_root, onBattery: true));
            Directory.CreateDirectory(Path.Combine(_root, "Performans"));
            File.WriteAllText(Path.Combine(_root, "Performans", "disk.json"), "{\"Write\":900,\"Read\":2100}");
            Assert.Equal(new DiskSpeed(900, 2100), DiskSpeed.Remembered(_root, onBattery: true));
        }

        [Theory]
        [InlineData(24, "DDR3")]
        [InlineData(26, "DDR4")]
        [InlineData(30, "LPDDR4")]
        [InlineData(34, "DDR5")]
        [InlineData(35, "LPDDR5")]
        [InlineData(2, "")]
        public void NamesTheMemoryKind(int code, string kind) => Assert.Equal(kind, MemoryModule.KindOf(code));
    }
}
