using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using BethesdaTrTranslator.Core.Deployment.Health;
using System.Net;
using System.Net.Http;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public sealed class OblivionProfileTests
{
    [Fact]
    public async Task BatchFailureRecoveryRetriesLinesIndividuallyAndKeepsUnresolvedLineIsolated()
    {
        var translator = new OneLineFailsTranslator();
        var pipeline = new TranslationPipeline(new TurkishGlossary(), new TranslationCacheDb(":memory:"), translator);
        var (results, valid) = await pipeline.RetryBatchAsSinglesAsync(
            new[] { "recoverable", "unavailable" }, TranslationEngineMode.AutoMultiEngine, string.Empty, false, CancellationToken.None);

        Assert.Equal("çevrildi: recoverable", results[0]);
        Assert.True(valid[0]);
        Assert.Null(results[1]);
        Assert.False(valid[1]);
        Assert.Equal(2, translator.SingleLineCalls);
    }

    private sealed class OneLineFailsTranslator : IOnlineTranslator
    {
        public TranslationEngineMode EngineMode { get; set; }
        public int SingleLineCalls { get; private set; }
        public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<string> TranslateAsync(string text, CancellationToken ct = default) => Task.FromResult("çevrildi: " + text);
        public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
        {
            SingleLineCalls++;
            if (texts[0] == "unavailable") throw new HttpRequestException("simulated timeout");
            return Task.FromResult(new List<string> { "çevrildi: " + texts[0] });
        }
    }

    [Fact]
    public void ClassicAndRemasteredProfilesAreIndependentAndFailClosed()
    {
        Assert.NotSame(GameCatalog.OblivionClassic, GameCatalog.OblivionRemastered);
        Assert.NotEqual(GameCatalog.GetFamily(GameType.OblivionClassic), GameCatalog.GetFamily(GameType.OblivionRemastered));
        Assert.Equal("22330", GameCatalog.OblivionClassic.SteamAppId);
        Assert.Equal("2623190", GameCatalog.OblivionRemastered.SteamAppId);
        Assert.True(GameCatalog.OblivionClassic.IsFullTranslationSupported);
        Assert.False(GameCatalog.OblivionRemastered.IsFullTranslationSupported);
        Assert.Contains(GameCatalog.OblivionClassic, GameCatalog.AllProfiles);
        Assert.Contains(GameCatalog.OblivionRemastered, GameCatalog.AllProfiles);
    }

    [Fact]
    public void HealthCapabilitiesDoNotClaimRemasteredPluginOrSaveSupport()
    {
        var classic = GameHealthService.GetCapabilities(GameType.OblivionClassic);
        var remastered = GameHealthService.GetCapabilities(GameType.OblivionRemastered);
        Assert.True(classic.PluginDependencyScanSupported);
        Assert.Equal(".ess", classic.SaveExtension);
        Assert.False(remastered.PluginDependencyScanSupported);
        Assert.Empty(remastered.SaveExtension);
        Assert.Contains("resmî olarak desteklemiyor", remastered.RepairMethod, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ClassicHeaderAndMastersUseOblivionTwentyByteRecordHeader()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherTes4Header_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "Fixture.esp");
        try
        {
            File.WriteAllBytes(path, CreateOblivionHeaderFixture());

            var header = PluginRecordCodec.ReadHeader(path, GameType.OblivionClassic);
            Assert.True(header.IsMaster);
            Assert.Equal(new[] { "Oblivion.esm" }, PluginRecordCodec.ReadMasterNames(path, GameType.OblivionClassic));

            byte[] original = File.ReadAllBytes(path);
            byte[] roundTrip = PluginRecordCodec.ApplyEmbeddedTranslations(
                path,
                new Dictionary<string, string>(),
                GameCatalog.OblivionClassic.GetStringsEncoding(forceUtf8: false),
                GameType.OblivionClassic);
            Assert.Equal(original, roundTrip);
            PluginRecordCodec.VerifyPluginBinaryIntegrity(roundTrip, GameType.OblivionClassic);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ClassicRealisticBsaLayoutReadsCompressedCp1254StringsPayload()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherOblivionBsa_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "Oblivion - Misc.bsa");
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var cp1254 = Encoding.GetEncoding(1254);
            byte[] payload = StringsFileCodec.Write(new[] { new StringsEntry { Id = 0x1234, Text = "Şövalye: İğde" } },
                StringsFileKind.Strings, cp1254);
            File.WriteAllBytes(path, BuildBsa104("Strings", "Oblivion_English.STRINGS", payload));

            using var archive = BsaArchiveReader.Open(path);
            Assert.True(archive.Contains(@"strings\oblivion_english.strings"));
            var entries = StringsFileCodec.Read(archive.ReadFile(@"Strings\Oblivion_English.STRINGS"), StringsFileKind.Strings, cp1254);
            Assert.Equal("Şövalye: İğde", Assert.Single(entries).Text);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void ClassicRecordFixtureExtractsOnlyKnownTextAndPreservesBinaryFields()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherOblivionRecords_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "Fixture.esp");
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var cp1254 = Encoding.GetEncoding(1254);
            File.WriteAllBytes(path, BuildOblivionRecordFixture(cp1254));
            var extracted = PluginRecordCodec.Extract(path, cp1254, GameType.OblivionClassic);
            Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "DIAL" && e.OriginalText == "Görev adı");
            Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "INFO" && e.SubrecordType == "NAM1" && e.OriginalText == "Merhaba, gezgin.");
            Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "BOOK" && e.OriginalText == "Eski kitap");
            Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "WEAP" && e.OriginalText == "Demir kılıç");
            Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "ARMO" && e.OriginalText == "Deri zırh");
            Assert.DoesNotContain(extracted.EmbeddedEntries, e => e.OriginalText.Contains("12345678", StringComparison.Ordinal));

            byte[] original = File.ReadAllBytes(path);
            byte[] roundTrip = PluginRecordCodec.ApplyEmbeddedTranslations(path, new Dictionary<string, string>(), cp1254, GameType.OblivionClassic);
            Assert.Equal(original, roundTrip);
            PluginRecordCodec.VerifyPluginBinaryIntegrity(roundTrip, GameType.OblivionClassic);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static byte[] BuildBsa104(string folder, string fileName, byte[] contents)
    {
        byte[] folderBytes = Encoding.Latin1.GetBytes(folder + "\0");
        byte[] fileNameBytes = Encoding.Latin1.GetBytes(fileName + "\0");
        byte[] compressed;
        using (var compressedStream = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressedStream, CompressionLevel.Optimal, leaveOpen: true))
                zlib.Write(contents);
            compressed = compressedStream.ToArray();
        }
        byte[] stored = BitConverter.GetBytes((uint)contents.Length).Concat(compressed).ToArray();
        const uint headerSize = 36;
        const uint folderRecordSize = 16;
        uint folderBlockStart = headerSize + folderRecordSize;
        uint folderBlockLength = (uint)(1 + folderBytes.Length + 16);
        uint fileNameBlockStart = folderBlockStart + folderBlockLength;
        uint dataStart = fileNameBlockStart + (uint)fileNameBytes.Length;
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("BSA\0")); writer.Write(104u); writer.Write(headerSize);
        writer.Write(7u); // directory names, file names, default compression
        writer.Write(1u); writer.Write(1u); writer.Write((uint)folderBytes.Length); writer.Write((uint)fileNameBytes.Length); writer.Write(0u);
        writer.Write(0ul); writer.Write(1u); writer.Write(folderBlockStart);
        writer.Write((byte)folderBytes.Length); writer.Write(folderBytes);
        writer.Write(0ul); writer.Write((uint)stored.Length); writer.Write(dataStart);
        writer.Write(fileNameBytes); writer.Write(stored);
        return output.ToArray();
    }

    private static byte[] BuildOblivionRecordFixture(Encoding encoding)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        WriteRecord("TES4", 0, Array.Empty<byte>());
        WriteRecord("DIAL", 0x00000010, Subrecord("FULL", Text("Görev adı")));
        WriteRecord("INFO", 0x00000011, Subrecord("NAM1", Text("Merhaba, gezgin.")));
        WriteRecord("BOOK", 0x00000012, Subrecord("FULL", Text("Eski kitap")));
        WriteRecord("WEAP", 0x00000013, Subrecord("FULL", Text("Demir kılıç")).Concat(Subrecord("DATA", new byte[] { 0x78, 0x56, 0x34, 0x12 })).ToArray());
        WriteRecord("ARMO", 0x00000014, Subrecord("FULL", Text("Deri zırh")));
        return stream.ToArray();

        byte[] Text(string value) => encoding.GetBytes(value + "\0");
        static byte[] Subrecord(string type, byte[] data)
        {
            using var sub = new MemoryStream(); using var w = new BinaryWriter(sub, Encoding.ASCII, leaveOpen: true);
            w.Write(Encoding.ASCII.GetBytes(type)); w.Write(checked((ushort)data.Length)); w.Write(data); return sub.ToArray();
        }
        void WriteRecord(string type, uint formId, byte[] data)
        {
            writer.Write(Encoding.ASCII.GetBytes(type)); writer.Write((uint)data.Length); writer.Write(0u); writer.Write(formId); writer.Write(0u); writer.Write(data);
        }
    }

    private static byte[] CreateOblivionHeaderFixture()
    {
        using var payload = new MemoryStream();
        using (var p = new BinaryWriter(payload, Encoding.ASCII, leaveOpen: true))
        {
            p.Write(Encoding.ASCII.GetBytes("HEDR")); p.Write((ushort)12); p.Write(new byte[12]);
            byte[] master = Encoding.ASCII.GetBytes("Oblivion.esm\0");
            p.Write(Encoding.ASCII.GetBytes("MAST")); p.Write((ushort)master.Length); p.Write(master);
            p.Write(Encoding.ASCII.GetBytes("DATA")); p.Write((ushort)8); p.Write(new byte[8]);
        }

        using var result = new MemoryStream();
        using (var w = new BinaryWriter(result, Encoding.ASCII, leaveOpen: true))
        {
            w.Write(Encoding.ASCII.GetBytes("TES4")); w.Write((uint)payload.Length);
            w.Write(1u); // ESM/master flag
            w.Write(0u); // FormID
            w.Write(0u); // Oblivion VCS1
            w.Write(payload.ToArray());
        }
        return result.ToArray();
    }

    [Fact]
    public void RemasteredHealthOnlyInventoriesPakNamesAndLengths()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherPakInventory_" + Guid.NewGuid().ToString("N"));
        string paks = Path.Combine(root, "OblivionRemastered", "Content", "Paks");
        Directory.CreateDirectory(paks);
        try
        {
            string fixture = Path.Combine(paks, "fixture.pak");
            File.WriteAllBytes(fixture, new byte[] { 1, 2, 3, 4 });

            var report = GameHealthService.Analyze(GameCatalog.OblivionRemastered, root, deep: true);

            var inventory = Assert.Single(report.Findings.Where(f => f.Area == "Unreal packages"));
            Assert.Contains("1 .pak dosyası bulundu, toplam 4 bayt", inventory.Message);
            Assert.Contains("içerik incelenmedi", inventory.Recommendation);
            Assert.Equal(4, new FileInfo(fixture).Length);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LiteraryContextCarriesBookAndCharacterGuidance()
    {
        string context = TranslationContextProfile.Build("Formal", literaryBook: true, GameFamily.OblivionClassic);
        Assert.Contains("in-game book", context);
        Assert.Contains("paragraph and line structure", context);
        Assert.Contains("historically appropriate Turkish", context);
        Assert.Contains("Elder Scrolls", context);
    }

    [Fact]
    public void LiteraryParagraphGateRejectsFlattenedBooks()
    {
        Assert.True(TranslationContextProfile.PreservesBookParagraphs("one\n\ntwo", "bir\n\niki"));
        Assert.False(TranslationContextProfile.PreservesBookParagraphs("one\n\ntwo", "bir iki"));
    }

    [Theory]
    [InlineData("A chronicle of the emperor's reign", TranslationContextProfile.LiteraryBookGenre.HistoryOrChronicle)]
    [InlineData("A prayer to the temple's divine saint", TranslationContextProfile.LiteraryBookGenre.ReligionOrMyth)]
    [InlineData("A poem in verse and stanza", TranslationContextProfile.LiteraryBookGenre.Poetry)]
    [InlineData("Dear friend, today I write in my journal", TranslationContextProfile.LiteraryBookGenre.DiaryOrLetter)]
    [InlineData("Arcane spell research and experiment", TranslationContextProfile.LiteraryBookGenre.MagicResearch)]
    public void LiteraryBooksAreClassifiedAndReceiveGenreSpecificContext(
        string source, TranslationContextProfile.LiteraryBookGenre expected)
    {
        Assert.Equal(expected, TranslationContextProfile.ClassifyLiteraryBook(source));
        string context = TranslationContextProfile.Build(
            "Neutral", literaryBook: true, GameFamily.OblivionClassic, expected);
        Assert.Contains(expected switch
        {
            TranslationContextProfile.LiteraryBookGenre.HistoryOrChronicle => "historical chronicle",
            TranslationContextProfile.LiteraryBookGenre.ReligionOrMyth => "solemn mythic",
            TranslationContextProfile.LiteraryBookGenre.Poetry => "poetic imagery",
            TranslationContextProfile.LiteraryBookGenre.DiaryOrLetter => "personal first-person",
            _ => "scholarly language"
        }, context);
    }

    [Fact]
    public void NarrationProfileSharesTheCacheButGamesDoNot()
    {
        string skyrim = TranslationContextProfile.CacheScope(new TranslationOptions());
        Assert.Contains("game=Skyrim", skyrim);
        // Üslup çeviriden sonra uygulanır; profil değişince her şey baştan çevrilmez.
        Assert.Equal(skyrim, TranslationContextProfile.CacheScope(new TranslationOptions { CharacterProfile = "Heroic" }));
        Assert.Equal(skyrim, TranslationContextProfile.CacheScope(new TranslationOptions { LiteraryBookTranslation = true }));
        Assert.NotEqual(skyrim, TranslationContextProfile.CacheScope(new TranslationOptions { TargetGameFamily = GameFamily.Fallout4 }));
        Assert.NotEqual(
            TranslationContextProfile.CacheScope(new TranslationOptions { TargetGameFamily = GameFamily.OblivionClassic }),
            TranslationContextProfile.CacheScope(new TranslationOptions { TargetGameFamily = GameFamily.OblivionRemastered }));
    }

    [Fact]
    public async Task DeepLContextIsSentOnlyThroughItsSupportedContextField()
    {
        var handler = new CapturingHandler();
        using var client = new HttpClient(handler);
        using var translator = new KeylessOnlineTranslator(client);
        translator.Configure("fake-test-key:fx");

        var translated = await translator.TranslateBatchWithContextAsync(
            new[] { "A chronicle of the old empire." }, TranslationEngineMode.DeepLOnly,
            "Elder Scrolls literary book; preserve historical voice.");

        Assert.Equal("Türkçe", translated.Single());
        using var request = JsonDocument.Parse(handler.Body!);
        Assert.Equal("Elder Scrolls literary book; preserve historical voice.", request.RootElement.GetProperty("context").GetString());
        Assert.Equal("TR", request.RootElement.GetProperty("target_lang").GetString());
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"translations\":[{\"text\":\"Türkçe\"}]}", Encoding.UTF8, "application/json")
            };
        }
    }
}
