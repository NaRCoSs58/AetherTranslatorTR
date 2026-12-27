using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class CrashCatcherTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aether_cokme_" + Guid.NewGuid().ToString("N"));
        public CrashCatcherTests() => Directory.CreateDirectory(Path.Combine(_dir, "oyun", "Data", "SKSE", "Plugins"));
        public void Dispose() => Directory.Delete(_dir, true);

        [Fact]
        public async Task Crash_IsRecorded_WithRecentlyAddedMods()
        {
            string install = Path.Combine(_dir, "oyun");
            File.WriteAllText(Path.Combine(install, "Data", "SKSE", "Plugins", "Yeni.dll"), "x");
            using var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 2 127.0.0.1 >nul & exit -1073741819") { CreateNoWindow = true, UseShellExecute = false })!;
            var record = await CrashCatcher.Start(GameType.SkyrimSE, install, _dir, p.Id)!.Result;
            Assert.Equal(0xC0000005, record!.Code);
            Assert.Contains("Yeni.dll", record.NewMods);
            Assert.Equal(record.When, CrashCatcher.Latest(GameType.SkyrimSE, _dir)!.When);
        }

        [Fact]
        public async Task NormalExit_LeavesNoRecord_AndOnlineGameIsNeverWatched()
        {
            using var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 2 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;
            Assert.Null(await CrashCatcher.Start(GameType.SkyrimSE, _dir, _dir, p.Id)!.Result);
            Assert.Null(CrashCatcher.Latest(GameType.SkyrimSE, _dir));
            Assert.Null(CrashCatcher.Start(GameType.Fallout76, _dir, _dir, Environment.ProcessId));
        }

        [Fact]
        public void Explain_NamesModFile_ButNotWindowsOrGameFiles()
        {
            CrashRecord R(string module, params string[] calls) => new(DateTime.Now, "çöktü", 0xC0000005, module, calls.ToList(), 3, new());
            Assert.Contains("Kotu.dll", CrashCatcher.Explain(R("Kotu.dll")).Detail);
            Assert.Contains("oyunun kendi dosyasında", CrashCatcher.Explain(R("SkyrimSE.exe", "ntdll.dll", "SkyrimSE.exe")).Detail);
            Assert.DoesNotContain("ntdll", CrashCatcher.Explain(R("ntdll.dll", "ntdll.dll", "Mod.dll")).Detail);
        }

        [Fact]
        public void RemovalCheck_NamesPluginsThatNeedTheMod()
        {
            string data = Path.Combine(_dir, "oyun", "Data"), mod = Path.Combine(_dir, "mod");
            Directory.CreateDirectory(mod);
            static byte[] Plugin(string? master)
            {
                byte[] body = master == null ? Array.Empty<byte>() : Encoding.ASCII.GetBytes("MAST").Concat(BitConverter.GetBytes((ushort)(master.Length + 1))).Concat(Encoding.ASCII.GetBytes(master + "\0")).ToArray();
                return Encoding.ASCII.GetBytes("TES4").Concat(BitConverter.GetBytes(body.Length)).Concat(new byte[16]).Concat(body).ToArray();
            }
            File.WriteAllBytes(Path.Combine(mod, "Ana.esm"), Plugin(null));
            File.WriteAllBytes(Path.Combine(data, "Ana.esm"), Plugin(null));
            File.WriteAllBytes(Path.Combine(data, "Yama.esp"), Plugin("Ana.esm"));
            File.WriteAllBytes(Path.Combine(data, "Baska.esp"), Plugin("Skyrim.esm"));
            string? warning = ModRemovalCheck.Warning(GameType.SkyrimSE, Path.Combine(_dir, "oyun"), mod, _dir);
            Assert.Contains("Yama", warning);
            Assert.DoesNotContain("Baska", warning);
            File.Delete(Path.Combine(data, "Yama.esp"));
            Assert.Null(ModRemovalCheck.Warning(GameType.SkyrimSE, Path.Combine(_dir, "oyun"), mod, _dir));
        }
    }
}
