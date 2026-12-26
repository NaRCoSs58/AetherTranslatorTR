using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class VortexBridgeTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aether_vortex_" + Guid.NewGuid().ToString("N"));
        public VortexBridgeTests() => Directory.CreateDirectory(_dir);
        public void Dispose() => Directory.Delete(_dir, true);

        [Fact]
        public void Install_WritesExtensionOnlyWhereVortexKeepsItsData_AndOnlyWhenChanged()
        {
            string used = Path.Combine(_dir, "a"), unused = Path.Combine(_dir, "b");
            Directory.CreateDirectory(Path.Combine(used, "state.v2"));
            Directory.CreateDirectory(unused);

            Assert.True(VortexBridge.Install(new[] { used, unused }));
            string plugin = Path.Combine(used, "plugins", VortexBridge.ExtensionName);
            using var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(plugin, "info.json")));
            Assert.Equal(VortexBridge.ExtensionName, info.RootElement.GetProperty("id").GetString());
            Assert.True(File.Exists(Path.Combine(plugin, "index.js")));
            Assert.False(Directory.Exists(Path.Combine(unused, "plugins")));

            Assert.False(VortexBridge.Install(new[] { used, unused }));
            File.WriteAllText(Path.Combine(plugin, "index.js"), "eski");
            Assert.True(VortexBridge.Install(new[] { used, unused }));
        }

        [Fact]
        public async Task Send_PassesRequest_AndReadsReply()
        {
            var vortex = Task.Run(async () =>
            {
                string inbox = Path.Combine(_dir, "istek");
                for (int i = 0; i < 200; i++, await Task.Delay(25))
                {
                    string? file = Directory.Exists(inbox) ? Directory.GetFiles(inbox, "*.json").FirstOrDefault() : null;
                    if (file == null) continue;
                    string request = File.ReadAllText(file);
                    File.Delete(file);
                    string reply = Path.Combine(_dir, "yanit", Path.GetFileName(file));
                    File.WriteAllText(reply + ".tmp", "{\"tamam\":true,\"dagitildi\":true,\"hata\":\"\",\"uyari\":\"\"}");
                    File.Move(reply + ".tmp", reply);
                    return request;
                }
                return string.Empty;
            });
            var result = await VortexBridge.SendAsync(VortexAction.Disable, "skyrimse", "Örnek Mod-1", TimeSpan.FromSeconds(10), _dir);
            Assert.True(result.Ok && result.Deployed);
            using var sent = JsonDocument.Parse(await vortex);
            Assert.Equal("kapat", sent.RootElement.GetProperty("islem").GetString());
            Assert.Equal("Örnek Mod-1", sent.RootElement.GetProperty("mod").GetString());
            Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "yanit")));
        }

        [Fact]
        public async Task Send_WithdrawsRequest_WhenVortexIsSilent()
        {
            var result = await VortexBridge.SendAsync(VortexAction.Remove, "skyrimse", "Mod", TimeSpan.FromMilliseconds(300), _dir);
            Assert.False(result.Ok);
            Assert.NotEmpty(result.Error);
            Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "istek")));
        }

        [Fact]
        public void IsReady_NeedsFreshHeartbeat()
        {
            Assert.False(VortexBridge.IsReady(_dir));
            void Beat(TimeSpan age, string version = "1.1.0") => File.WriteAllText(Path.Combine(_dir, "hazir.json"), $"{{\"surum\":\"{version}\",\"zaman\":{DateTimeOffset.UtcNow.Subtract(age).ToUnixTimeMilliseconds()}}}");
            Beat(TimeSpan.FromSeconds(5));
            Assert.True(VortexBridge.IsReady(_dir));
            Beat(TimeSpan.FromSeconds(5), "1.0.0");
            Assert.False(VortexBridge.IsReady(_dir));
            Beat(TimeSpan.FromMinutes(10));
            Assert.False(VortexBridge.IsReady(_dir));
        }
    }
}
