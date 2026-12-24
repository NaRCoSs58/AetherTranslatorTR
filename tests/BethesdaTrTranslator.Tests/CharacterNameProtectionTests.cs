using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class CharacterNameProtectionTests
    {
        private const uint UniqueFlag = 0x20;

        [Theory]
        [InlineData("Hadvar", true)]
        [InlineData("Jarl Balgruuf the Greater", true)]
        [InlineData("J'zargo", true)]
        [InlineData("Three Dog", true)]
        [InlineData("Imperial Captain", false)]
        [InlineData("Bandit Chief", false)]
        [InlineData("Stormcloak Soldier", false)]
        [InlineData("Old Woman", false)]
        [InlineData("Brotherhood Paladin", false)]
        [InlineData("", false)]
        public void ProperNameTokenDistinguishesNamesFromGenericTitles(string text, bool expected)
        {
            Assert.Equal(expected, CharacterNameGuard.ContainsProperNameToken(text));
        }

        [Fact]
        public void SkyrimEmbeddedPlugin_UniqueFlagMarksOnlyUniqueNpcNames()
        {
            string path = WriteTemp(BuildPlugin(localized: false,
                Npc(0x100, "HadvarRef", acbsFlags: UniqueFlag, full: Utf8Z("Hadvar"), shrt: Utf8Z("Hadvar")),
                Npc(0x101, "BanditRef", acbsFlags: 0, full: Utf8Z("Bandit"))));
            try
            {
                var result = PluginRecordCodec.Extract(path, new UTF8Encoding(false), GameType.SkyrimSE);

                var hadvar = result.EmbeddedEntries.Where(e => e.FormId == 0x100).ToList();
                Assert.Equal(2, hadvar.Count); // FULL + SHRT
                Assert.All(hadvar, e => Assert.True(e.IsCharacterNameCandidate));
                Assert.False(result.EmbeddedEntries.Single(e => e.FormId == 0x101).IsCharacterNameCandidate);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void SkyrimLocalizedPlugin_UniqueNpcStringIdsAreRecorded()
        {
            string path = WriteTemp(BuildPlugin(localized: true,
                Npc(0x100, "HadvarRef", acbsFlags: UniqueFlag, full: BitConverter.GetBytes(1u)),
                Npc(0x101, "BanditRef", acbsFlags: 0, full: BitConverter.GetBytes(2u))));
            try
            {
                var result = PluginRecordCodec.Extract(path, new UTF8Encoding(false), GameType.SkyrimSE);

                Assert.Contains((TextSourceKind.StringsFile, 1u), result.ProtectedNameStringIds);
                Assert.DoesNotContain((TextSourceKind.StringsFile, 2u), result.ProtectedNameStringIds);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Fallout3HasNoUniqueFlag_NameUsedByASingleNpcIsCandidate_RepeatedNameIsNot()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var cp1254 = Encoding.GetEncoding(1254);
            string path = WriteTemp(BuildPlugin(localized: false,
                Npc(0x200, "ThreeDog", acbsFlags: 0, full: cp1254.GetBytes("Three Dog\0")),
                Npc(0x201, "Raider1", acbsFlags: 0, full: cp1254.GetBytes("Raider\0")),
                Npc(0x202, "Raider2", acbsFlags: 0, full: cp1254.GetBytes("Raider\0"))));
            try
            {
                var result = PluginRecordCodec.Extract(path, cp1254, GameType.Fallout3);

                Assert.True(result.EmbeddedEntries.Single(e => e.FormId == 0x200).IsCharacterNameCandidate);
                Assert.All(result.EmbeddedEntries.Where(e => e.FormId != 0x200), e => Assert.False(e.IsCharacterNameCandidate));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void GuardKeepsOnlyCandidatesThatContainAProperName_AndHonoursTheOption()
        {
            var name = new TranslatableEntry { RecordType = "NPC_", SubrecordType = "FULL", OriginalText = "Hadvar", IsCharacterNameCandidate = true };
            var title = new TranslatableEntry { RecordType = "NPC_", SubrecordType = "FULL", OriginalText = "Imperial Captain", IsCharacterNameCandidate = true };
            var item = new TranslatableEntry { RecordType = "WEAP", SubrecordType = "FULL", OriginalText = "Hadvar", IsCharacterNameCandidate = false };

            Assert.True(CharacterNameGuard.ShouldKeepOriginal(name, new TranslationOptions()));
            Assert.False(CharacterNameGuard.ShouldKeepOriginal(title, new TranslationOptions()));
            Assert.False(CharacterNameGuard.ShouldKeepOriginal(item, new TranslationOptions()));
            Assert.False(CharacterNameGuard.ShouldKeepOriginal(name, new TranslationOptions { ProtectCharacterNames = false }));
        }

        [Fact]
        public async Task Pipeline_KeepsUniqueNpcNamesOriginal_TranslatesTheRest_AndReportsCoverage()
        {
            string root = Path.Combine(Path.GetTempPath(), $"NameGuard_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOut = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            Directory.CreateDirectory(dataDir);
            try
            {
                var utf8 = new UTF8Encoding(false);
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildPlugin(localized: true,
                    Npc(0x100, "HadvarRef", acbsFlags: UniqueFlag, full: BitConverter.GetBytes(1u)),
                    Npc(0x101, "CaptainRef", acbsFlags: UniqueFlag, full: BitConverter.GetBytes(2u)),
                    Npc(0x102, "BanditRef", acbsFlags: 0, full: BitConverter.GetBytes(3u))));
                byte[] strings = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Hadvar" },
                    new StringsEntry { Id = 2, Text = "Imperial Captain" },
                    new StringsEntry { Id = 3, Text = "Enter the house" },
                    new StringsEntry { Id = 4, Text = "Start New Adventure" }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    EngineTests.BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", strings));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();
                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                var pipeline = new TranslationPipeline(glossary, cache, new PrefixTranslator());

                var res = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                {
                    InstallMode = InstallMode.ModManager,
                    OutputDirectory = modOut,
                    ModName = "NameGuardMod",
                    CreateZipArchive = false,
                    PatchTurkishFontGlyphs = false
                });

                var output = StringsFileCodec.Read(
                    File.ReadAllBytes(Path.Combine(modOut, "Strings", "Skyrim_English.STRINGS")),
                    StringsFileKind.Strings, utf8).ToDictionary(e => e.Id, e => e.Text);
                Assert.Equal("Hadvar", output[1]);
                Assert.NotEqual("Imperial Captain", output[2]);
                Assert.NotEqual("Enter the house", output[3]);

                var hadvarEntry = res.Workspace.Entries.Single(e => e.StringId == 1);
                Assert.Equal(TranslationSkipReason.ProtectedCharacterName, hadvarEntry.SkipReason);

                var cov = res.Coverage;
                Assert.Equal(4, cov.Total.Total);
                Assert.Equal(1, cov.Total.ProtectedCharacterNames);
                Assert.Equal(0, cov.Total.Failed);
                Assert.Equal(4, cov.BySource["STRINGS"].Total);
                Assert.Equal(3, cov.ByRecordType["NPC_"].Total);
                Assert.Equal(1, cov.ByRecordType[TranslationCoverageReport.UnmappedRecordLabel].Total);
                Assert.Contains(cov.Samples[nameof(TranslationSkipReason.ProtectedCharacterName)], s => s.Original == "Hadvar");
            }
            finally
            {
                if (Directory.Exists(modOut)) Directory.Delete(modOut, recursive: true);
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public async Task Pipeline_DoesNotAskSettledLinesAgain()
        {
            string root = Path.Combine(Path.GetTempPath(), $"Settled_{Guid.NewGuid():N}"), dataDir = Path.Combine(root, "Data");
            Directory.CreateDirectory(dataDir);
            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildPlugin(localized: true, Npc(0x102, "BanditRef", acbsFlags: 0, full: BitConverter.GetBytes(3u))));
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"), EngineTests.BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS",
                    StringsFileCodec.Write(new[]
                    {
                        new StringsEntry { Id = 3, Text = "Enter the house" }, new StringsEntry { Id = 4, Text = "Start New Adventure" },
                        new StringsEntry { Id = 5, Text = "The lantern keeper walked slowly beyond the old bridge." }
                    }, StringsFileKind.Strings, new UTF8Encoding(false))));
                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();
                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                var asked = new int[2];
                for (int i = 0; i < 2; i++)
                {
                    var res = await new TranslationPipeline(glossary, cache, new PrefixTranslator()).RunAsync(detected.Profile!, detected.InstallPath,
                        PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath), new TranslationOptions
                        { InstallMode = InstallMode.ModManager, OutputDirectory = root + "_out" + i, ModName = "Settled", CreateZipArchive = false, PatchTurkishFontGlyphs = false });
                    asked[i] = res.Metrics.UniqueTextsSentToTranslation;
                }
                Assert.True(asked[0] > 0);
                Assert.Equal(0, asked[1]);
            }
            finally
            {
                foreach (string dir in new[] { root, root + "_out0", root + "_out1" })
                    if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }

        private sealed class PrefixTranslator : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(System.Threading.CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string englishText, System.Threading.CancellationToken ct = default) =>
                Task.FromResult(englishText switch
                {
                    "Imperial Captain" => "İmparatorluk Yüzbaşısı",
                    "Enter the house" => "Eve gir",
                    "Start New Adventure" => "Yeni Maceraya Başla",
                    _ => "Türkçe " + englishText
                });
            public async Task<System.Collections.Generic.List<string>> TranslateBatchAsync(
                System.Collections.Generic.IReadOnlyList<string> englishTexts, System.Threading.CancellationToken ct = default)
            {
                var list = new System.Collections.Generic.List<string>(englishTexts.Count);
                foreach (var t in englishTexts) list.Add(await TranslateAsync(t, ct));
                return list;
            }
        }

        // ---- synthetic plugin helpers (24-byte record headers, Skyrim/Fallout layout) ----

        private static byte[] Utf8Z(string s) => Encoding.UTF8.GetBytes(s + "\0");

        private static byte[] Npc(uint formId, string editorId, uint acbsFlags, byte[] full, byte[]? shrt = null)
        {
            var acbs = new byte[24];
            BitConverter.GetBytes(acbsFlags).CopyTo(acbs, 0);
            using var subs = new MemoryStream();
            WriteSub(subs, "EDID", Utf8Z(editorId));
            WriteSub(subs, "ACBS", acbs);
            WriteSub(subs, "FULL", full);
            if (shrt != null) WriteSub(subs, "SHRT", shrt);
            byte[] payload = subs.ToArray();

            using var rec = new MemoryStream();
            rec.Write(Encoding.ASCII.GetBytes("NPC_"));
            rec.Write(BitConverter.GetBytes((uint)payload.Length));
            rec.Write(BitConverter.GetBytes(0u));
            rec.Write(BitConverter.GetBytes(formId));
            rec.Write(new byte[8]);
            rec.Write(payload);
            return rec.ToArray();
        }

        private static byte[] BuildPlugin(bool localized, params byte[][] npcRecords)
        {
            using var ms = new MemoryStream();
            ms.Write(Encoding.ASCII.GetBytes("TES4"));
            ms.Write(BitConverter.GetBytes(0u));
            ms.Write(BitConverter.GetBytes(localized ? 0x81u : 0x01u));
            ms.Write(new byte[12]);

            byte[] body = npcRecords.SelectMany(r => r).ToArray();
            ms.Write(Encoding.ASCII.GetBytes("GRUP"));
            ms.Write(BitConverter.GetBytes((uint)(24 + body.Length)));
            ms.Write(Encoding.ASCII.GetBytes("NPC_"));
            ms.Write(new byte[12]);
            ms.Write(body);
            return ms.ToArray();
        }

        private static void WriteSub(Stream s, string type, byte[] data)
        {
            s.Write(Encoding.ASCII.GetBytes(type));
            s.Write(BitConverter.GetBytes((ushort)data.Length));
            s.Write(data);
        }

        private static string WriteTemp(byte[] bytes)
        {
            string path = Path.Combine(Path.GetTempPath(), $"npc_{Guid.NewGuid():N}.esp");
            File.WriteAllBytes(path, bytes);
            return path;
        }
    }
}
