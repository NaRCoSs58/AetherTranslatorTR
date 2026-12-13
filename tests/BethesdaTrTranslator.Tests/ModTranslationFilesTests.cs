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
    /// <summary>Mod/MCM translation files: Interface\Translations\&lt;Mod&gt;_ENGLISH.txt ("$Key&lt;TAB&gt;text", UTF-16 LE).</summary>
    public class ModTranslationFilesTests
    {
        private static readonly UTF8Encoding Utf8 = new(false);
        private static readonly UnicodeEncoding Utf16 = new(false, true);

        private static byte[] Utf16File(string text) => Utf16.GetPreamble().Concat(Utf16.GetBytes(text)).ToArray();

        private sealed class Env : IDisposable
        {
            public string Root = Path.Combine(Path.GetTempPath(), $"ModTr_{Guid.NewGuid():N}");
            public string Data => Path.Combine(Root, "Data");
            public string ModOut => Path.Combine(Path.GetTempPath(), Path.GetFileName(Root) + "_ModOut");

            public Env(bool withArchivedFile)
            {
                Directory.CreateDirectory(Path.Combine(Data, "Interface", "Translations"));
                File.WriteAllBytes(Path.Combine(Root, "SkyrimSE.exe"), Array.Empty<byte>());
                using var ms = new MemoryStream();
                ms.Write(Encoding.ASCII.GetBytes("TES4"));
                ms.Write(BitConverter.GetBytes(0u));
                ms.Write(BitConverter.GetBytes(0x81u));
                ms.Write(new byte[12]);
                File.WriteAllBytes(Path.Combine(Data, "Skyrim.esm"), ms.ToArray());
                File.WriteAllBytes(Path.Combine(Data, "Skyrim - Misc.bsa"), EngineTests.BuildSyntheticBsaV105(
                    "Strings", "Skyrim_English.STRINGS",
                    StringsFileCodec.Write(new[] { new StringsEntry { Id = 1, Text = "Start New Adventure" } }, StringsFileKind.Strings, Utf8)));

                File.WriteAllBytes(Path.Combine(Data, "Interface", "Translations", "MyMod_ENGLISH.txt"),
                    Utf16File("$MYMOD_HELLO\tHello world\r\n$MYMOD_MENU\tOpen menu\r\n; comment line\r\n$MYMOD_EMPTY\t\r\n"));
                if (withArchivedFile)
                {
                    File.WriteAllBytes(Path.Combine(Data, "Skyrim - Patch.bsa"), EngineTests.BuildSyntheticBsaV105(
                        @"Interface\Translations", "ArchMod_ENGLISH.txt", Utf16File("$ARCH_KEY\tArchived text\r\n")));
                }
            }

            public void Dispose()
            {
                if (Directory.Exists(ModOut)) Directory.Delete(ModOut, recursive: true);
                if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
            }
        }

        private sealed class MapTranslator : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string t, CancellationToken ct = default) => Task.FromResult(t switch
            {
                "Hello world" => "Merhaba dünya ığüşöç",
                "Open menu" => "Menüyü aç",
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
        public void Scanner_ReadsLooseAndArchivedModTranslationFiles_ButNotForDirectInstall()
        {
            using var env = new Env(withArchivedFile: true);
            var detected = GameDetector.DetectFromManualFolder(env.Root, GameType.SkyrimSE);
            var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);

            var ws = PluginScanner.ExtractAllTranslatableText(detected.Profile!, detected.InstallPath, plugins, forceUtf8: true);
            var mod = ws.Entries.Where(e => e.SourceKind == TextSourceKind.InterfaceText).ToList();

            Assert.Equal(3, mod.Count); // MYMOD_HELLO, MYMOD_MENU, ARCH_KEY (comment/empty lines skipped)
            var hello = mod.Single(e => e.InterfaceKey == "$MYMOD_HELLO");
            Assert.Equal("Hello world", hello.OriginalText);
            Assert.Equal(@"Interface\Translations\MyMod_ENGLISH.txt", hello.StringsFilePathInOutput);
            Assert.Equal(@"Interface\Translations\ArchMod_ENGLISH.txt",
                mod.Single(e => e.InterfaceKey == "$ARCH_KEY").StringsFilePathInOutput);
            Assert.True(ws.OriginalStringsFileBytes.ContainsKey(@"Interface\Translations\MyMod_ENGLISH.txt"));

            var direct = PluginScanner.ExtractAllTranslatableText(detected.Profile!, detected.InstallPath, plugins, forceUtf8: true,
                includeModContent: false);
            Assert.DoesNotContain(direct.Entries, e => e.StringsFilePathInOutput.Contains("Translations", StringComparison.OrdinalIgnoreCase));
        }

        [Theory]
        [InlineData(LanguageDeploymentStrategy.ReplaceEnglishFiles, "MyMod_ENGLISH.txt")]
        [InlineData(LanguageDeploymentStrategy.AddTurkishLanguage, "MyMod_TURKISH.txt")]
        public async Task Pipeline_TranslatesModTranslationFiles_IntoTheRightFileName(LanguageDeploymentStrategy strategy, string expectedName)
        {
            using var env = new Env(withArchivedFile: false);
            byte[] original = File.ReadAllBytes(Path.Combine(env.Data, "Interface", "Translations", "MyMod_ENGLISH.txt"));
            var detected = GameDetector.DetectFromManualFolder(env.Root, GameType.SkyrimSE);
            var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedDefault();
            using var cache = new TranslationCacheDb(Path.Combine(env.Root, "cache.db"));
            var pipeline = new TranslationPipeline(glossary, cache, new MapTranslator());

            var res = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
            {
                InstallMode = InstallMode.ModManager,
                LanguageStrategy = strategy,
                OutputDirectory = env.ModOut,
                ModName = "ModTrMod",
                CreateZipArchive = false,
                PatchTurkishFontGlyphs = false
            });

            Assert.True(res.Audit.IsZeroErrorComplete);
            string outFile = Path.Combine(env.ModOut, "Interface", "Translations", expectedName);
            Assert.True(File.Exists(outFile));
            byte[] bytes = File.ReadAllBytes(outFile);
            Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes.Take(2).ToArray()); // UTF-16 LE BOM kept
            string text = new UnicodeEncoding(false, true, true).GetString(bytes, 2, bytes.Length - 2);
            Assert.Contains("$MYMOD_HELLO\tMerhaba dünya ığüşöç", text);
            Assert.Contains("$MYMOD_MENU\tMenüyü aç", text);
            Assert.Contains("; comment line", text);

            // The mod's own file is never touched.
            Assert.Equal(original, File.ReadAllBytes(Path.Combine(env.Data, "Interface", "Translations", "MyMod_ENGLISH.txt")));
            Assert.Equal(2, res.Coverage.BySource["INTERFACE"].Total);
        }
    }
}
