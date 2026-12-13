using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class PapyrusPipelineTests
    {
        private static readonly UTF8Encoding Utf8 = new(false);

        private sealed class Env : IDisposable
        {
            public string Root = Path.Combine(Path.GetTempPath(), $"Pex_{Guid.NewGuid():N}");
            public string Data => Path.Combine(Root, "Data");
            public string ModOut => Path.Combine(Path.GetTempPath(), Path.GetFileName(Root) + "_ModOut");

            public Env(bool looseScript, bool archivedScript)
            {
                Directory.CreateDirectory(Data);
                File.WriteAllBytes(Path.Combine(Root, "SkyrimSE.exe"), Array.Empty<byte>());
                // Minimal localized plugin + one strings entry so the run has a baseline.
                File.WriteAllBytes(Path.Combine(Data, "Skyrim.esm"), BuildLocalizedHeaderOnlyPlugin());
                byte[] strings = StringsFileCodec.Write(new[] { new StringsEntry { Id = 1, Text = "Start New Adventure" } },
                    StringsFileKind.Strings, Utf8);
                File.WriteAllBytes(Path.Combine(Data, "Skyrim - Misc.bsa"),
                    EngineTests.BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", strings));
                if (archivedScript)
                {
                    File.WriteAllBytes(Path.Combine(Data, "Skyrim - Patch.bsa"),
                        EngineTests.BuildSyntheticBsaV105("Scripts", "ArchScript.pex", PexFileCodecTests.BuildSamplePex()));
                }
                if (looseScript)
                {
                    Directory.CreateDirectory(Path.Combine(Data, "Scripts"));
                    File.WriteAllBytes(Path.Combine(Data, "Scripts", "MyScript.pex"), PexFileCodecTests.BuildSamplePex());
                }
            }

            public void Dispose()
            {
                if (Directory.Exists(ModOut)) Directory.Delete(ModOut, recursive: true);
                if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
            }
        }

        private static byte[] BuildLocalizedHeaderOnlyPlugin()
        {
            using var ms = new MemoryStream();
            ms.Write(Encoding.ASCII.GetBytes("TES4"));
            ms.Write(BitConverter.GetBytes(0u));
            ms.Write(BitConverter.GetBytes(0x81u));
            ms.Write(new byte[12]);
            return ms.ToArray();
        }

        private sealed class MapTranslator : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string t, CancellationToken ct = default) => Task.FromResult(t switch
            {
                "Hello traveler" => "Merhaba yolcu, şuraya ığüşöç",
                "Start New Adventure" => "Yeni Maceraya Başla",
                _ => "Türkçe " + t
            });
            public async Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
            {
                var list = new List<string>();
                foreach (var t in texts) list.Add(await TranslateAsync(t, ct));
                return list;
            }
        }

        [Fact]
        public void Scanner_FindsLooseAndArchivedScripts_ButNotInDirectInstallMode()
        {
            using var env = new Env(looseScript: true, archivedScript: true);
            var detected = GameDetector.DetectFromManualFolder(env.Root, GameType.SkyrimSE);
            var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);

            var ws = PluginScanner.ExtractAllTranslatableText(detected.Profile!, detected.InstallPath, plugins, forceUtf8: true);
            var pex = ws.Entries.Where(e => e.SourceKind == TextSourceKind.PapyrusScript).ToList();
            Assert.Equal(2, pex.Count); // one "Hello traveler" per script; "MyKey" is never extracted
            Assert.All(pex, e => Assert.Equal("Hello traveler", e.OriginalText));
            Assert.Contains(pex, e => e.StringsFilePathInOutput.Equals(@"Scripts\MyScript.pex", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(pex, e => e.StringsFilePathInOutput.Equals(@"Scripts\ArchScript.pex", StringComparison.OrdinalIgnoreCase));

            var direct = PluginScanner.ExtractAllTranslatableText(detected.Profile!, detected.InstallPath, plugins, forceUtf8: true,
                includeModContent: false);
            Assert.DoesNotContain(direct.Entries, e => e.SourceKind == TextSourceKind.PapyrusScript);
        }

        [Fact]
        public async Task Pipeline_TranslatesScriptsIntoTheModOutput_AndKeepsDataLiteralsAndGameFilesIntact()
        {
            using var env = new Env(looseScript: true, archivedScript: false);
            byte[] originalLoose = File.ReadAllBytes(Path.Combine(env.Data, "Scripts", "MyScript.pex"));
            var detected = GameDetector.DetectFromManualFolder(env.Root, GameType.SkyrimSE);
            var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedDefault();
            using var cache = new TranslationCacheDb(Path.Combine(env.Root, "cache.db"));
            var pipeline = new TranslationPipeline(glossary, cache, new MapTranslator());

            var res = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
            {
                InstallMode = InstallMode.ModManager,
                OutputDirectory = env.ModOut,
                ModName = "PexMod",
                CreateZipArchive = true,
                PatchTurkishFontGlyphs = false
            });

            Assert.True(res.Audit.IsZeroErrorComplete);
            Assert.True(res.GameTest.Passed);
            Assert.Equal(1, res.GameTest.VerifiedScripts);
            Assert.Equal(1, res.Deployment.ScriptsWritten);

            string outPex = Path.Combine(env.ModOut, "Scripts", "MyScript.pex");
            Assert.True(File.Exists(outPex));
            var script = PexFileCodec.Read(File.ReadAllBytes(outPex));
            var all = Enumerable.Range(0, script.StringCount).Select(i => script.GetString(i, Utf8)).ToList();
            Assert.Contains("Merhaba yolcu, şuraya ığüşöç", all);
            Assert.DoesNotContain("Hello traveler", all);
            Assert.Contains("MyKey", all);
            Assert.Contains("notification", all); // function names untouched

            // The user's original script is never modified.
            Assert.Equal(originalLoose, File.ReadAllBytes(Path.Combine(env.Data, "Scripts", "MyScript.pex")));

            using (var zip = System.IO.Compression.ZipFile.OpenRead(res.Deployment.ZipPath!))
                Assert.Contains(zip.Entries, e => e.FullName.Equals("Data/Scripts/MyScript.pex", StringComparison.OrdinalIgnoreCase));

            Assert.Equal(1, res.Coverage.BySource["PAPYRUS"].Total);
            Assert.Equal(1, res.Coverage.BySource["PAPYRUS"].Translated);
        }

        [Fact]
        public void CompatibilityTesterRejectsACorruptScriptInTheOutput()
        {
            using var env = new Env(looseScript: false, archivedScript: false);
            Directory.CreateDirectory(Path.Combine(env.ModOut, "Strings"));
            Directory.CreateDirectory(Path.Combine(env.ModOut, "Scripts"));
            File.WriteAllBytes(Path.Combine(env.ModOut, "Strings", "Skyrim_English.STRINGS"),
                StringsFileCodec.Write(new[] { new StringsEntry { Id = 1, Text = "x" } }, StringsFileKind.Strings, Utf8));
            File.WriteAllBytes(Path.Combine(env.ModOut, "Scripts", "Broken.pex"), new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            var detected = GameDetector.DetectFromManualFolder(env.Root, GameType.SkyrimSE);

            var report = Core.Deployment.GameCompatibilityTester.VerifyDeployment(detected.Profile!, env.Root,
                new Core.Deployment.DeploymentResult { OutputFolder = env.ModOut },
                new TranslationOptions { PatchTurkishFontGlyphs = false });

            Assert.False(report.Passed);
            Assert.Contains("Broken.pex", report.Summary);
        }
    }
}
