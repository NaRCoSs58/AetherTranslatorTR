using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class NameConsistencyTests
    {
        [Fact]
        public void MaskHidesProtectedNamesAndTags_RestoreBringsThemBack()
        {
            var names = new ProtectedNameSet(new[] { "Ulfric Stormcloak", "Hadvar" });
            var masked = TagProtector.Mask("Hadvar told <Alias=Player> that Ulfric Stormcloak's men won.", names);

            Assert.DoesNotContain("Hadvar", masked.MaskedText);
            Assert.DoesNotContain("Ulfric", masked.MaskedText);
            Assert.DoesNotContain("<Alias", masked.MaskedText);

            string fakeTurkish = Regex.Replace(masked.MaskedText, @"\bthat\b", "dedi ki");
            string restored = TagProtector.Restore(fakeTurkish, masked.Tokens);
            Assert.Contains("Hadvar", restored);
            Assert.Contains("Ulfric Stormcloak's", restored);
            Assert.Contains("<Alias=Player>", restored);
        }

        [Fact]
        public void NamesMatchWholeWordsOnly()
        {
            var names = new ProtectedNameSet(new[] { "Hadvar" });
            var masked = TagProtector.Mask("Hadvarson is not Hadvar.", names);
            Assert.StartsWith("Hadvarson", masked.MaskedText);
            Assert.Single(masked.Tokens);
        }

        [Fact]
        public void PreservedRequiresEveryNameOccurrenceInTheTranslation()
        {
            var names = new ProtectedNameSet(new[] { "Ulfric Stormcloak" });
            Assert.True(names.Preserved("Ulfric Stormcloak wants war.", "Ulfric Stormcloak savaş istiyor."));
            Assert.False(names.Preserved("Ulfric Stormcloak wants war.", "Ulfric Fırtınapelerin savaş istiyor."));
            Assert.True(names.Preserved("No names here.", "Burada ad yok."));
            Assert.True(ProtectedNameSet.Empty.Preserved("Ulfric Stormcloak", "anything"));
        }

        [Fact]
        public void GlossaryConsistencyPassDoesNotRewriteProtectedNames()
        {
            var glossary = new TurkishGlossary();
            glossary.AddOrUpdate("Stormcloak", "Fırtınapelerin");
            glossary.RebuildPhraseRules();
            const string src = "Ulfric Stormcloak leads every Stormcloak.";
            const string tr = "Ulfric Stormcloak her Stormcloak askerine liderlik eder.";

            Assert.Equal("Ulfric Fırtınapelerin her Fırtınapelerin askerine liderlik eder.",
                glossary.ApplyPostTranslationConsistency(src, tr, GameFamily.Skyrim));

            glossary.SetProtectedNames(new ProtectedNameSet(new[] { "Ulfric Stormcloak" }));
            Assert.Equal("Ulfric Stormcloak her Fırtınapelerin askerine liderlik eder.",
                glossary.ApplyPostTranslationConsistency(src, tr, GameFamily.Skyrim));
        }

        [Theory]
        [InlineData("Ulfric Stormcloak")]
        [InlineData("Jarl Balgruuf the Greater")]
        [InlineData("Kodlak Whitemane")]
        [InlineData("Aela the Huntress")]
        [InlineData("Farengar Secret-Fire")]
        public void EmbeddedSkyrimGlossaryKeepsCharacterNamesOriginal(string name)
        {
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
            Assert.True(glossary.TryExactMatch(name, out string tr));
            Assert.Equal(name, tr);
        }

        [Fact]
        public async Task Pipeline_KeepsProtectedNamesInsideDialogue_AndRejectsTranslationsThatLoseThem()
        {
            string root = Path.Combine(Path.GetTempPath(), $"NameText_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOut = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            Directory.CreateDirectory(dataDir);
            try
            {
                var utf8 = new UTF8Encoding(false);
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildLocalizedPluginWithUniqueNpc(stringId: 1));
                byte[] strings = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Ulfric Stormcloak" },
                    new StringsEntry { Id = 2, Text = "Ulfric Stormcloak wants war." },
                    new StringsEntry { Id = 3, Text = "Find Ulfric Stormcloak now." }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    EngineTests.BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", strings));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();
                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                var pipeline = new TranslationPipeline(glossary, cache, new NameManglingTranslator());

                var res = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                {
                    InstallMode = InstallMode.ModManager,
                    OutputDirectory = modOut,
                    ModName = "NameTextMod",
                    CreateZipArchive = false,
                    PatchTurkishFontGlyphs = false
                });

                var output = StringsFileCodec.Read(
                    File.ReadAllBytes(Path.Combine(modOut, "Strings", "Skyrim_English.STRINGS")),
                    StringsFileKind.Strings, utf8).ToDictionary(e => e.Id, e => e.Text);

                Assert.Equal("Ulfric Stormcloak", output[1]);
                Assert.Equal("Ulfric Stormcloak savaş istiyor.", output[2]);
                // The engine drops the name placeholder for line 3: it must never ship without the name.
                Assert.Contains("Ulfric Stormcloak", output[3]);
                Assert.NotEqual(TranslationEntryStatus.Verified, res.Workspace.Entries.Single(e => e.StringId == 3).Status);
            }
            finally
            {
                if (Directory.Exists(modOut)) Directory.Delete(modOut, recursive: true);
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        /// <summary>Translates the raw English name if it ever sees it, and drops placeholders for the "Find" line.</summary>
        private sealed class NameManglingTranslator : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);

            public Task<string> TranslateAsync(string text, CancellationToken ct = default)
            {
                string t = text.Replace("Ulfric Stormcloak", "Ulfric Fırtınapelerin");
                if (t.StartsWith("Find", StringComparison.Ordinal))
                    return Task.FromResult(Regex.Replace(t, @"ZXT\d+ZX", "o adamı").Replace("Find", "Bul").Replace("now.", "hemen."));
                return Task.FromResult(t.Replace("wants war.", "savaş istiyor."));
            }

            public async Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
            {
                var list = new List<string>(texts.Count);
                foreach (var t in texts) list.Add(await TranslateAsync(t, ct));
                return list;
            }
        }

        private static byte[] BuildLocalizedPluginWithUniqueNpc(uint stringId)
        {
            static void Sub(Stream s, string type, byte[] data)
            {
                s.Write(Encoding.ASCII.GetBytes(type));
                s.Write(BitConverter.GetBytes((ushort)data.Length));
                s.Write(data);
            }
            var acbs = new byte[24];
            BitConverter.GetBytes(CharacterNameRules.AcbsUniqueFlag).CopyTo(acbs, 0);
            using var subs = new MemoryStream();
            Sub(subs, "EDID", Encoding.UTF8.GetBytes("UlfricRef\0"));
            Sub(subs, "ACBS", acbs);
            Sub(subs, "FULL", BitConverter.GetBytes(stringId));
            byte[] payload = subs.ToArray();

            using var ms = new MemoryStream();
            ms.Write(Encoding.ASCII.GetBytes("TES4"));
            ms.Write(BitConverter.GetBytes(0u));
            ms.Write(BitConverter.GetBytes(0x81u));
            ms.Write(new byte[12]);
            ms.Write(Encoding.ASCII.GetBytes("GRUP"));
            ms.Write(BitConverter.GetBytes((uint)(24 + 24 + payload.Length)));
            ms.Write(Encoding.ASCII.GetBytes("NPC_"));
            ms.Write(new byte[12]);
            ms.Write(Encoding.ASCII.GetBytes("NPC_"));
            ms.Write(BitConverter.GetBytes((uint)payload.Length));
            ms.Write(BitConverter.GetBytes(0u));
            ms.Write(BitConverter.GetBytes(0x100u));
            ms.Write(new byte[8]);
            ms.Write(payload);
            return ms.ToArray();
        }
    }
}
