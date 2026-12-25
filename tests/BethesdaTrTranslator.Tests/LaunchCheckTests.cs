using System.Text;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class LaunchCheckTests
    {
        [Fact]
        public void MissingAddressLibraryAndOldLoaderAreReportedBeforeTheGameStarts()
        {
            string root = Path.Combine(Path.GetTempPath(), "acilis_" + Guid.NewGuid().ToString("N")), plugins = Path.Combine(root, "Data", "SKSE", "Plugins");
            var version = new Version(1, 7, 104, 0);
            string? Check() => LaunchCheck.Warning(root, "SKSE", "skse64", version);
            try
            {
                Assert.Null(Check());
                Directory.CreateDirectory(plugins);
                File.WriteAllText(Path.Combine(plugins, "Sade.dll"), "bagimsiz");
                Assert.Null(Check());
                File.WriteAllBytes(Path.Combine(plugins, "Ornek.dll"), Encoding.ASCII.GetBytes("MZ..Data/SKSE/Plugins/versionlib-{}.bin.."));
                File.WriteAllText(Path.Combine(plugins, "versionlib-1-6-1170-0.bin"), "");
                Assert.Contains("Ornek", Check());
                Assert.DoesNotContain("Sade", Check());
                File.WriteAllText(Path.Combine(plugins, "versionlib-1-7-104-0.bin"), "");
                Assert.Null(Check());
                File.WriteAllText(Path.Combine(root, "skse64_1_6_1170.dll"), "");
                Assert.Contains("SKSE", Check());
                File.WriteAllText(Path.Combine(root, "skse64_1_7_104.dll"), "");
                Assert.Null(Check());
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
