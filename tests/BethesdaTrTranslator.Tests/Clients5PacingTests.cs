using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class Clients5PacingTests
    {
        private sealed class ScriptedHandler : HttpMessageHandler
        {
            public int Calls;
            public Func<int, HttpStatusCode> Status = _ => HttpStatusCode.OK;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                int n = Interlocked.Increment(ref Calls);
                var code = Status(n);
                var resp = new HttpResponseMessage(code);
                if (code == HttpStatusCode.OK) resp.Content = new StringContent("[\"Merhaba\"]");
                return Task.FromResult(resp);
            }
        }

        [Fact]
        public async Task FirstThrottleAnswer_StartsRequestSpacing()
        {
            var handler = new ScriptedHandler { Status = n => n <= 2 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK };
            using var http = new HttpClient(handler);
            using var tr = new KeylessOnlineTranslator(http);
            Assert.Equal(0, tr.Clients5PaceMsForTest);

            // Every endpoint answers 429 here, so the call itself fails; only the pacing state matters.
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                tr.TranslateBatchWithModeAsync(new[] { "Hello" }, TranslationEngineMode.GoogleOnly));
            Assert.Equal(250, tr.Clients5PaceMsForTest);   // first throttle answer: start spacing at 250 ms
        }
    }
}
