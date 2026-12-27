using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Deployment.Health;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using K4os.Compression.LZ4.Streams;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    public sealed class EngineTests
    {
        private readonly ITestOutputHelper _output;
        public EngineTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public async Task BoundedBatchRunner_RespectsWorkerLimitAndCancellation()
        {
            int active = 0;
            int peak = 0;
            int completed = 0;
            object sync = new();

            await TranslationPipeline.RunBoundedBatchesAsync(
                Enumerable.Range(0, 2000), 4, async (_, ct) =>
                {
                    int current = Interlocked.Increment(ref active);
                    lock (sync) peak = Math.Max(peak, current);
                    try
                    {
                        await Task.Delay(1, ct);
                        Interlocked.Increment(ref completed);
                    }
                    finally
                    {
                        Interlocked.Decrement(ref active);
                    }
                }, CancellationToken.None);

            Assert.Equal(2000, completed);
            Assert.InRange(peak, 2, 4);
            Assert.Equal(0, active);

            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                TranslationPipeline.RunBoundedBatchesAsync(
                    Enumerable.Range(0, 100), 4,
                    (_, ct) => new ValueTask(Task.Delay(1, ct)), cancelled.Token));
        }

        [Fact]
        public void RetryBackoff_DoublesAndCapsWithoutOverflow()
        {
            Assert.Equal(0, KeylessOnlineTranslator.CalculateExponentialBackoffSeconds(0));
            Assert.Equal(new[] { 2, 4, 8, 16, 32, 60, 60 }, Enumerable.Range(1, 7)
                .Select(attempt => KeylessOnlineTranslator.CalculateExponentialBackoffSeconds(attempt)));
        }

        [Fact]
        public async Task SimulatedBingChunkLoad_StaysWithinEngineConcurrencyLimit()
        {
            const int simulatedChunkCount = 500;
            int active = 0;
            int peak = 0;
            int completed = 0;
            var chunks = Enumerable.Range(0, simulatedChunkCount).ToArray();

            await TranslationPipeline.RunBoundedBatchesAsync(chunks,
                KeylessOnlineTranslator.BingChunkConcurrencyLimit,
                async (_, ct) =>
                {
                    int current = Interlocked.Increment(ref active);
                    int observed;
                    do
                    {
                        observed = peak;
                        if (current <= observed) break;
                    } while (Interlocked.CompareExchange(ref peak, current, observed) != observed);
                    try
                    {
                        await Task.Delay(2, ct); // Simulates network latency; no external API call.
                        Interlocked.Increment(ref completed);
                    }
                    finally { Interlocked.Decrement(ref active); }
                }, CancellationToken.None);

            Assert.Equal(simulatedChunkCount, completed);
            Assert.InRange(peak, 2, KeylessOnlineTranslator.BingChunkConcurrencyLimit);
            Assert.Equal(0, active);
        }

        [Fact]
        public async Task FailedBatchSplitting_DoesNotFanOutEndpointRequests()
        {
            var handler = new TrackingUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);

            await Assert.ThrowsAsync<InvalidOperationException>(() => translator.TranslateBatchWithModeAsync(
                Enumerable.Range(0, 8).Select(i => $"A test phrase number {i}").ToList(),
                TranslationEngineMode.GoogleOnly));

            Assert.Equal(1, handler.PeakConcurrentRequests);
        }

        [Fact]
        [Trait("Category", "Live")]
        public async Task PublicFreeEngine_LiveEnglishToTurkishSmokeTest()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_TESTS"), "1", StringComparison.Ordinal))
                return;
            using var translator = new KeylessOnlineTranslator();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            string result = await translator.TranslateWithModeAsync("The gate is open.", TranslationEngineMode.AutoMultiEngine, timeout.Token);
            Assert.True(TranslationQualityGuard.IsCleanApiPayload(result), $"Live translation payload was invalid: {result}");
            Assert.False(string.Equals("The gate is open.", result, StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task GoogleOnlyFailure_DoesNotUseUnselectedFallbackProviders()
        {
            var handler = new RecordingUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);

            await Assert.ThrowsAsync<InvalidOperationException>(() => translator.TranslateBatchWithModeAsync(
                new[] { "A test phrase" }, TranslationEngineMode.GoogleOnly));

            Assert.NotEmpty(handler.RequestHosts);
            Assert.All(handler.RequestHosts, host => Assert.Contains("google", host, StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task BingOnlyFailure_DoesNotUseUnselectedFallbackProviders()
        {
            var handler = new RecordingUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);

            await Assert.ThrowsAsync<InvalidOperationException>(() => translator.TranslateBatchWithModeAsync(
                new[] { "A test phrase" }, TranslationEngineMode.BingOnly));

            Assert.NotEmpty(handler.RequestHosts);
            Assert.All(handler.RequestHosts, host => Assert.Contains("bing", host, StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task DeepLOnlyFailure_DoesNotUseUnselectedFallbackProviders()
        {
            var handler = new RecordingUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            translator.Configure("simulated-deepl-key");

            await Assert.ThrowsAsync<InvalidOperationException>(() => translator.TranslateBatchWithModeAsync(
                new[] { "A test phrase" }, TranslationEngineMode.DeepLOnly));

            Assert.Equal(new[] { "api.deepl.com" }, handler.RequestHosts);
        }

        [Fact]
        public async Task GoogleCloudOnlyFailure_DoesNotFallbackToOtherProviders()
        {
            var handler = new RecordingUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            translator.Configure(null, "fake-cloud-key", null, null);

            await Assert.ThrowsAsync<InvalidOperationException>(() => translator.TranslateBatchWithModeAsync(
                new[] { "A test phrase" }, TranslationEngineMode.GoogleCloudOnly));

            Assert.Equal(new[] { "translation.googleapis.com" }, handler.RequestHosts);
        }

        [Fact]
        public async Task GoogleProviderLoad_IsBoundedAcrossConcurrentJobs()
        {
            var handler = new DelayedUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            var jobs = Enumerable.Range(0, 24).Select(async i =>
            {
                try
                {
                    await translator.TranslateBatchWithModeAsync(new[] { $"Simulated phrase {i}" }, TranslationEngineMode.GoogleOnly);
                }
                catch (InvalidOperationException) { }
            });

            await Task.WhenAll(jobs);

            Assert.InRange(handler.PeakConcurrentRequests, 1, KeylessOnlineTranslator.GoogleRequestConcurrencyLimit);
        }

        [Fact]
        public async Task MixedProviderLoad_RespectsCentralRequestLimit()
        {
            var handler = new DelayedUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            translator.Configure("fake-deepl-key", "fake-google-cloud-key", "fake-azure-key", "westeurope");
            var modes = new[]
            {
                TranslationEngineMode.GoogleOnly, TranslationEngineMode.BingOnly,
                TranslationEngineMode.LingvaAndMyMemory, TranslationEngineMode.DeepLOnly,
                TranslationEngineMode.GoogleCloudOnly, TranslationEngineMode.AzureTranslatorOnly
            };
            var jobs = Enumerable.Range(0, 60).Select(async i =>
            {
                try
                {
                    await translator.TranslateBatchWithModeAsync(new[] { $"Load sample {i}" }, modes[i % modes.Length]);
                }
                catch (InvalidOperationException) { }
            });

            await Task.WhenAll(jobs);

            Assert.InRange(handler.PeakConcurrentRequests, 1, KeylessOnlineTranslator.GlobalRequestConcurrencyLimit);
        }

        [Fact]
        public async Task AutomaticMode_UsesUserConfiguredDeepLKey()
        {
            var handler = new RecordingUnavailableHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            translator.Configure("fake-test-key-not-for-network");

            try
            {
                await translator.TranslateBatchWithModeAsync(new[] { "A test phrase" }, TranslationEngineMode.AutoMultiEngine);
            }
            catch (InvalidOperationException) { }

            Assert.Contains(handler.RequestHosts, host => host.Equals("api.deepl.com", StringComparison.OrdinalIgnoreCase) ||
                                                                 host.Equals("api-free.deepl.com", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task DeepLHybrid_UsesHealthySelectedEngineOnceWithoutProviderFanout()
        {
            var handler = new DeepLSuccessHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            translator.Configure("fake-test-key-not-for-network");

            var translated = await translator.TranslateBatchWithModeAsync(
                new[] { "Hello" }, TranslationEngineMode.DeepLAndHybrid);

            Assert.Equal(new[] { "Merhaba" }, translated);
            Assert.Equal(1, handler.RequestCount);
            Assert.Equal("api.deepl.com", handler.RequestHost);
        }

        [Fact]
        public async Task MyMemoryFallback_RespectsAnonymousDailyCharacterBudget()
        {
            var handler = new MyMemoryQuotaHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            string longText = new string('a', 6000);

            await Assert.ThrowsAsync<InvalidOperationException>(() => translator.TranslateBatchWithModeAsync(
                new[] { longText }, TranslationEngineMode.LingvaAndMyMemory));

            Assert.InRange(handler.TotalMyMemoryCharacters, 1, KeylessOnlineTranslator.MyMemoryAnonymousDailyCharacterLimit);
            Assert.True(handler.TotalMyMemoryCharacters < longText.Length);
        }

        [Fact]
        public void TranslationCache_LoadsOnlyRelevantEntries_AndMatchesNormalizedText()
        {
            string root = Path.Combine(Path.GetTempPath(), $"CacheScope_{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            try
            {
                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                cache.UpsertBatch(new[]
                {
                    ("Open the Door", "Kapıyı aç", "test"),
                    ("Unrelated record", "İlgisiz kayıt", "test")
                });

                var relevant = cache.LoadForSources(new[] { "  open THE door  " });

                Assert.Single(relevant);
                Assert.Equal("Kapıyı aç", relevant["Open the Door"]);
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        [Theory]
        [InlineData("0123456789abcdef0123456789abcdef:fx", "api-free.deepl.com", "DeepL Free bağlantısı başarılı.")]
        [InlineData("0123456789abcdef0123456789abcdef", "api.deepl.com", "DeepL Pro bağlantısı başarılı.")]
        public async Task DeepLConnectionTest_UsesKeyTypeEndpoint_AndDoesNotEchoSecret(
            string key, string expectedHost, string expectedMessage)
        {
            var handler = new DeepLSuccessHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);

            string result = await translator.TestDeepLConnectionAsync(key);

            Assert.Equal(expectedMessage, result);
            Assert.Equal(expectedHost, handler.RequestHost);
            Assert.Equal("DeepL-Auth-Key", handler.AuthorizationScheme);
            Assert.Equal(key, handler.AuthorizationParameter);
            Assert.DoesNotContain(key, result, StringComparison.Ordinal);
        }

        [Fact]
        public async Task GoogleCloudApi_UsesHeaderAuthAndMapsBatchResponsesInOrder()
        {
            var handler = new OfficialProviderSuccessHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            const string key = "google-cloud-test-secret";
            translator.Configure(null, key, null, null);

            var result = await translator.TranslateBatchWithModeAsync(new[] { "first", "second" }, TranslationEngineMode.GoogleCloudOnly);

            Assert.Equal(new[] { "İlk", "İkinci" }, result);
            Assert.Equal("translation.googleapis.com", handler.RequestHost);
            Assert.Equal(key, handler.GoogleApiKey);
            Assert.DoesNotContain(key, handler.RequestUri, StringComparison.Ordinal);
        }

        [Fact]
        public async Task AzureOfficialApi_UsesCurrentRequestSchemaAndMapsResultsInOrder()
        {
            var handler = new OfficialProviderSuccessHandler();
            using var http = new System.Net.Http.HttpClient(handler);
            using var translator = new KeylessOnlineTranslator(http);
            const string key = "azure-test-secret";
            translator.Configure(null, null, key, "westeurope");

            var result = await translator.TranslateBatchWithModeAsync(new[] { "first", "second" }, TranslationEngineMode.AzureTranslatorOnly);

            Assert.Equal(new[] { "İlk", "İkinci" }, result);
            Assert.Equal("api.cognitive.microsofttranslator.com", handler.RequestHost);
            Assert.Contains("api-version=2026-06-06", handler.AzureApiVersion, StringComparison.Ordinal);
            Assert.Equal("westeurope", handler.AzureRegion);
            Assert.Equal(key, handler.AzureApiKey);
        }

        private sealed class TrackingUnavailableHandler : System.Net.Http.HttpMessageHandler
        {
            private int _active;
            public int PeakConcurrentRequests { get; private set; }

            protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                int active = Interlocked.Increment(ref _active);
                PeakConcurrentRequests = Math.Max(PeakConcurrentRequests, active);
                try
                {
                    await Task.Delay(10, cancellationToken);
                    return new System.Net.Http.HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    {
                        Content = new System.Net.Http.StringContent("temporarily unavailable")
                    };
                }
                finally
                {
                    Interlocked.Decrement(ref _active);
                }
            }
        }

        private sealed class RecordingUnavailableHandler : System.Net.Http.HttpMessageHandler
        {
            private readonly System.Collections.Concurrent.ConcurrentBag<string> _requestHosts = new();
            public string[] RequestHosts => _requestHosts.ToArray();

            protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                _requestHosts.Add(request.RequestUri?.Host ?? string.Empty);
                return Task.FromResult(new System.Net.Http.HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = new System.Net.Http.StringContent("simulated unavailable")
                });
            }
        }

        private sealed class DelayedUnavailableHandler : System.Net.Http.HttpMessageHandler
        {
            private int _active;
            private int _peak;
            public int PeakConcurrentRequests => Volatile.Read(ref _peak);

            protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                int active = Interlocked.Increment(ref _active);
                int peak;
                do
                {
                    peak = Volatile.Read(ref _peak);
                    if (active <= peak) break;
                } while (Interlocked.CompareExchange(ref _peak, active, peak) != peak);
                try
                {
                    await Task.Delay(8, cancellationToken);
                    return new System.Net.Http.HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    {
                        Content = new System.Net.Http.StringContent("simulated unavailable")
                    };
                }
                finally { Interlocked.Decrement(ref _active); }
            }
        }

        private sealed class MyMemoryQuotaHandler : System.Net.Http.HttpMessageHandler
        {
            public int TotalMyMemoryCharacters { get; private set; }

            protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken)
            {
                string host = request.RequestUri?.Host ?? string.Empty;
                if (host == "api.mymemory.translated.net")
                {
                    string query = request.RequestUri!.Query;
                    string encodedText = query.Split('&').First(part => part.StartsWith("?q=", StringComparison.Ordinal) || part.StartsWith("q=", StringComparison.Ordinal));
                    string text = Uri.UnescapeDataString(encodedText[(encodedText.IndexOf('=') + 1)..]);
                    TotalMyMemoryCharacters += text.Length;
                    string json = System.Text.Json.JsonSerializer.Serialize(new { responseData = new { translatedText = text } });
                    return Task.FromResult(new System.Net.Http.HttpResponseMessage(HttpStatusCode.OK)
                    { Content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json") });
                }
                return Task.FromResult(new System.Net.Http.HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                { Content = new System.Net.Http.StringContent("simulated unavailable") });
            }
        }

        private sealed class DeepLSuccessHandler : System.Net.Http.HttpMessageHandler
        {
            public string? RequestHost { get; private set; }
            public string? AuthorizationScheme { get; private set; }
            public string? AuthorizationParameter { get; private set; }
            public int RequestCount { get; private set; }

            protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                RequestHost = request.RequestUri?.Host;
                AuthorizationScheme = request.Headers.Authorization?.Scheme;
                AuthorizationParameter = request.Headers.Authorization?.Parameter;
                return Task.FromResult(new System.Net.Http.HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent("{\"translations\":[{\"text\":\"Merhaba\"}]}")
                });
            }
        }

        private sealed class OfficialProviderSuccessHandler : System.Net.Http.HttpMessageHandler
        {
            public string? RequestHost { get; private set; }
            public string? RequestUri { get; private set; }
            public string? GoogleApiKey { get; private set; }
            public string? AzureApiKey { get; private set; }
            public string? AzureRegion { get; private set; }
            public string? AzureApiVersion { get; private set; }

            protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestHost = request.RequestUri?.Host;
                RequestUri = request.RequestUri?.ToString();
                GoogleApiKey = request.Headers.TryGetValues("X-Goog-Api-Key", out var google) ? google.Single() : null;
                AzureApiKey = request.Headers.TryGetValues("Ocp-Apim-Subscription-Key", out var azure) ? azure.Single() : null;
                AzureRegion = request.Headers.TryGetValues("Ocp-Apim-Subscription-Region", out var region) ? region.Single() : null;
                AzureApiVersion = request.RequestUri?.Query;
                string body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
                string response = RequestHost == "translation.googleapis.com"
                    ? "{\"data\":{\"translations\":[{\"translatedText\":\"İlk\"},{\"translatedText\":\"İkinci\"}]}}"
                    : "{\"value\":[{\"translations\":[{\"text\":\"İlk\"}]},{\"translations\":[{\"text\":\"İkinci\"}]}]}";
                return new System.Net.Http.HttpResponseMessage(HttpStatusCode.OK)
                { Content = new System.Net.Http.StringContent(response, System.Text.Encoding.UTF8, "application/json") };
            }
        }

        [Theory]
        [InlineData(StringsFileKind.Strings)]
        [InlineData(StringsFileKind.DlStrings)]
        [InlineData(StringsFileKind.IlStrings)]
        public void StringsCodec_RoundTrip_PreservesTurkishUtf8(StringsFileKind kind)
        {
            var utf8 = new UTF8Encoding(false);
            var input = new List<StringsEntry>
            {
                new() { Id = 101, Text = "Ejderdoğan, Akçay'a hoş geldin! Şehir güvenliği sağlandı." },
                new() { Id = 202, Text = "ĞÜŞİÖÇ ğüşiöç — Kadim Parşömen" }
            };

            byte[] bin = StringsFileCodec.Write(input, kind, utf8);
            var decoded = StringsFileCodec.Read(bin, kind, utf8);

            Assert.Equal(2, decoded.Count);
            Assert.Equal(101u, decoded[0].Id);
            Assert.Equal(input[0].Text, decoded[0].Text);
            Assert.Equal(202u, decoded[1].Id);
            Assert.Equal(input[1].Text, decoded[1].Text);
        }

        [Fact]
        public void PluginRecordCodec_RewritesEmbeddedStrings_AndPreservesEdidAndBinaryDnam()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.esp");
            try
            {
                byte[] espBytes = BuildSyntheticEsp(localized: false, compressRecord: true, includeMaster: true);
                File.WriteAllBytes(tempFile, espBytes);

                var utf8 = new UTF8Encoding(false);
                var extracted = PluginRecordCodec.Extract(tempFile, utf8);

                Assert.False(extracted.Header.IsLocalized);
                Assert.True(extracted.Header.IsMaster);
                // Should extract WEAP:FULL and BOOK:DESC, never EDID or WEAP:DNAM
                Assert.Equal(2, extracted.EmbeddedEntries.Count);
                Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "WEAP" && e.SubrecordType == "FULL" && e.OriginalText == "Iron Sword");
                Assert.Contains(extracted.EmbeddedEntries, e => e.RecordType == "BOOK" && e.SubrecordType == "DESC" && e.OriginalText == "Legend of Skyrim");

                var map = extracted.EmbeddedEntries.ToDictionary(
                    e => e.UniqueKey,
                    e => e.SubrecordType == "FULL" ? "Demir Kılıç" : "Skyrim Efsanesi (ğüşiöç)");

                byte[] modified = PluginRecordCodec.ApplyEmbeddedTranslations(tempFile, map, utf8);
                string outFile = tempFile + ".out.esp";
                File.WriteAllBytes(outFile, modified);

                var reExtracted = PluginRecordCodec.Extract(outFile, utf8);
                Assert.Equal(2, reExtracted.EmbeddedEntries.Count);
                Assert.Contains(reExtracted.EmbeddedEntries, e => e.OriginalText == "Demir Kılıç");
                Assert.Contains(reExtracted.EmbeddedEntries, e => e.OriginalText == "Skyrim Efsanesi (ğüşiöç)");
                Assert.Equal(
                    extracted.EmbeddedEntries.Select(e => (e.FormId, e.RecordType, e.SubrecordType)),
                    reExtracted.EmbeddedEntries.Select(e => (e.FormId, e.RecordType, e.SubrecordType)));
                int headerLength = 24 + (int)BitConverter.ToUInt32(espBytes, 4);
                Assert.Equal(espBytes.AsSpan(0, headerLength).ToArray(), modified.AsSpan(0, headerLength).ToArray());
                File.Delete(outFile);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void BsaArchiveReader_ReadsV105Lz4Archive()
        {
            string tempBsa = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.bsa");
            try
            {
                var utf8 = new UTF8Encoding(false);
                byte[] stringsPayload = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Whiterun" }
                }, StringsFileKind.Strings, utf8);

                byte[] bsaBytes = BuildSyntheticBsaV105("strings", "skyrim_english.strings", stringsPayload);
                File.WriteAllBytes(tempBsa, bsaBytes);

                using var reader = BsaArchiveReader.Open(tempBsa);
                Assert.True(reader.Contains(@"strings\skyrim_english.strings"));
                byte[] extracted = reader.ReadFile(@"strings\skyrim_english.strings");
                var entries = StringsFileCodec.Read(extracted, StringsFileKind.Strings, utf8);
                Assert.Single(entries);
                Assert.Equal("Whiterun", entries[0].Text);
            }
            finally
            {
                if (File.Exists(tempBsa)) File.Delete(tempBsa);
            }
        }

        [Fact]
        public void SwfTurkishFontPatcher_InjectsAllSixTurkishGlyphs_IntoDefineFont3()
        {
            byte[] syntheticSwf = BuildSyntheticSwfWithDefineFont3();
            var (patched, report) = SwfTurkishFontPatcher.PatchTurkishGlyphs(syntheticSwf);

            Assert.True(report.WasModified);
            Assert.Equal(1, report.FontsPatched);
            Assert.Equal(6, report.GlyphsInjected);

            // Second pass must be idempotent
            var (_, secondReport) = SwfTurkishFontPatcher.PatchTurkishGlyphs(patched);
            Assert.False(secondReport.WasModified);
            Assert.Equal(0, secondReport.GlyphsInjected);
        }

        [Fact]
        public void SwfTurkishFontPatcher_AddsMissingLatinLetters_ToEnglishOnlyFont()
        {
            // Fallout 76'nın mağaza etiket fontunda Ü yoktu: "SÜRE" ekranda "S RE" okunuyordu.
            var (patched, report) = SwfTurkishFontPatcher.PatchTurkishGlyphs(BuildSyntheticSwfWithDefineFont3("CGIOSUcgiosu"));
            Assert.Equal(12, report.GlyphsInjected);
            Assert.True(SwfTurkishFontPatcher.ValidateStructure(patched));
            Assert.False(SwfTurkishFontPatcher.PatchTurkishGlyphs(patched).Report.WasModified);
        }

        [Fact]
        public void TagProtector_ProtectsAndRestoresSkyrimTokens()
        {
            string orig = "<Alias=Player> deals <mag> damage in [pagebreak]\nLevel %d!";
            var masked = TagProtector.Mask(orig);
            Assert.DoesNotContain("<Alias=Player>", masked.MaskedText);
            Assert.DoesNotContain("<mag>", masked.MaskedText);
            Assert.DoesNotContain("[pagebreak]", masked.MaskedText);

            // Simulate translator adding spaces around markers
            string simulatedTranslation = masked.MaskedText
                .Replace("deals", "verir")
                .Replace("damage in", "hasar")
                .Replace("Level", "Seviye");
            string restored = TagProtector.Restore(simulatedTranslation, masked.Tokens);

            Assert.True(TagProtector.ValidateTagParity(orig, restored));
            Assert.Contains("<Alias=Player>", restored);
            Assert.Contains("<mag>", restored);
            Assert.Contains("[pagebreak]", restored);
            Assert.Contains("%d", restored);
        }

        [Fact]
        public async Task TranslationPipeline_RefusesOffline_AndCompletesOnlineWithBackupAndModExport()
        {
            string root = Path.Combine(Path.GetTempPath(), $"SkyrimTest_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOutDir = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            string zipOutDir = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ZipOut");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(modOutDir);

            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                var utf8 = new UTF8Encoding(false);

                // Localized Skyrim.esm + BSA v105 + Skyrim - Interface.bsa with fonts_en.swf
                byte[] originalSkyrim = BuildSyntheticEsp(localized: true, compressRecord: false);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), originalSkyrim);
                byte[] stringsBin = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 10, Text = "Whiterun" },
                    new StringsEntry { Id = 11, Text = "Enter <Alias=Player> house" },
                    new StringsEntry { Id = 12, Text = "Fus Ro Dah" }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", stringsBin));
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Interface.bsa"),
                    BuildSyntheticBsaV105("Interface", "fonts_en.swf", BuildSyntheticSwfWithDefineFont3()));

                // Creation Club ESL (non-localized)
                byte[] originalCreation = BuildSyntheticEsp(localized: false, compressRecord: false);
                File.WriteAllBytes(Path.Combine(dataDir, "ccFish001.esl"), originalCreation);

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                Assert.True(detected.Found);

                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                Assert.Equal(2, plugins.Count);
                Assert.Contains(plugins, p => p.FileName == "Skyrim.esm" && p.Category == PluginCategory.BaseGame && p.IsLocalized);
                Assert.Contains(plugins, p => p.FileName == "ccFish001.esl" && p.Category == PluginCategory.CreationClub && !p.IsLocalized);

                var glossary = new TurkishGlossary();
                glossary.AddOrUpdate("Whiterun", "Akçay");
                glossary.RebuildPhraseRules();

                using (var cache = new TranslationCacheDb(Path.Combine(root, "cache.db")))
                {
                    // 1. Offline must fail fast!
                    var offlinePipeline = new TranslationPipeline(glossary, cache, new FakeTranslator(isOnline: false));
                    await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        offlinePipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                        {
                            InstallMode = InstallMode.ModExport,
                            OutputDirectory = modOutDir
                        }));

                    // 2. Online run -> isolated ModExport with a 0-Error Audit
                    var onlinePipeline = new TranslationPipeline(glossary, cache, new FakeTranslator(isOnline: true));
                    var modResult = await onlinePipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                    {
                        InstallMode = InstallMode.ModExport,
                        OutputDirectory = modOutDir,
                        PatchTurkishFontGlyphs = true,
                        SystemArchiveRoot = Path.Combine(root, "IsolatedArchives"),
                    });

                    Assert.True(modResult.Audit.IsZeroErrorComplete);
                    Assert.True(File.Exists(GameStateManifest.GetManifestPath(
                        GameType.SkyrimSE, Path.Combine(root, "IsolatedArchives"), detected.InstallPath)));
                    Assert.Equal(1, modResult.Analysis.SkippedDragonCount);
                    Assert.Contains(modResult.Workspace.Entries, e => e.OriginalText == "Fus Ro Dah" && e.TranslatedText == "Fus Ro Dah");
                    Assert.Null(modResult.Deployment.BackupCreated);
                    Assert.True(File.Exists(Path.Combine(modResult.Deployment.OutputFolder, "Strings", "Skyrim_English.STRINGS")));
                    Assert.True(File.Exists(Path.Combine(modResult.Deployment.OutputFolder, "Interface", "fonts_en.swf")));
                    Assert.True(File.Exists(Path.Combine(modResult.Deployment.OutputFolder, "Interface", "fontconfig.txt")));
                    Assert.True(File.Exists(Path.Combine(modResult.Deployment.OutputFolder, "ccFish001.esl")));
                    Assert.Equal(originalSkyrim, File.ReadAllBytes(Path.Combine(dataDir, "Skyrim.esm")));
                    Assert.Equal(originalCreation, File.ReadAllBytes(Path.Combine(dataDir, "ccFish001.esl")));
                    Assert.False(File.Exists(Path.Combine(dataDir, "Interface", "fonts_en.swf")));

                    // 3. Mod Export Mode -> creates folder + ZIP
                    var zipResult = await onlinePipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                    {
                        InstallMode = InstallMode.ModExport,
                        OutputDirectory = zipOutDir,
                        ModName = "Test_TR_Mod",
                        CreateZipArchive = true,
                        PatchTurkishFontGlyphs = true
                    });
                    Assert.True(File.Exists(zipResult.Deployment.ZipPath));
                    using (var zip = ZipFile.OpenRead(zipResult.Deployment.ZipPath!))
                    {
                        Assert.Contains(zip.Entries, entry => entry.FullName == "Data/Strings/Skyrim_English.STRINGS");
                        Assert.Contains(zip.Entries, entry => entry.FullName == "fomod/info.xml");
                    }

                    // Package output must never be routed into the game tree, even when the caller selected it.
                    await Assert.ThrowsAsync<InvalidOperationException>(() => onlinePipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                    {
                        InstallMode = InstallMode.ModExport,
                        OutputDirectory = detected.InstallPath,
                        PatchTurkishFontGlyphs = false
                    }));
                }
            }
            finally
            {
                if (Directory.Exists(modOutDir)) Directory.Delete(modOutDir, recursive: true);
                if (Directory.Exists(zipOutDir)) Directory.Delete(zipOutDir, recursive: true);
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void TurkishGlossary_ScansJsonCsvAndXTranslatorXml()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"GlossTest_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                File.WriteAllText(Path.Combine(tempDir, "custom.csv"), "Iron Ingot;Demir Külçesi\nSteel Ingot;Çelik Külçesi\n");
                File.WriteAllText(Path.Combine(tempDir, "xtrans.xml"),
                    "<SSTXMLRessources><Content><String><Source>Sweetroll</Source><Dest>Tatlı Çörek</Dest></String></Content></SSTXMLRessources>");

                var glossary = new TurkishGlossary();
                var report = glossary.LoadFromDirectory(tempDir);

                Assert.Equal(2, report.ExternalFilesScanned);
                Assert.True(glossary.TryExactMatch("Iron Ingot", out string tr1));
                Assert.Equal("Demir Külçesi", tr1);
                Assert.True(glossary.TryExactMatch("Sweetroll", out string tr2));
                Assert.Equal("Tatlı Çörek", tr2);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
        }

        [Fact]
        public void ContentAnalyzer_And_EmbeddedGlossary_WorkAsExpected()
        {
            var glossary = new TurkishGlossary();
            Assert.True(glossary.LoadEmbeddedDefault() > 100);
            Assert.True(glossary.TryExactMatch("Dragonborn", out string dbTr) && dbTr == "Ejderdoğan");
            Assert.Equal("Ejderdoğan, Akçay'a girdi.",
                glossary.ApplyPostTranslationConsistency("Dragonborn entered Whiterun.", "Ejderha doğan, Beyaz koşu'a girdi."));

            Assert.Equal(ContentDisposition.SkipDragonOrNonEnglish,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "Fus Ro Dah", RecordType = "INFO:NAM1" }, true));
            Assert.Equal(ContentDisposition.SkipDragonOrNonEnglish,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "Fus", RecordType = "WOOP:FULL" }, true));
            Assert.Equal(ContentDisposition.Translate,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "Force", RecordType = "WOOP:TNAM" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "meshes\\iron.nif", RecordType = "STAT:FULL" }, true));
            Assert.Equal(ContentDisposition.Translate,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "Open the iron door.", RecordType = "MESG:ITXT" }, true));

            Assert.False(TranslationAuditor.LooksUntranslatedEnglish("Jarl Balgruuf", "Jarl Balgruuf", glossary));
            Assert.False(TranslationAuditor.LooksUntranslatedEnglish("Aventus Aretino", "Aventus Aretino", glossary));
            Assert.True(TranslationAuditor.LooksUntranslatedEnglish("Open the iron door", "Open the iron door", glossary));
            Assert.True(TranslationAuditor.LooksUntranslatedEnglish("Sword of Fire", "Sword of Fire", glossary));

            Assert.True(SmartSkyrimPhraseEngine.TryTranslate("Dwarven Greatsword of Sparks", glossary, out string t1));
            Assert.Equal("Kıvılcım Dwemer Büyük Kılıcı", t1);
            Assert.True(SmartSkyrimPhraseEngine.TryTranslate("Potion of Extreme Healing", glossary, out string t2));
            Assert.Equal("Üstün İyileşme İksiri", t2);
            Assert.True(SmartSkyrimPhraseEngine.TryTranslate("Spell Tome: Fast Healing", glossary, out string t3));
            Assert.Equal("Büyü Kitabı: Hızlı İyileşme", t3);
            Assert.True(SmartSkyrimPhraseEngine.TryTranslate("Elven Boots of Muffling", glossary, out string t4));
            Assert.Equal("Sessiz Adım Elf Çizmeleri", t4);

            Assert.Equal(GameFamily.Skyrim, GameCatalog.GetFamily(GameType.SkyrimSE));
            Assert.Equal(GameFamily.Skyrim, GameCatalog.GetFamily(GameType.SkyrimLE));
            Assert.Equal(GameFamily.Fallout3, GameCatalog.GetFamily(GameType.Fallout3));
            Assert.Equal(GameFamily.FalloutNV, GameCatalog.GetFamily(GameType.FalloutNV));
            Assert.Equal(GameFamily.Fallout4, GameCatalog.GetFamily(GameType.Fallout4));
            Assert.Equal(GameFamily.Fallout4, GameCatalog.GetFamily(GameType.Fallout4VR));
            Assert.Equal("377160", GameCatalog.Fallout4.SteamAppId);
            Assert.Equal("611660", GameCatalog.Fallout4VR.SteamAppId);
            Assert.Equal("489830", GameCatalog.SkyrimSE.SteamAppId);
            Assert.Equal("611670", GameCatalog.SkyrimVR.SteamAppId);
            Assert.Equal("72850", GameCatalog.SkyrimLE.SteamAppId);
        }

        [Fact]
        public async Task DeltaMode_SkipsCleanExisting_And_RepairsCrookedTranslations()
        {
            string root = Path.Combine(Path.GetTempPath(), $"DeltaTest_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOutDir = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(modOutDir);

            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                var utf8 = new UTF8Encoding(false);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildSyntheticEsp(localized: true, compressRecord: false));
                byte[] stringsBin = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Open Iron Door" },
                    new StringsEntry { Id = 2, Text = "Read the Book" },
                    new StringsEntry { Id = 3, Text = "Search the Chest" }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", stringsBin));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();

                using (var cache = new TranslationCacheDb(Path.Combine(root, "cache.db")))
                {
                    // Seed 1 clean cached entry, 1 crooked mojibake entry, and 1 ASCII typo entry
                    cache.UpsertBatch(new[]
                    {
                        ("Open Iron Door", "Demir Kapıyı Aç", "prev"),
                        ("Read the Book", "KitabÄ± Oku", "broken-prev")
                    }, TranslationContextProfile.CacheScope(new TranslationOptions { TargetGameFamily = GameFamily.Skyrim }));

                    var calledSources = new List<string>();
                    var spyTranslator = new SpyTranslator(calledSources);
                    var pipeline = new TranslationPipeline(glossary, cache, spyTranslator);

                    var result = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                    {
                        InstallMode = InstallMode.ModExport,
                        OutputDirectory = modOutDir,
                        ModName = "DeltaMod",
                        PatchTurkishFontGlyphs = false
                    });

                    Assert.True(result.Audit.IsZeroErrorComplete);
                    // Clean cached "Open Iron Door" MUST NOT be sent to translator again!
                    Assert.DoesNotContain("Open Iron Door", calledSources);
                    // Crooked "Read the Book" and new "Search the Chest" MUST be translated!
                    Assert.Contains("Read the Book", calledSources);
                    Assert.Contains("Search the Chest", calledSources);
                    Assert.Equal("Demir Kapıyı Aç", result.Workspace.Entries.First(e => e.OriginalText == "Open Iron Door").TranslatedText);
                }
            }
            finally
            {
                if (Directory.Exists(modOutDir)) Directory.Delete(modOutDir, recursive: true);
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        private sealed class SpyTranslator : IOnlineTranslator
        {
            private readonly List<string> _called;
            public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
            public SpyTranslator(List<string> called) => _called = called;
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string englishText, CancellationToken ct = default)
            {
                lock (_called) _called.Add(englishText);
                return Task.FromResult(englishText switch
                {
                    "Read the Book" => "Kitabı Oku",
                    "Search the Chest" => "Sandığı Ara",
                    _ => "Çevrildi: " + englishText
                });
            }
            public async Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default)
            {
                var list = new List<string>(englishTexts.Count);
                foreach (var t in englishTexts) list.Add(await TranslateAsync(t, ct));
                return list;
            }
        }

        [Fact]
        public async Task KeylessOnlineTranslator_RespectsCancellationCleanly()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            using var translator = new KeylessOnlineTranslator();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                translator.TranslateAsync("Open the door", cts.Token));
        }

        [Fact]
        public async Task ModWithAutoFallback_FailsClosed_WithoutModifyingGameFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), $"FallbackTest_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string existingOutputParent = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ExistingMod");
            string existingMod = Path.Combine(existingOutputParent, "Skyrim_Turkce_Yama_TR");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(existingMod);
            File.WriteAllText(Path.Combine(existingMod, "keep.txt"), "keep-existing-mod");
            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                var utf8 = new UTF8Encoding(false);
                byte[] originalPlugin = BuildSyntheticEsp(localized: true, compressRecord: false);
                string originalPluginPath = Path.Combine(dataDir, "Skyrim.esm");
                File.WriteAllBytes(originalPluginPath, originalPlugin);
                byte[] stringsBin = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "New Game" }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", stringsBin));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();

                using (var cache = new TranslationCacheDb(Path.Combine(root, "cache.db")))
                {
                    var pipeline = new TranslationPipeline(glossary, cache, new FakeTranslator(isOnline: true));

                    // An unavailable mod output must fail closed, never write into the game Data folder.
                    var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.RunAsync(
                        detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                    {
                        InstallMode = InstallMode.ModWithAutoFallback,
                        LanguageStrategy = LanguageDeploymentStrategy.AddTurkishLanguage,
                        OutputDirectory = existingOutputParent,
                        SystemArchiveRoot = Path.Combine(root, "IsolatedArchives"),
                        BackupSavesBeforeDirectInstall = false
                    }));

                    Assert.Contains("doğrudan oyun dosyalarına kurulum yapılmadı", ex.Message, StringComparison.OrdinalIgnoreCase);
                    Assert.Equal(originalPlugin, File.ReadAllBytes(originalPluginPath));
                    Assert.Equal("keep-existing-mod", File.ReadAllText(Path.Combine(existingMod, "keep.txt")));
                    Assert.False(File.Exists(Path.Combine(dataDir, "Strings", "Skyrim_Turkish.STRINGS")));
                    Assert.False(File.Exists(Path.Combine(root, "Aether_Yama_Kaldir.bat")));
                    Assert.False(Directory.Exists(BackupManager.GetBackupRoot(root)));
                    Assert.Throws<InvalidDataException>(() => PluginRecordCodec.VerifyPluginBinaryIntegrity(new byte[] { 1, 2, 3 }));
                }
            }
            finally
            {
                if (Directory.Exists(existingOutputParent)) Directory.Delete(existingOutputParent, recursive: true);
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        [Theory]
        [InlineData("Skyrim.esm")]
        [InlineData("Prospector.esp")]
        [InlineData("Creation.esl")]
        [InlineData("Fallout4.esm")]
        public void DirectInstallRejectsPluginRewritesForEverySupportedGame(string relativePath)
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                PatchInstaller.ValidateDirectInstallPayload(new[] { relativePath }));
            Assert.Contains("ESM/ESP/ESL", ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void UninstallReportsUntrackedTurkishOverridesAndPreservesIniAndModManagerFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), $"UninstallAudit_{Guid.NewGuid():N}");
            string data = Path.Combine(root, "Data");
            string strings = Path.Combine(data, "Strings");
            string mo2 = Path.Combine(root, "MO2Mods");
            string modFolder = Path.Combine(mo2, "Skyrim_Turkce_Yama_TR");
            string vortex = Path.Combine(root, "VortexDownloads");
            string vortexZip = Path.Combine(vortex, "Skyrim_Turkce_Yama_TR.zip");
            Directory.CreateDirectory(strings);
            Directory.CreateDirectory(modFolder);
            Directory.CreateDirectory(vortex);
            try
            {
                byte[] localizedOriginal = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Bu beceriyi geliştirmek için devam etmek istiyorum. Lütfen kaydet." }
                }, StringsFileKind.Strings, new UTF8Encoding(false));
                string table = Path.Combine(strings, "Skyrim_English.STRINGS");
                File.WriteAllBytes(table, localizedOriginal);
                string backupId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
                string backupDir = Path.Combine(BackupManager.GetBackupRoot(root), backupId);
                string savedTable = Path.Combine(backupDir, "Data", @"Strings\Skyrim_English.STRINGS");
                Directory.CreateDirectory(Path.GetDirectoryName(savedTable)!);
                File.WriteAllBytes(savedTable, localizedOriginal);
                var manifest = new BackupManifest
                {
                    BackupId = backupId,
                    GameInstallPath = root,
                    GameDisplayName = "Skyrim",
                    Files = new List<BackupFileRecord>
                    {
                        new() { RelativeDataPath = @"Strings\Skyrim_English.STRINGS", ExistedOriginally = true }
                    }
                };
                Directory.CreateDirectory(backupDir);
                File.WriteAllText(Path.Combine(backupDir, "backup_manifest.json"), System.Text.Json.JsonSerializer.Serialize(manifest));
                File.WriteAllBytes(table, StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Patched text" }
                }, StringsFileKind.Strings, new UTF8Encoding(false)));

                string untrackedOverride = Path.Combine(data, "Interface", "Translate_ENGLISH.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(untrackedOverride)!);
                File.WriteAllText(untrackedOverride, "A mod-owned override");
                File.WriteAllText(Path.Combine(modFolder, "keep.txt"), "keep-mod");
                File.WriteAllText(vortexZip, "keep-archive");

                string iniPath = Path.Combine(root, "user.ini");
                string iniBackup = Path.Combine(root, "ini-backup.ini");
                File.WriteAllText(iniPath, "user-edited-ini");
                File.WriteAllText(iniBackup, "older-ini-backup");
                manifest.IniOriginalPath = iniPath;
                manifest.IniBackupPath = iniBackup;
                File.WriteAllText(
                    Path.Combine(BackupManager.GetBackupRoot(root), manifest.BackupId, "backup_manifest.json"),
                    System.Text.Json.JsonSerializer.Serialize(manifest));

                var report = BackupManager.UninstallTurkishPatchDetailed(root);

                Assert.NotNull(report.Error);
                Assert.Contains("Güvenilir İngilizce BSA kaynağı yok", report.Error, StringComparison.Ordinal);
                Assert.NotEqual(localizedOriginal, File.ReadAllBytes(table));
                Assert.Contains("Patched text", StringsFileCodec.Read(File.ReadAllBytes(table), StringsFileKind.Strings, new UTF8Encoding(false))[0].Text);
                Assert.Equal("A mod-owned override", File.ReadAllText(untrackedOverride));
                Assert.Equal("user-edited-ini", File.ReadAllText(iniPath));
                Assert.Equal("keep-mod", File.ReadAllText(Path.Combine(modFolder, "keep.txt")));
                Assert.Equal("keep-archive", File.ReadAllText(vortexZip));
                Assert.True(report.HasPotentialResiduals);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void DirectInstallBackupRejectsTurkishBytesForEnglishOriginalPath()
        {
            string root = Path.Combine(Path.GetTempPath(), $"TrustedBackupReject_{Guid.NewGuid():N}");
            string rel = @"Strings\Skyrim_English.STRINGS";
            string target = Path.Combine(root, "Data", rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            byte[] localized = StringsFileCodec.Write(new[]
            {
                new StringsEntry { Id = 1, Text = "Bu göreve devam etmek için lütfen kaydet." }
            }, StringsFileKind.Strings, new UTF8Encoding(false));
            byte[] english = StringsFileCodec.Write(new[]
            {
                new StringsEntry { Id = 1, Text = "Save before continuing this quest." }
            }, StringsFileKind.Strings, new UTF8Encoding(false));
            File.WriteAllBytes(target, localized);
            try
            {
                var source = new VerifiedLocalizationSource
                {
                    Bytes = english,
                    ArchivePath = Path.Combine(root, "Data", "Skyrim - Interface.bsa"),
                    ArchiveEntry = rel,
                    Language = "en",
                    IsTrustedGameArchive = true
                };
                // Eşleşmeyen gevşek dosya kurulumu durdurmaz: silinmeden "_eski_gevsek" klasörüne taşınır.
                BackupManager.CreateBackup(
                    root, "Skyrim", new[] { rel }, GameType.SkyrimSE, "1.7.104.0",
                    new Dictionary<string, VerifiedLocalizationSource>(StringComparer.OrdinalIgnoreCase) { [rel] = source });

                Assert.Equal(localized, File.ReadAllBytes(target)); // yerinde kalır
                string moved = Directory.GetFiles(BackupManager.GetBackupRoot(root), "*.STRINGS", SearchOption.AllDirectories)
                    .Single(f => f.Contains("_eski_gevsek", StringComparison.OrdinalIgnoreCase));
                Assert.Equal(localized, File.ReadAllBytes(moved));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void DirectInstallBackupRequiresTrustedEnglishSourceBeforeCreatingBackup()
        {
            string root = Path.Combine(Path.GetTempPath(), $"MissingTrustedSource_{Guid.NewGuid():N}");
            string rel = @"Strings\Skyrim_English.STRINGS";
            string target = Path.Combine(root, "Data", rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, StringsFileCodec.Write(new[]
            {
                new StringsEntry { Id = 1, Text = "Save before continuing this quest." }
            }, StringsFileKind.Strings, new UTF8Encoding(false)));
            try
            {
                var ex = Assert.Throws<InvalidDataException>(() => BackupManager.CreateBackup(root, "Skyrim", new[] { rel }));
                Assert.Contains("Güvenilir BSA orijinal kaynağı yok", ex.Message, StringComparison.Ordinal);
                Assert.False(Directory.Exists(BackupManager.GetBackupRoot(root)));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void DirectInstallBackupAcceptsTrustedBinaryFontSource()
        {
            string root = Path.Combine(Path.GetTempPath(), $"TrustedFontSource_{Guid.NewGuid():N}");
            string rel = @"Interface\fonts_en.swf";
            byte[] originalFont = { 0x46, 0x57, 0x53, 0x09, 0x00 };
            byte[] patchedFont = { 0x46, 0x57, 0x53, 0x09, 0x01 };
            string target = Path.Combine(root, "Data", rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, originalFont);
            try
            {
                var source = new VerifiedLocalizationSource
                {
                    Bytes = originalFont,
                    ArchivePath = Path.Combine(root, "Data", "Skyrim - Interface.bsa"),
                    ArchiveEntry = rel,
                    Language = "binary",
                    IsTrustedGameArchive = true
                };
                var manifest = BackupManager.CreateBackup(root, "Skyrim", new[] { rel }, GameType.SkyrimSE,
                    "1.7.104.0", new Dictionary<string, VerifiedLocalizationSource> { [rel] = source });
                File.WriteAllBytes(target, patchedFont);
                BackupManager.RecordInstalledFileHashes(manifest, new Dictionary<string, byte[]> { [rel] = patchedFont });

                Assert.Equal(1, BackupManager.RestoreBackup(manifest));
                Assert.Equal(originalFont, File.ReadAllBytes(target));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void RestoreUsesHashVerifiedBsaEnglishSourceAndIgnoresIni()
        {
            string root = Path.Combine(Path.GetTempPath(), $"TrustedRestore_{Guid.NewGuid():N}");
            string rel = @"Strings\Skyrim_English.STRINGS";
            string target = Path.Combine(root, "Data", rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            byte[] english = StringsFileCodec.Write(new[]
            {
                new StringsEntry { Id = 1, Text = "Save before continuing this quest." }
            }, StringsFileKind.Strings, new UTF8Encoding(false));
            byte[] patched = StringsFileCodec.Write(new[]
            {
                new StringsEntry { Id = 1, Text = "Bu göreve devam etmeden önce kaydet." }
            }, StringsFileKind.Strings, new UTF8Encoding(false));
            File.WriteAllBytes(target, english);
            string ini = Path.Combine(root, "Skyrim.ini");
            File.WriteAllText(ini, "user-owned-config");
            try
            {
                var source = new VerifiedLocalizationSource
                {
                    Bytes = english,
                    ArchivePath = Path.Combine(root, "Data", "Skyrim - Interface.bsa"),
                    ArchiveEntry = rel,
                    Language = "en",
                    IsTrustedGameArchive = true
                };
                var sources = new Dictionary<string, VerifiedLocalizationSource>(StringComparer.OrdinalIgnoreCase) { [rel] = source };
                var manifest = BackupManager.CreateBackup(root, "Skyrim", new[] { rel }, GameType.SkyrimSE, "1.7.104.0", sources);
                manifest.IniOriginalPath = ini;
                manifest.IniBackupPath = Path.Combine(root, "ini-backup.ini");
                File.WriteAllText(manifest.IniBackupPath, "stale-backup");
                File.WriteAllText(Path.Combine(BackupManager.GetBackupRoot(root), manifest.BackupId, "backup_manifest.json"),
                    System.Text.Json.JsonSerializer.Serialize(manifest));
                File.WriteAllBytes(target, patched);
                BackupManager.RecordInstalledFileHashes(manifest,
                    new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [rel] = patched });

                int count = BackupManager.RestoreBackup(manifest);

                Assert.Equal(1, count);
                Assert.Equal(english, File.ReadAllBytes(target));
                Assert.Equal("user-owned-config", File.ReadAllText(ini));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void GameDataScopeSeparatesGameAndInstallCacheRoots()
        {
            string root = Path.Combine(Path.GetTempPath(), "AetherIsolation");
            string skyrim = GameDataIsolation.GetTranslationCachePath(GameType.SkyrimSE, @"C:\Games\Skyrim", root);
            string fallout = GameDataIsolation.GetTranslationCachePath(GameType.Fallout4, @"C:\Games\Skyrim", root);
            string secondSkyrim = GameDataIsolation.GetTranslationCachePath(GameType.SkyrimSE, @"D:\Games\Skyrim", root);
            string same = GameDataIsolation.GetTranslationCachePath(GameType.SkyrimSE, @"c:\games\skyrim", root);
            string skyrimManifest = GameStateManifest.GetManifestPath(GameType.SkyrimSE, root, @"C:\Games\Skyrim");
            string falloutManifest = GameStateManifest.GetManifestPath(GameType.Fallout4, root, @"C:\Games\Skyrim");

            Assert.NotEqual(skyrim, fallout);
            Assert.NotEqual(skyrim, secondSkyrim);
            Assert.Equal(skyrim, same);
            Assert.NotEqual(skyrimManifest, falloutManifest);
        }

        [Fact]
        public void ExternalGlossaryLoadingRejectsOtherGameSpecificDictionaries()
        {
            string root = Path.Combine(Path.GetTempPath(), $"GlossaryIsolation_{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            try
            {
                File.WriteAllText(Path.Combine(root, "skyrim_glossary.json"), "{\"Skyrim Only\":\"Skyrim TR\"}");
                File.WriteAllText(Path.Combine(root, "fallout4_glossary.json"), "{\"Fallout Four Only\":\"FO4 TR\"}");
                File.WriteAllText(Path.Combine(root, "falloutnv_glossary.json"), "{\"New Vegas Only\":\"FNV TR\"}");
                File.WriteAllText(Path.Combine(root, "fallout_glossary.json"), "{\"Shared Fallout Term\":\"Fallout TR\"}");

                var skyrim = new TurkishGlossary();
                var skyrimReport = skyrim.LoadFromDirectory(root, GameFamily.Skyrim);
                Assert.Equal(1, skyrimReport.ExternalTermsLoaded);
                Assert.True(skyrim.ExactTerms.ContainsKey("Skyrim Only"));
                Assert.False(skyrim.ExactTerms.ContainsKey("Shared Fallout Term"));

                var fallout4 = new TurkishGlossary();
                var falloutReport = fallout4.LoadFromDirectory(root, GameFamily.Fallout4);
                Assert.Equal(2, falloutReport.ExternalTermsLoaded);
                Assert.True(fallout4.ExactTerms.ContainsKey("Fallout Four Only"));
                Assert.True(fallout4.ExactTerms.ContainsKey("Shared Fallout Term"));
                Assert.False(fallout4.ExactTerms.ContainsKey("Skyrim Only"));
                Assert.False(fallout4.ExactTerms.ContainsKey("New Vegas Only"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void AuditWith466UntranslatedEntriesCannotReportFullSuccess()
        {
            var audit = new AuditSummary
            {
                TotalEntries = 99_048,
                VerifiedZeroError = 98_582,
                UntranslatedRemaining = 466
            };

            Assert.False(audit.IsZeroErrorComplete);
            Assert.InRange(audit.VerifiedCoveragePercentage, 99.52, 99.54);
            Assert.True(audit.VerifiedCoveragePercentage < 100);
        }

        [Fact]
        public void DirectInstallAllowsOnlyNonPluginLocalizationPayloads()
        {
            PatchInstaller.ValidateDirectInstallPayload(new[]
            {
                @"Strings\Skyrim_Turkish.STRINGS",
                @"Interface\fonts_en.swf"
            });
        }

        [InstalledGameFact]
        [Trait("Category", "InstalledGameReadOnly")]
        public void InstalledSkyrimPatchAndCreationManifest_AreReadOnlyAndStructurallyValid()
        {
            string gameRoot = Environment.GetEnvironmentVariable("AETHER_SKYRIM_INSTALL")
                ?? throw new InvalidOperationException("Set AETHER_SKYRIM_INSTALL to opt into this read-only installed-game audit.");
            string originalBackup = Environment.GetEnvironmentVariable("AETHER_SKYRIM_ORIGINAL_BACKUP")
                ?? throw new InvalidOperationException("Set AETHER_SKYRIM_ORIGINAL_BACKUP to the direct-install backup directory.");
            string patchSnapshot = Environment.GetEnvironmentVariable("AETHER_SKYRIM_PATCH_SNAPSHOT")
                ?? throw new InvalidOperationException("Set AETHER_SKYRIM_PATCH_SNAPSHOT to the read-only patch snapshot.");

            var manifest = System.Text.Json.JsonSerializer.Deserialize<BackupManifest>(
                File.ReadAllText(Path.Combine(originalBackup, "backup_manifest.json")))!;
            string data = Path.Combine(gameRoot, "Data");
            Assert.DoesNotContain(manifest.Files, f => Path.GetExtension(f.RelativeDataPath).Equals(".bsa", StringComparison.OrdinalIgnoreCase));

            foreach (var file in manifest.Files)
            {
                string installed = Path.Combine(data, file.RelativeDataPath);
                Assert.True(File.Exists(installed), $"Missing installed patch file: {file.RelativeDataPath}");
                byte[] currentBytes = File.ReadAllBytes(installed);
                string extension = Path.GetExtension(installed);
                if (extension.Equals(".strings", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".dlstrings", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".ilstrings", StringComparison.OrdinalIgnoreCase))
                {
                    var kind = StringsFileCodec.DetectKind(installed);
                    var parsed = StringsFileCodec.Read(currentBytes, kind, new UTF8Encoding(false));
                    Assert.Equal(parsed.Count, parsed.Select(e => e.Id).Distinct().Count());
                }
                else if (extension.Equals(".esm", StringComparison.OrdinalIgnoreCase) ||
                         extension.Equals(".esp", StringComparison.OrdinalIgnoreCase) ||
                         extension.Equals(".esl", StringComparison.OrdinalIgnoreCase))
                {
                    PluginRecordCodec.VerifyPluginBinaryIntegrity(currentBytes);
                    if (!file.ExistedOriginally) continue;

                    string original = Path.Combine(originalBackup, "Data", file.RelativeDataPath);
                    Assert.True(File.Exists(original), $"Missing original plugin backup: {file.RelativeDataPath}");
                    byte[] originalBytes = File.ReadAllBytes(original);
                    PluginRecordCodec.VerifyPluginBinaryIntegrity(originalBytes);
                    uint headerLength = 24 + BitConverter.ToUInt32(originalBytes, 4);
                    Assert.Equal(originalBytes.AsSpan(0, (int)headerLength).ToArray(), currentBytes.AsSpan(0, (int)headerLength).ToArray());

                    string tempRoot = Path.Combine(Path.GetTempPath(), $"AetherPluginAudit_{Guid.NewGuid():N}");
                    Directory.CreateDirectory(tempRoot);
                    try
                    {
                        string originalTemp = Path.Combine(tempRoot, Path.GetFileName(original));
                        string currentTemp = Path.Combine(tempRoot, "patched_" + Path.GetFileName(installed));
                        File.WriteAllBytes(originalTemp, originalBytes);
                        File.WriteAllBytes(currentTemp, currentBytes);
                        var before = PluginRecordCodec.Extract(originalTemp, new UTF8Encoding(false));
                        var after = PluginRecordCodec.Extract(currentTemp, new UTF8Encoding(false));
                        Assert.Equal(before.Header.IsMaster, after.Header.IsMaster);
                        Assert.Equal(before.Header.IsLocalized, after.Header.IsLocalized);
                        Assert.Equal(before.Header.IsEslFlagged, after.Header.IsEslFlagged);
                        Assert.Equal(before.EmbeddedEntries.Select(e => (e.FormId, e.RecordType, e.SubrecordType)),
                            after.EmbeddedEntries.Select(e => (e.FormId, e.RecordType, e.SubrecordType)));
                    }
                    finally
                    {
                        if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
                    }
                }
            }

            string localState = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Skyrim Special Edition");
            foreach (string fileName in new[] { "Plugins.txt", "ContentCatalog.txt" })
                Assert.Equal(File.ReadAllBytes(Path.Combine(patchSnapshot, "RuntimeState", fileName)),
                    File.ReadAllBytes(Path.Combine(localState, fileName)));

            using var catalog = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
                Path.Combine(localState, "ContentCatalog.txt")));
            var manifestByPath = manifest.Files.ToDictionary(f => f.RelativeDataPath, StringComparer.OrdinalIgnoreCase);
            foreach (var creation in catalog.RootElement.EnumerateObject())
            {
                if (!creation.Value.TryGetProperty("Files", out var creationFiles) ||
                    creationFiles.ValueKind != System.Text.Json.JsonValueKind.Array ||
                    !creation.Value.TryGetProperty("FilesSize", out var expectedSize))
                    continue;
                long currentSize = 0;
                long originalPackageSize = 0;
                foreach (var name in creationFiles.EnumerateArray())
                {
                    string relative = name.GetString()!;
                    var path = Path.Combine(data, relative);
                    Assert.True(File.Exists(path), $"Creation file missing: {Path.GetFileName(path)}");
                    currentSize += new FileInfo(path).Length;
                    string originalPath = Path.Combine(originalBackup, "Data", relative);
                    originalPackageSize += manifestByPath.TryGetValue(relative, out var record) && record.ExistedOriginally && File.Exists(originalPath)
                        ? new FileInfo(originalPath).Length
                        : new FileInfo(path).Length;
                }
                long catalogSize = expectedSize.GetInt64();
                Assert.Equal(catalogSize, originalPackageSize);
                if (currentSize != catalogSize)
                    _output.WriteLine($"Creation content size mismatch (modified files): {creation.Name} current={currentSize} catalog={catalogSize} delta={currentSize-catalogSize}");
            }
        }

        [Fact]
        public async Task ModManagerZip_HasFomodInfo_VortexDomains_And_StrictThreeStages()
        {
            // Vortex's own game ids (folder names under %APPDATA%\Vortex / %PROGRAMDATA%\vortex), not Nexus URL domains.
            Assert.Equal("skyrimse", GameDetector.GetVortexGameDomain(GameType.SkyrimSE));
            Assert.Equal("fallout4", GameDetector.GetVortexGameDomain(GameType.Fallout4));
            Assert.Equal("fallout4vr", GameDetector.GetVortexGameDomain(GameType.Fallout4VR));
            Assert.Equal("falloutnv", GameDetector.GetVortexGameDomain(GameType.FalloutNV));

            string root = Path.Combine(Path.GetTempPath(), $"ModMgrTest_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOutDir = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(modOutDir);

            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                var utf8 = new UTF8Encoding(false);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildSyntheticEsp(localized: true, compressRecord: false));
                byte[] stringsBin = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Start New Adventure" }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", stringsBin));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();

                var phases = new List<string>();
                var progress = new SyncProgress(r => { lock (phases) phases.Add(r.Phase); });

                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                var pipeline = new TranslationPipeline(glossary, cache, new FakeTranslator(isOnline: true));
                var res = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                {
                    InstallMode = InstallMode.ModManager,
                    OutputDirectory = modOutDir,
                    ModName = "VortexMo2Mod",
                    CreateZipArchive = true,
                    PatchTurkishFontGlyphs = false
                }, progress);

                Assert.True(res.Audit.IsZeroErrorComplete);
                Assert.True(res.GameTest.Passed);
                Assert.True(File.Exists(res.Deployment.ZipPath));
                Assert.False(res.Deployment.InstalledToMo2);
                Assert.False(res.Deployment.InstalledToVortex);
                Assert.Equal(modOutDir, res.Deployment.OutputFolder);
                Assert.True(Directory.Exists(Path.Combine(modOutDir, "Strings")));
                Assert.False(Directory.Exists(Path.Combine(modOutDir, "VortexMo2Mod")));
                Assert.Equal(Path.Combine(modOutDir, "VortexMo2Mod.zip"), res.Deployment.ZipPath);

                using (var zip = ZipFile.OpenRead(res.Deployment.ZipPath!))
                {
                    Assert.Contains(zip.Entries, e => e.FullName.Equals("fomod/info.xml", StringComparison.OrdinalIgnoreCase));
                    Assert.Contains(zip.Entries, e => e.FullName.StartsWith("Data/Strings/", StringComparison.OrdinalIgnoreCase));
                    var fomod = zip.GetEntry("fomod/info.xml")!;
                    using var reader = new StreamReader(fomod.Open());
                    Assert.DoesNotContain("%100", reader.ReadToEnd(), StringComparison.OrdinalIgnoreCase);
                }

                byte[] existingStrings = File.ReadAllBytes(Path.Combine(modOutDir, "Strings", "Skyrim_English.STRINGS"));
                byte[] existingZip = File.ReadAllBytes(res.Deployment.ZipPath!);
                PatchInstaller.Deploy(
                    detected.Profile!, detected.InstallPath, res.Workspace, plugins,
                    new TranslationOptions
                    {
                        InstallMode = InstallMode.ModManager,
                        OutputDirectory = modOutDir,
                        ModName = "VortexMo2Mod",
                        CreateZipArchive = true,
                        PatchTurkishFontGlyphs = false
                    });
                // Önceki çıktı silinmez: yanına _eski_ klasörü olarak taşınır, aynı baytlarla.
                string archivedDir = Directory.GetDirectories(Path.GetDirectoryName(modOutDir)!, Path.GetFileName(modOutDir) + "_eski_*").Single();
                Assert.Equal(existingStrings, File.ReadAllBytes(Path.Combine(archivedDir, "Strings", "Skyrim_English.STRINGS")));
                Assert.Equal(existingZip, File.ReadAllBytes(Path.Combine(archivedDir, Path.GetFileName(res.Deployment.ZipPath!))));

                // Every reported phase stays strictly within [1], [2], or [3]
                Assert.All(phases, p => Assert.True(
                    p.StartsWith("[1]", StringComparison.Ordinal) ||
                    p.StartsWith("[2]", StringComparison.Ordinal) ||
                    p.StartsWith("[3]", StringComparison.Ordinal),
                    $"Unexpected out-of-stage phase: {p}"));
            }
            finally
            {
                if (Directory.Exists(modOutDir)) Directory.Delete(modOutDir, recursive: true);
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void ContentAnalyzer_ZeroUnnecessaryTranslations_SkipsPathsCodeDebugAndGlobals()
        {
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = @"armor\t60\power helmet.bgsm", RecordType = "ARMO:FULL" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "mq_stage_update_01", RecordType = "QUST:NNAM" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "playerRefAlias", RecordType = "QUST:NNAM" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "0x0012F4AB", RecordType = "GMST:DATA" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "[TEST] Unused cell", RecordType = "CELL:FULL" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "$Health (<mag>)", RecordType = "MGEF:DNAM" }, true));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "XII", RecordType = "BOOK:FULL" }, true));

            Assert.Equal(ContentDisposition.Translate,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "Press $Use to open Door", RecordType = "ACTI:ATTX" }, true));
            Assert.Equal(ContentDisposition.Translate,
                ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = "Whiterun Key", RecordType = "KEYM:FULL" }, true));
        }

        [Fact]
        public void TagProtector_ProtectsGlobalVarsAndBBCode()
        {
            string orig = "[b]$PlayerName[/b] deals <mag> shock damage\n$Health remaining";
            var masked = TagProtector.Mask(orig);

            Assert.DoesNotContain("$PlayerName", masked.MaskedText);
            Assert.DoesNotContain("$Health", masked.MaskedText);
            Assert.DoesNotContain("[b]", masked.MaskedText);
            Assert.DoesNotContain("<mag>", masked.MaskedText);

            string translated = masked.MaskedText
                .Replace("deals", "verir")
                .Replace("shock damage", "şok hasarı")
                .Replace("remaining", "kaldı");
            string restored = TagProtector.Restore(translated, masked.Tokens);

            Assert.True(TagProtector.ValidateTagParity(orig, restored));
            Assert.Contains("$PlayerName", restored);
            Assert.Contains("[b]", restored);
            Assert.Contains("$Health", restored);
        }

        [Fact]
        public void TranslationQualityGuard_ZeroBrokenPatches_RejectsCorruptOutputs_And_UnescapesEntities()
        {
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedDefault();

            // 1. Foreign script hallucination
            Assert.Equal(QualityVerdict.NeedsRetranslation,
                TranslationQualityGuard.Evaluate("Open door", "Открыть дверь", glossary, out _));

            // 2. Fake proxy spam URL injection
            Assert.Equal(QualityVerdict.NeedsRetranslation,
                TranslationQualityGuard.Evaluate("Open door", "https://linux.do/t/topic/111737", glossary, out _));

            // 3. Deprecated API message
            Assert.Equal(QualityVerdict.NeedsRetranslation,
                TranslationQualityGuard.Evaluate("Open door", "You're using an older version of DeepL.", glossary, out _));

            // 4. Stutter loop hallucination
            Assert.Equal(QualityVerdict.NeedsRetranslation,
                TranslationQualityGuard.Evaluate("Iron Sword", "kılıç kılıç kılıç kılıç", glossary, out _));

            // 5. Missing multi-digit numeric stat
            Assert.Equal(QualityVerdict.NeedsRetranslation,
                TranslationQualityGuard.Evaluate("Deals 75 points of shock damage to target.", "Hedefe şok hasarı verir.", glossary, out _));

            // 6. Clean HTML entity unescape repair
            var vHtml = TranslationQualityGuard.Evaluate("Note: \"Iron Sword\"", "Not: &quot;Demir Kılıç&quot;", glossary, out string repaired);
            Assert.Equal(QualityVerdict.FixedInPlace, vHtml);
            Assert.Equal("Not: \"Demir Kılıç\"", repaired);
        }

        [Fact]
        public void FalloutGlossary_And_ContextualDisambiguation_WorkCleanly()
        {
            var foGlossary = new TurkishGlossary();
            Assert.True(foGlossary.LoadEmbeddedForFamily(GameFamily.Fallout4) > 50);

            Assert.True(foGlossary.TryExactMatch("Brotherhood of Steel", out string bos));
            Assert.Equal("Çelik Kardeşliği", bos);
            Assert.True(foGlossary.TryExactMatch("Caps", out string caps));
            Assert.Equal("Kapak", caps);

            var t60 = new TranslatableEntry { OriginalText = "T-60 Left Arm", RecordType = "ARMO:FULL" };
            Assert.True(SmartSkyrimPhraseEngine.TryTranslate(t60, foGlossary, GameFamily.Fallout4, out string t60Tr));
            Assert.Equal("T-60 Sol Kol", t60Tr);

            var plan = new TranslatableEntry { OriginalText = "Plan: Fusion Core", RecordType = "BOOK:FULL" };
            Assert.True(SmartSkyrimPhraseEngine.TryTranslate(plan, foGlossary, GameFamily.Fallout76, out string planTr));
            Assert.Equal("Plan: Füzyon Çekirdeği", planTr);

            var contChest = new TranslatableEntry { OriginalText = "Chest", RecordType = "CONT:FULL" };
            var armoChest = new TranslatableEntry { OriginalText = "Chest", RecordType = "ARMO:FULL" };
            Assert.True(foGlossary.TryContextualMatch(contChest, GameFamily.Fallout4, out string trCont));
            Assert.True(foGlossary.TryContextualMatch(armoChest, GameFamily.Fallout4, out string trArmo));
            Assert.Equal("Sandık", trCont);
            Assert.Equal("Göğüs", trArmo);

            var skyGlossary = new TurkishGlossary();
            skyGlossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
            Assert.True(SmartSkyrimPhraseEngine.TryTranslate("Whiterun Key", skyGlossary, out string keyTr));
            Assert.Equal("Akçay Anahtarı", keyTr);
        }

        [Fact]
        public async Task TranslationPipeline_CrossEngineRepair_HealsCorruptedBatchAutomatically()
        {
            string root = Path.Combine(Path.GetTempPath(), $"HealTest_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOutDir = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(modOutDir);

            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                var utf8 = new UTF8Encoding(false);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildSyntheticEsp(localized: true, compressRecord: false));
                byte[] stringsBin = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Deals 50 points of frost damage" },
                    new StringsEntry { Id = 2, Text = "Open the ancient door" }
                }, StringsFileKind.Strings, utf8);
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", stringsBin));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();

                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                var flaky = new FlakyFirstAttemptTranslator();
                var pipeline = new TranslationPipeline(glossary, cache, flaky);

                var result = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins, new TranslationOptions
                {
                    InstallMode = InstallMode.ModExport,
                    OutputDirectory = modOutDir,
                    ModName = "SelfHealMod",
                    PatchTurkishFontGlyphs = false
                });

                Assert.True(result.Audit.IsZeroErrorComplete);
                Assert.True(flaky.CallCount >= 2);
                Assert.Equal("50 puan buz hasarı verir", result.Workspace.Entries.First(e => e.StringId == 1u).TranslatedText);
                Assert.Equal("Kadim kapıyı aç", result.Workspace.Entries.First(e => e.StringId == 2u).TranslatedText);
                // Repaired clean output must also be persisted to cache!
                var cached = cache.LoadAllForLanguage(TranslationContextProfile.CacheScope(new TranslationOptions { TargetGameFamily = GameFamily.Skyrim }));
                Assert.Equal("50 puan buz hasarı verir", cached["Deals 50 points of frost damage"]);
            }
            finally
            {
                if (Directory.Exists(modOutDir)) Directory.Delete(modOutDir, recursive: true);
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public async Task TranslationPipeline_UnresolvedLinesAreRetriedOnlyOnceThenKeptOriginal()
        {
            string root = Path.Combine(Path.GetTempPath(), $"BoundedRepair_{Guid.NewGuid():N}");
            string dataDir = Path.Combine(root, "Data");
            string modOutDir = Path.Combine(Path.GetTempPath(), Path.GetFileName(root) + "_ModOut");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(modOutDir);
            try
            {
                File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim.esm"), BuildSyntheticEsp(localized: true, compressRecord: false));
                byte[] strings = StringsFileCodec.Write(new[]
                {
                    new StringsEntry { Id = 1, Text = "Open the ancient iron door" }
                }, StringsFileKind.Strings, new UTF8Encoding(false));
                File.WriteAllBytes(Path.Combine(dataDir, "Skyrim - Misc.bsa"),
                    BuildSyntheticBsaV105("Strings", "Skyrim_English.STRINGS", strings));

                var detected = GameDetector.DetectFromManualFolder(root, GameType.SkyrimSE);
                var plugins = PluginScanner.ScanPlugins(detected.Profile!, detected.InstallPath);
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedDefault();
                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                var translator = new AlwaysSuspiciousTranslator();
                var phases = new List<TranslationProgressReport>();
                var pipeline = new TranslationPipeline(glossary, cache, translator);

                var result = await pipeline.RunAsync(detected.Profile!, detected.InstallPath, plugins,
                    new TranslationOptions
                    {
                        InstallMode = InstallMode.ModExport,
                        OutputDirectory = modOutDir,
                        ModName = "BoundedRepair",
                        PatchTurkishFontGlyphs = false
                    }, new SyncProgress(phases.Add));

                Assert.Equal(2, translator.BatchCallCount); // first pass + exactly one bounded repair pass
                // Çözülemeyen satırlar orijinal metniyle korunur ve günlüğe yazılır; hata olarak gösterilmez.
                Assert.True(result.Audit.KeptOriginalCount > 0);
                Assert.Equal(0, result.Audit.UntranslatedRemaining);
                Assert.All(result.Workspace.Entries.Where(e => result.Audit.KeptOriginalKeys.Contains(e.UniqueKey)),
                    e => Assert.Equal(e.OriginalText, e.TranslatedText));
                Assert.Contains(phases, p => p.Phase.Contains("Orijinal Bırakılan", StringComparison.Ordinal));
            }
            finally
            {
                if (Directory.Exists(modOutDir)) Directory.Delete(modOutDir, recursive: true);
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void HealthProfilesDistinguishLocalSaveFormatsAndFallout76ServerSaves()
        {
            Assert.Equal(".ess", GameHealthService.GetCapabilities(GameType.SkyrimSE).SaveExtension);
            Assert.Equal(".fos", GameHealthService.GetCapabilities(GameType.Fallout3).SaveExtension);
            Assert.Equal(".fos", GameHealthService.GetCapabilities(GameType.FalloutNV).SaveExtension);
            Assert.Equal(".fos", GameHealthService.GetCapabilities(GameType.Fallout4).SaveExtension);
            Assert.True(GameHealthService.GetCapabilities(GameType.Fallout76).HasServerOwnedSaves);
            Assert.Null(SaveSafetyService.GetSaveDirectory(GameType.Fallout76, Path.GetTempPath()));
        }

        [Theory]
        [InlineData(".bsa", "BSA\0", true)]
        [InlineData(".ba2", "BTDX", true)]
        [InlineData(".bsa", "BTDX", false)]
        [InlineData(".ba2", "BSA\0", false)]
        public void HealthArchiveHeaderCheckUsesGameArchiveSignature(string extension, string signature, bool expected)
        {
            Assert.Equal(expected, GameHealthService.HasExpectedArchiveSignature(Encoding.ASCII.GetBytes(signature), extension));
        }

        [Fact]
        public void DeepHealthScanFindsMissingPluginMasterReadOnly()
        {
            string root = Path.Combine(Path.GetTempPath(), $"HealthMaster_{Guid.NewGuid():N}");
            string data = Path.Combine(root, "Data");
            Directory.CreateDirectory(data);
            File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), new byte[] { 1 });
            string mod = Path.Combine(data, "Broken.esp");
            byte[] modBytes = BuildSyntheticEsp(localized: true, compressRecord: false, includeMaster: true);
            File.WriteAllBytes(mod, modBytes);
            try
            {
                var report = GameHealthService.Analyze(GameCatalog.SkyrimSE, root, deep: true);
                Assert.Contains(report.Findings, f => f.Area == "Missing master" && f.Message.Contains("Skyrim.esm", StringComparison.OrdinalIgnoreCase));
                Assert.Equal(modBytes, File.ReadAllBytes(mod));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public void HealthScanFlagsTruncatedArchiveHeaderWithoutChangingArchive()
        {
            string root = Path.Combine(Path.GetTempPath(), $"HealthArchive_{Guid.NewGuid():N}");
            string data = Path.Combine(root, "Data");
            Directory.CreateDirectory(data);
            File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(data, "Skyrim.esm"), BuildSyntheticEsp(localized: true, compressRecord: false));
            string archive = Path.Combine(data, "broken.bsa");
            byte[] bytes = { 1, 2, 3, 4, 5 };
            File.WriteAllBytes(archive, bytes);
            try
            {
                var report = GameHealthService.Analyze(GameCatalog.SkyrimSE, root, deep: false);
                Assert.Contains(report.Findings, f => f.Area == "Archive signature" && f.Path == archive);
                Assert.Equal(bytes, File.ReadAllBytes(archive));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public void SaveBackupAndRecoveryCopyNeverModifyOriginalAndRemainGameScoped()
        {
            string root = Path.Combine(Path.GetTempPath(), $"SaveSafety_{Guid.NewGuid():N}");
            string docs = Path.Combine(root, "Documents");
            string game = Path.Combine(root, "Game");
            string appData = Path.Combine(root, "AppData");
            string saves = Path.Combine(docs, "My Games", "Skyrim Special Edition", "Saves");
            Directory.CreateDirectory(saves);
            Directory.CreateDirectory(game);
            byte[] original = Encoding.UTF8.GetBytes("fixture-save-bytes");
            string save = Path.Combine(saves, "slot1.ess");
            File.WriteAllBytes(save, original);
            try
            {
                var backup = SaveSafetyService.CreateBackup(GameType.SkyrimSE, game, appData, docs);
                string recoveryRoot = Path.Combine(root, "Recovered");
                string restored = SaveSafetyService.RestoreToSeparateFolder(GameType.SkyrimSE, game, appData, backup.BackupId, recoveryRoot);
                Assert.Equal(original, File.ReadAllBytes(save));
                Assert.Equal(original, File.ReadAllBytes(Path.Combine(restored, "slot1.ess")));
                Assert.NotEqual(Path.GetFullPath(saves), Path.GetFullPath(restored));
                Assert.Throws<FileNotFoundException>(() => SaveSafetyService.RestoreToSeparateFolder(GameType.Fallout4, game, appData, backup.BackupId, Path.Combine(root, "WrongGame")));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public void EmptySaveIsFlaggedAndCorruptedBackupCannotBeRecovered()
        {
            string root = Path.Combine(Path.GetTempPath(), $"SaveCorrupt_{Guid.NewGuid():N}");
            string docs = Path.Combine(root, "Documents");
            string game = Path.Combine(root, "Game");
            string appData = Path.Combine(root, "AppData");
            string saves = Path.Combine(docs, "My Games", "Fallout4", "Saves");
            Directory.CreateDirectory(saves);
            Directory.CreateDirectory(game);
            string save = Path.Combine(saves, "slot.fos");
            File.WriteAllBytes(save, Array.Empty<byte>());
            try
            {
                var report = SaveSafetyService.Analyze(GameType.Fallout4, game, docs);
                Assert.Contains(report.Files, f => f.FileName == "slot.fos" && f.Assessment.StartsWith("Boş dosya", StringComparison.Ordinal));
                File.WriteAllBytes(save, Encoding.UTF8.GetBytes("valid-fixture"));
                var backup = SaveSafetyService.CreateBackup(GameType.Fallout4, game, appData, docs);
                string backupFile = Path.Combine(GameDataIsolation.GetScopeRoot(GameType.Fallout4, game, appData), "SaveBackups", backup.BackupId, "slot.fos");
                File.WriteAllBytes(backupFile, Encoding.UTF8.GetBytes("tampered"));
                Assert.Throws<InvalidDataException>(() => SaveSafetyService.RestoreToSeparateFolder(GameType.Fallout4, game, appData, backup.BackupId, Path.Combine(root, "Recovered")));
                Assert.Equal(Encoding.UTF8.GetBytes("valid-fixture"), File.ReadAllBytes(save));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public async Task Fallout76TranslationIsBlockedBeforeAnyNetworkRequest()
        {
            string root = Path.Combine(Path.GetTempPath(), $"F76Safety_{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            try
            {
                using var cache = new TranslationCacheDb(Path.Combine(root, "cache.db"));
                using var translator = new KeylessOnlineTranslator();
                var pipeline = new TranslationPipeline(new TurkishGlossary(), cache, translator);
                await Assert.ThrowsAsync<NotSupportedException>(() => pipeline.RunAsync(
                    GameCatalog.Fallout76, root, Array.Empty<DiscoveredPlugin>(), new TranslationOptions()));
                Assert.Throws<NotSupportedException>(() => PatchInstaller.Deploy(
                    GameCatalog.Fallout76, root, new ExtractionWorkspace(), Array.Empty<DiscoveredPlugin>(), new TranslationOptions()));
                Assert.Throws<NotSupportedException>(() => BackupManager.RestoreBackup(new BackupManifest { GameType = GameType.Fallout76.ToString(), GameInstallPath = root }));
                Assert.False(GameCatalog.Fallout76.IsFullTranslationSupported);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public void InventoryComparisonRejectsDifferentGameIdentity()
        {
            var a = new IntegritySnapshot { GameType = GameType.SkyrimSE.ToString(), InstallPath = @"C:\Games\One" };
            var b = new IntegritySnapshot { GameType = GameType.Fallout4.ToString(), InstallPath = @"C:\Games\One" };
            Assert.Contains("farklı oyunlara", GameHealthService.CompareInventories(a, b).Single().Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void DeepInventoryHonorsCancellationBeforeReadingFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), $"HealthCancel_{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            try { Assert.Throws<OperationCanceledException>(() => GameHealthService.CreateInventory(GameType.SkyrimSE, root, cancellationToken: cancellation.Token)); }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public void HealthReportsAreStoredInSeparateGameScopes()
        {
            string root = Path.Combine(Path.GetTempPath(), $"HealthReportScopes_{Guid.NewGuid():N}");
            string game = Path.Combine(root, "Game");
            Directory.CreateDirectory(game);
            try
            {
                var skyrim = new GameHealthReport { GameType = GameType.SkyrimSE.ToString(), InstallPath = game, CreatedUtc = DateTime.UtcNow };
                var fallout = new GameHealthReport { GameType = GameType.Fallout4.ToString(), InstallPath = game, CreatedUtc = skyrim.CreatedUtc };
                string first = GameHealthService.SaveReport(skyrim, root);
                string second = GameHealthService.SaveReport(fallout, root);
                Assert.NotEqual(first, second);
                Assert.True(File.Exists(first));
                Assert.True(File.Exists(second));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        }

        [Fact]
        [Trait("Category", "Performance")]
        public async Task SimulatedSkyrimScale_SeparatesColdTranslationFromWarmCacheAndAudit()
        {
            const int total = 99048;
            const int cached = 97809;
            int fresh = total - cached;
            string root = Path.Combine(Path.GetTempPath(), $"ScaleBenchmark_{Guid.NewGuid():N}");
            Directory.CreateDirectory(root);
            long ramBefore = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64;
            var source = Enumerable.Range(0, total)
                .Select(i => $"The sealed vault gate displays {i:D6}")
                .ToArray();
            var entries = new TranslatableEntry[total];
            var cacheSeed = Enumerable.Range(0, cached)
                .Select(i => (source[i], $"Mühürlü kasa kapısı {i:D6}", "benchmark"))
                .ToArray();
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);

            try
            {
                using var cacheDb = new TranslationCacheDb(Path.Combine(root, "scale.db"));
                var seedWatch = System.Diagnostics.Stopwatch.StartNew();
                cacheDb.UpsertBatch(cacheSeed);
                seedWatch.Stop();

                var coldLookupWatch = System.Diagnostics.Stopwatch.StartNew();
                var coldCache = cacheDb.LoadForSources(source);
                coldLookupWatch.Stop();
                Assert.Equal(cached, coldCache.Count);

                int cacheQualityErrors = 0;
                var analysisWatch = System.Diagnostics.Stopwatch.StartNew();
                Parallel.For(0, total, i =>
                {
                    var entry = new TranslatableEntry { OriginalText = source[i] };
                    if (coldCache.TryGetValue(source[i], out string? translated))
                    {
                        var verdict = TranslationQualityGuard.Evaluate(source[i], translated, glossary, GameFamily.Skyrim, out string cleaned);
                        if (verdict == QualityVerdict.NeedsRetranslation)
                            Interlocked.Increment(ref cacheQualityErrors);
                        else
                        {
                            entry.TranslatedText = cleaned;
                            entry.Status = TranslationEntryStatus.Cached;
                            entry.QualityValidated = true;
                        }
                    }
                    entries[i] = entry;
                });
                analysisWatch.Stop();
                Assert.Equal(0, cacheQualityErrors);

                var batches = Enumerable.Range(cached, fresh).Chunk(40).ToArray();
                var coldTranslationWatch = System.Diagnostics.Stopwatch.StartNew();
                await TranslationPipeline.RunBoundedBatchesAsync(batches, 8, async (batch, ct) =>
                {
                    await Task.Delay(4, ct); // offline simulated network batch latency
                    foreach (int i in batch)
                    {
                        entries[i].TranslatedText = $"Mühürlü kasa kapısı {i:D6}";
                        entries[i].Status = TranslationEntryStatus.Translated;
                    }
                }, CancellationToken.None);
                coldTranslationWatch.Stop();

                var firstAuditWatch = System.Diagnostics.Stopwatch.StartNew();
                var coldAudit = TranslationAuditor.AuditAll(entries, glossary, GameFamily.Skyrim);
                firstAuditWatch.Stop();
                Assert.True(coldAudit.IsZeroErrorComplete);
                Assert.Equal(total, coldAudit.VerifiedZeroError);

                cacheDb.UpsertBatch(Enumerable.Range(cached, fresh)
                    .Select(i => (source[i], entries[i].TranslatedText, "benchmark")));
                var warmLookupWatch = System.Diagnostics.Stopwatch.StartNew();
                var warmCache = cacheDb.LoadForSources(source);
                warmLookupWatch.Stop();
                        Assert.Equal(total, warmCache.Count);

                foreach (var entry in entries)
                {
                    entry.TranslatedText = warmCache[entry.OriginalText];
                    entry.Status = TranslationEntryStatus.Cached;
                    entry.QualityValidated = true; // pre-analysis already checked this exact cache value
                }
                var warmAuditWatch = System.Diagnostics.Stopwatch.StartNew();
                var warmAudit = TranslationAuditor.AuditAll(entries, glossary, GameFamily.Skyrim);
                warmAuditWatch.Stop();
                Assert.True(warmAudit.IsZeroErrorComplete);

                long ramAfter = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64;
                double measuredWorkSeconds = coldLookupWatch.Elapsed.TotalSeconds + analysisWatch.Elapsed.TotalSeconds +
                    coldTranslationWatch.Elapsed.TotalSeconds + firstAuditWatch.Elapsed.TotalSeconds;
                _output.WriteLine($"sample_rows={total}/99048; cache={cached}; fresh={fresh}; measured_cold_work={measuredWorkSeconds:0.000}s; projected_99048_rows={measuredWorkSeconds * (99048d / total):0.0}s; sqlite_seed={seedWatch.Elapsed.TotalSeconds:0.000}s; cold_cache_lookup={coldLookupWatch.Elapsed.TotalSeconds:0.000}s; analysis+cache_quality={analysisWatch.Elapsed.TotalSeconds:0.000}s; simulated_first_translation={coldTranslationWatch.Elapsed.TotalSeconds:0.000}s; first_quality_audit={firstAuditWatch.Elapsed.TotalSeconds:0.000}s; warm_cache_lookup={warmLookupWatch.Elapsed.TotalSeconds:0.000}s; warm_validated_audit={warmAuditWatch.Elapsed.TotalSeconds:0.000}s; working_set_delta={(ramAfter - ramBefore) / 1024d / 1024d:0.0}MB");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        private sealed class AlwaysSuspiciousTranslator : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
            public int BatchCallCount { get; private set; }
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string text, CancellationToken ct = default) => Task.FromResult(text);
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
            {
                BatchCallCount++;
                return Task.FromResult(texts.ToList());
            }
        }

        private sealed class FlakyFirstAttemptTranslator : IOnlineTranslator
        {
            public int CallCount { get; private set; }
            public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string englishText, CancellationToken ct = default)
            {
                CallCount++;
                return Task.FromResult(englishText.Contains("50") ? "50 puan buz hasarı verir" : "Kadim kapıyı aç");
            }
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default)
            {
                CallCount++;
                var res = new List<string>(englishTexts.Count);
                foreach (var t in englishTexts)
                {
                    if (CallCount == 1)
                    {
                        // Pass 1 returns corrupted foreign script & missing stat number!
                        res.Add(t.Contains("50") ? "буз хасары верир" : "Открыть дверь");
                    }
                    else
                    {
                        res.Add(t.Contains("50") ? "50 puan buz hasarı verir" : "Kadim kapıyı aç");
                    }
                }
                return Task.FromResult(res);
            }
        }

        private sealed class SyncProgress : IProgress<TranslationProgressReport>
        {
            private readonly Action<TranslationProgressReport> _cb;
            public SyncProgress(Action<TranslationProgressReport> cb) => _cb = cb;
            public void Report(TranslationProgressReport value) => _cb(value);
        }

        private sealed class FakeTranslator : IOnlineTranslator
        {
            private readonly bool _isOnline;
            public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
            public FakeTranslator(bool isOnline) => _isOnline = isOnline;
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(_isOnline);

            public Task<string> TranslateAsync(string englishText, CancellationToken ct = default)
            {
                string tr = englishText
                    .Replace("Enter", "Gir")
                    .Replace("house", "ev")
                    .Replace("Iron Sword", "Demir Kılıç")
                    .Replace("Legend of Skyrim", "Skyrim Efsanesi");
                if (tr == englishText) tr = "Türkçe " + englishText;
                return Task.FromResult(tr);
            }

            public async Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default)
            {
                var list = new List<string>(englishTexts.Count);
                foreach (var t in englishTexts)
                    list.Add(await TranslateAsync(t, ct));
                return list;
            }
        }

        private static byte[] BuildSyntheticEsp(bool localized, bool compressRecord, bool includeMaster = false)
        {
            using var ms = new MemoryStream();
            byte[] headerPayload = Array.Empty<byte>();
            uint headerFlags = localized ? 0x00000080u : 0u;
            if (includeMaster)
            {
                byte[] hedr = new byte[12];
                Buffer.BlockCopy(BitConverter.GetBytes(1.7f), 0, hedr, 0, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(2u), 0, hedr, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(0x800u), 0, hedr, 8, 4);
                headerPayload = BuildSubrecords(
                    ("HEDR", hedr),
                    ("MAST", Encoding.UTF8.GetBytes("Skyrim.esm\0")),
                    ("DATA", new byte[8]));
                headerFlags |= 0x00000001u;
            }
            WriteRecord(ms, "TES4", headerFlags, 0u, headerPayload);

            if (!localized)
            {
                using var grupPayload = new MemoryStream();

                // WEAP record with EDID + FULL + binary DNAM (4 bytes)
                byte[] weapSub = BuildSubrecords(
                    ("EDID", Encoding.UTF8.GetBytes("IronSword01\0")),
                    ("FULL", Encoding.UTF8.GetBytes("Iron Sword\0")),
                    ("DNAM", new byte[] { 0x01, 0x02, 0x03, 0x04 })
                );
                if (compressRecord)
                    weapSub = ZlibCompressWithSize(weapSub);
                WriteRecord(grupPayload, "WEAP", compressRecord ? 0x00040000u : 0u, 0x00012345u, weapSub);

                // BOOK record with EDID + DESC
                byte[] bookSub = BuildSubrecords(
                    ("EDID", Encoding.UTF8.GetBytes("BookSkyrim01\0")),
                    ("DESC", Encoding.UTF8.GetBytes("Legend of Skyrim\0"))
                );
                WriteRecord(grupPayload, "BOOK", 0u, 0x00012346u, bookSub);

                byte[] gpBytes = grupPayload.ToArray();
                ms.Write(Encoding.ASCII.GetBytes("GRUP"), 0, 4);
                ms.Write(BitConverter.GetBytes((uint)(24 + gpBytes.Length)), 0, 4);
                ms.Write(Encoding.ASCII.GetBytes("WEAP"), 0, 4);
                ms.Write(new byte[12], 0, 12);
                ms.Write(gpBytes, 0, gpBytes.Length);
            }

            return ms.ToArray();
        }

        private static byte[] BuildSubrecords(params (string Type, byte[] Data)[] subs)
        {
            using var ms = new MemoryStream();
            foreach (var (t, d) in subs)
            {
                ms.Write(Encoding.ASCII.GetBytes(t), 0, 4);
                ms.Write(BitConverter.GetBytes((ushort)d.Length), 0, 2);
                ms.Write(d, 0, d.Length);
            }
            return ms.ToArray();
        }

        private static byte[] ZlibCompressWithSize(byte[] raw)
        {
            using var ms = new MemoryStream();
            ms.Write(BitConverter.GetBytes((uint)raw.Length), 0, 4);
            using (var zlib = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }

        private static void WriteRecord(Stream s, string type, uint flags, uint formId, byte[] payload)
        {
            s.Write(Encoding.ASCII.GetBytes(type), 0, 4);
            s.Write(BitConverter.GetBytes((uint)payload.Length), 0, 4);
            s.Write(BitConverter.GetBytes(flags), 0, 4);
            s.Write(BitConverter.GetBytes(formId), 0, 4);
            s.Write(new byte[8], 0, 8);
            s.Write(payload, 0, payload.Length);
        }

        internal static byte[] BuildSyntheticBsaV105(string folder, string fileName, byte[] fileData)
        {
            byte[] folderBytes = Encoding.Latin1.GetBytes(folder + "\0");
            byte[] fileNameBytes = Encoding.Latin1.GetBytes(fileName + "\0");

            // Compress with LZ4 Frame
            byte[] lz4Payload;
            using (var cms = new MemoryStream())
            {
                using (var lz4 = LZ4Stream.Encode(cms, leaveOpen: true))
                {
                    lz4.Write(fileData, 0, fileData.Length);
                }
                lz4Payload = cms.ToArray();
            }

            using var dataBlock = new MemoryStream();
            dataBlock.Write(BitConverter.GetBytes((uint)fileData.Length), 0, 4);
            dataBlock.Write(lz4Payload, 0, lz4Payload.Length);
            byte[] packedEntry = dataBlock.ToArray();

            uint headerSize = 36;
            uint folderRecordSize = 24;
            uint folderBlockSize = (uint)(1 + folderBytes.Length + 16);
            uint fileDataOffset = headerSize + folderRecordSize + folderBlockSize + (uint)fileNameBytes.Length;

            using var ms = new MemoryStream();
            ms.Write(Encoding.ASCII.GetBytes("BSA\0"), 0, 4);
            ms.Write(BitConverter.GetBytes(105u), 0, 4); // version 105
            ms.Write(BitConverter.GetBytes(headerSize), 0, 4); // offset
            ms.Write(BitConverter.GetBytes(0x0007u), 0, 4); // dirNames | fileNames | compressed
            ms.Write(BitConverter.GetBytes(1u), 0, 4); // folderCount
            ms.Write(BitConverter.GetBytes(1u), 0, 4); // fileCount
            ms.Write(BitConverter.GetBytes((uint)folderBytes.Length), 0, 4);
            ms.Write(BitConverter.GetBytes((uint)fileNameBytes.Length), 0, 4);
            ms.Write(BitConverter.GetBytes(0u), 0, 4); // fileFlags

            // Folder record (v105: 24 bytes)
            ms.Write(BitConverter.GetBytes(1ul), 0, 8);
            ms.Write(BitConverter.GetBytes(1u), 0, 4);
            ms.Write(BitConverter.GetBytes(0u), 0, 4);
            ms.Write(BitConverter.GetBytes((ulong)(headerSize + folderRecordSize + fileNameBytes.Length)), 0, 8);

            // Folder name + file record
            ms.WriteByte((byte)folderBytes.Length);
            ms.Write(folderBytes, 0, folderBytes.Length);
            ms.Write(BitConverter.GetBytes(2ul), 0, 8);
            ms.Write(BitConverter.GetBytes((uint)packedEntry.Length), 0, 4);
            ms.Write(BitConverter.GetBytes(fileDataOffset), 0, 4);

            // File name table
            ms.Write(fileNameBytes, 0, fileNameBytes.Length);

            // File payload
            ms.Write(packedEntry, 0, packedEntry.Length);
            return ms.ToArray();
        }

        private static byte[] BuildSyntheticSwfWithDefineFont3(string letters = "GISgisÇç")
        {
            // Base glyphs: 'G', 'I', 'S', 'g', 'i', 's', 'Ç', 'ç'
            ushort[] baseCodes = letters.Select(c => (ushort)c).ToArray();
            byte[] boxShape = BuildBoxShapeBytes(100, -700, 600, 0);
            byte[] twoContourShape = BuildTwoContourShapeBytes();

            using var tagPayload = new MemoryStream();
            tagPayload.Write(BitConverter.GetBytes((ushort)1), 0, 2); // FontID = 1
            tagPayload.WriteByte(0x84); // HasLayout (0x80) | WideCodes (0x04)
            tagPayload.WriteByte(1);    // LanguageCode
            byte[] name = Encoding.UTF8.GetBytes("Futura Condensed");
            tagPayload.WriteByte((byte)name.Length);
            tagPayload.Write(name, 0, name.Length);
            tagPayload.Write(BitConverter.GetBytes((ushort)baseCodes.Length), 0, 2);

            var shapeList = new List<byte[]>();
            foreach (ushort c in baseCodes)
            {
                shapeList.Add((c == 'i' || c == 'ç' || c == 'Ç') ? twoContourShape : boxShape);
            }

            ushort runningOffset = (ushort)((baseCodes.Length + 1) * 2);
            foreach (var s in shapeList)
            {
                tagPayload.Write(BitConverter.GetBytes(runningOffset), 0, 2);
                runningOffset += (ushort)s.Length;
            }
            tagPayload.Write(BitConverter.GetBytes(runningOffset), 0, 2); // CodeTableOffset

            foreach (var s in shapeList) tagPayload.Write(s, 0, s.Length);
            foreach (var c in baseCodes) tagPayload.Write(BitConverter.GetBytes(c), 0, 2);

            // Layout
            tagPayload.Write(BitConverter.GetBytes((short)800), 0, 2); // Ascent
            tagPayload.Write(BitConverter.GetBytes((short)200), 0, 2); // Descent
            tagPayload.Write(BitConverter.GetBytes((short)100), 0, 2); // Leading
            for (int i = 0; i < baseCodes.Length; i++)
                tagPayload.Write(BitConverter.GetBytes((short)650), 0, 2);

            // Bounds rects (all 8 glyphs) - 0-bit empty RECT (5 zero bits padded to 1 byte = 0x00)
            for (int i = 0; i < baseCodes.Length; i++)
            {
                tagPayload.WriteByte(0x00);
            }
            tagPayload.Write(BitConverter.GetBytes((ushort)0), 0, 2); // kerning count

            byte[] fontPayload = tagPayload.ToArray();

            using var body = new MemoryStream();
            body.WriteByte(0x00); // frameSize minimal 5-bit zero RECT padded to 1 byte
            body.Write(BitConverter.GetBytes((ushort)0x1800), 0, 2); // 24 fps
            body.Write(BitConverter.GetBytes((ushort)1), 0, 2); // 1 frame

            // DefineFont3 tag (75)
            ushort hdr = (ushort)((75 << 6) | 0x3F);
            body.Write(BitConverter.GetBytes(hdr), 0, 2);
            body.Write(BitConverter.GetBytes(fontPayload.Length), 0, 4);
            body.Write(fontPayload, 0, fontPayload.Length);

            // End tag (0)
            body.Write(BitConverter.GetBytes((ushort)0), 0, 2);

            byte[] bodyBytes = body.ToArray();
            using var swf = new MemoryStream();
            swf.Write(Encoding.ASCII.GetBytes("FWS"), 0, 3);
            swf.WriteByte(10);
            swf.Write(BitConverter.GetBytes((uint)(8 + bodyBytes.Length)), 0, 4);
            swf.Write(bodyBytes, 0, bodyBytes.Length);
            return swf.ToArray();
        }

        private static byte[] BuildBoxShapeBytes(int x1, int y1, int x2, int y2) =>
            SwfShapeCodec.EncodeContours(new List<SwfContour>
            {
                SwfContour.FromPolygon(new[] { (x1, y1), (x2, y1), (x2, y2), (x1, y2) })
            });

        private static byte[] BuildTwoContourShapeBytes() =>
            SwfShapeCodec.EncodeContours(new List<SwfContour>
            {
                SwfContour.FromPolygon(new[] { (200, -500), (350, -500), (350, 0), (200, 0) }),
                SwfContour.FromPolygon(new[] { (200, -700), (350, -700), (350, -580), (200, -580) })
            });
    }

    public sealed class InstalledGameFactAttribute : FactAttribute
    {
        public InstalledGameFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AETHER_SKYRIM_INSTALL")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AETHER_SKYRIM_ORIGINAL_BACKUP")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AETHER_SKYRIM_PATCH_SNAPSHOT")))
            {
                Skip = "Installed-game audit is opt-in and reads external game files only.";
            }
        }
    }
}

