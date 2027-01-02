using System;
using System.IO;
using System.Runtime.InteropServices;
using BethesdaTrTranslator.Core.Deployment;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Vortex açıkken yazılan Türkçe, Deploy'da "dosya dışarıdan değişti" sayılmamalı: bağ ve dosya tarihi korunur.</summary>
    public class LinkSafeTests
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateHardLink(string link, string existing, IntPtr security);

        [Fact]
        public void DeployedFileKeepsItsLinkAndDate()
        {
            if (!OperatingSystem.IsWindows()) return;
            string dir = Path.Combine(Path.GetTempPath(), "aether_link_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string staging = Path.Combine(dir, "staging.txt"), deployed = Path.Combine(dir, "deployed.txt");
                var date = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
                File.WriteAllText(staging, "English");
                File.SetLastWriteTimeUtc(staging, date);
                Assert.True(CreateHardLink(deployed, staging, IntPtr.Zero));

                LinkSafe.Write(deployed, System.Text.Encoding.UTF8.GetBytes("Türkçe metin"));

                Assert.Equal("Türkçe metin", File.ReadAllText(staging));
                Assert.True(LinkSafe.IsHardLinked(deployed));
                Assert.Equal(date, File.GetLastWriteTimeUtc(deployed));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}