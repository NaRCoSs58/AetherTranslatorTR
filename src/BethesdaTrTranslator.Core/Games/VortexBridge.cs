using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BethesdaTrTranslator.Core.Games
{
    public enum VortexAction { Ping, Enable, Disable, Remove, Delete }

    /// <summary>Vortex'in yanıtı. Deployed: değişiklik oyun klasörüne de işlendi. Archive: kaldırılan modun yeniden kurulabileceği arşiv.</summary>
    public sealed record VortexReply(bool Ok, bool Deployed, string Error, string Warning, string Archive = "");

    /// <summary>
    /// Modları Vortex'in kendisine açtırır, kapattırır ve kaldırtır. Vortex'e konan küçük eklenti (tools\vortex) istek
    /// dosyalarını okur; böylece Vortex'in listesi ile oyun klasörü hep aynı kalır.
    /// </summary>
    public static class VortexBridge
    {
        public const string ExtensionName = "aethertranslator-koprusu";
        private const string ResourcePrefix = "BethesdaTrTranslator.Core.Resources.vortex.";

        public static string Root { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "Vortex");

        public static string? VortexExe()
        {
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Vortex", "Vortex.exe");
            return File.Exists(exe) ? exe : null;
        }

        public static bool IsVortexRunning()
        {
            var all = Process.GetProcessesByName("Vortex");
            foreach (var p in all) p.Dispose();
            return all.Length > 0;
        }

        /// <summary>Eklentiyi Vortex'in veri klasörlerine koyar ya da yeniler. Bir dosya değiştiyse true.</summary>
        public static bool Install(IEnumerable<string>? vortexDataFolders = null)
        {
            bool changed = false;
            var folders = vortexDataFolders ?? VortexStateReader.StateDirectories().Select(d => Path.GetDirectoryName(d)!);
            foreach (string data in folders.Where(d => Directory.Exists(Path.Combine(d, "state.v2"))))
            {
                string target = Path.Combine(data, "plugins", ExtensionName);
                foreach (string name in new[] { "info.json", "index.js" })
                {
                    byte[] wanted = Resource(name);
                    string file = Path.Combine(target, name);
                    if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(wanted)) continue;
                    Directory.CreateDirectory(target);
                    File.WriteAllBytes(file, wanted);
                    changed = true;
                }
            }
            return changed;
        }

        private static byte[] Resource(string name)
        {
            using var s = typeof(VortexBridge).Assembly.GetManifestResourceStream(ResourcePrefix + name) ?? throw new InvalidDataException(name);
            using var m = new MemoryStream();
            s.CopyTo(m);
            // Satır sonu derlemeden derlemeye değişse de Vortex'teki dosya boşuna yenilenmez.
            return m.ToArray().Where(b => b != (byte)'\r').ToArray();
        }

        /// <summary>Çalışan Vortex eklentiyi yüklemiş mi (15 saniyede bir yenilenen işaret dosyası).</summary>
        public static bool IsReady(string? root = null)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root ?? Root, "hazir.json")));
                long age = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - doc.RootElement.GetProperty("zaman").GetInt64();
                using var info = JsonDocument.Parse(Resource("info.json"));
                if (doc.RootElement.GetProperty("surum").GetString() != info.RootElement.GetProperty("version").GetString()) return false; // eski eklenti bellekte
                return Math.Abs(age) < 90_000; // simge durumundaki Vortex'in zamanlayıcısı dakikada bire düşebilir
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return false; }
        }

        public static async Task<VortexReply> SendAsync(VortexAction action, string gameDomain, string modFolder, TimeSpan timeout, string? root = null, string archive = "", CancellationToken cancel = default)
        {
            root ??= Root;
            string id = Guid.NewGuid().ToString("N");
            string inbox = Path.Combine(root, "istek"), outbox = Path.Combine(root, "yanit");
            Directory.CreateDirectory(inbox);
            Directory.CreateDirectory(outbox);
            string request = Path.Combine(inbox, id + ".json"), reply = Path.Combine(outbox, id + ".json");
            string text = JsonSerializer.Serialize(new
            {
                islem = action switch { VortexAction.Enable => "ac", VortexAction.Disable => "kapat", VortexAction.Remove => "kaldir", VortexAction.Delete => "sil", _ => "yokla" },
                oyun = gameDomain,
                mod = modFolder,
                arsiv = archive,
                zaman = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
            await File.WriteAllTextAsync(request + ".tmp", text, new UTF8Encoding(false), cancel);
            File.Move(request + ".tmp", request);
            var clock = Stopwatch.StartNew();
            try
            {
                while (clock.Elapsed < timeout)
                {
                    if (File.Exists(reply))
                    {
                        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(reply, cancel));
                        var r = doc.RootElement;
                        string Text(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : string.Empty;
                        bool Flag(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
                        File.Delete(reply);
                        return new VortexReply(Flag("tamam"), Flag("dagitildi"), Text("hata"), Text("uyari"), Text("arsiv"));
                    }
                    await Task.Delay(200, cancel);
                }
            }
            finally
            {
                // Alınmamış istek geri çekilir; sonradan kendiliğinden çalışmaz.
                try { File.Delete(request); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return new VortexReply(false, false, "Vortex yanıt vermedi. Vortex'te yanıt bekleyen bir pencere olabilir.", string.Empty);
        }
    }
}
