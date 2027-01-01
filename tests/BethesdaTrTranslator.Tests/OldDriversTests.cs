using System.Linq;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class OldDriversTests
    {
        private static string Block(string oem, string original, string classGuid, string version) =>
            $"Yayımlanan Ad:     {oem}\r\nÖzgün Ad:      {original}\r\nSağlayıcı Adı:      Acme\r\nSınıf Adı:         Printer\r\nSınıf GUID:         {classGuid}\r\nSürücü Sürümü:     {version}\r\nİmzalayan Adı:     Acme\r\n\r\n";

        private const string Printer = "{4d36e979-e325-11ce-bfc1-08002be10318}";
        private const string Display = "{4d36e968-e325-11ce-bfc1-08002be10318}";

        [Fact]
        public void OnlyUnusedOlderVersionsAreListed()
        {
            var all = OldDrivers.Parse(
                Block("oem1.inf", "a.inf", Printer, "01/02/2020 1.0.0.0") +
                Block("oem2.inf", "a.inf", Printer, "01/02/2022 2.0.0.0") +
                Block("oem3.inf", "b.inf", Printer, "01/02/2019 1.0.0.0") +
                Block("oem4.inf", "c.inf", Display, "01/02/2019 1.0.0.0") +
                Block("oem5.inf", "c.inf", Display, "01/02/2021 1.0.0.0"));
            Assert.Equal(5, all.Count);

            var old = OldDrivers.Select(all, "Sürücü Adı: oem2.inf");
            Assert.Equal(new[] { "oem1.inf", "oem4.inf" }, old.Select(p => p.Published));
            Assert.False(old[0].Protected);
            Assert.True(old[1].Protected);

            Assert.DoesNotContain(OldDrivers.Select(all, "Sürücü Adı: oem1.inf"), p => p.Published == "oem1.inf");
            Assert.Empty(OldDrivers.Select(all, ""));
            Assert.True(new OldDrivers.Package { Provider = "NVIDIA", ClassGuid = Printer }.Protected);
        }
    }
}
