using System.IO;
using System.Text;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class AiBridgeTests
    {
        private static TranslationOptions Opts() => new()
        {
            TargetGameFamily = GameFamily.Fallout4,
            TargetLanguageCode = "tr-TR",
            CharacterProfile = "Neutral"
        };

        [Fact]
        public void ImportToCache_AcceptsValid_RejectsBrokenTags_AndFeedsCache()
        {
            string dir = Path.Combine(Path.GetTempPath(), "aether_aibridge_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string src = Path.Combine(dir, AiTranslationBridge.SourceFileName);
                File.WriteAllLines(src, new[]
                {
                    "{\"i\":1,\"en\":\"The sword is sharp\"}",
                    "{\"i\":2,\"en\":\"Added to leveled lists: <Alias=Weapon>\"}",
                    "{\"i\":3,\"en\":\"Open the door\"}"
                }, new UTF8Encoding(false));

                string tr = Path.Combine(dir, AiTranslationBridge.ResultFileName);
                File.WriteAllLines(tr, new[]
                {
                    "{\"i\":1,\"tr\":\"Kılıç keskindir\"}",
                    "{\"i\":2,\"tr\":\"Seviye listelerine eklendi:\"}",   // etiket <Alias=Weapon> kayıp -> reddedilmeli
                    "{\"i\":3,\"tr\":\"Kapıyı aç\"}"
                }, new UTF8Encoding(false));

                string dbPath = Path.Combine(dir, "cache.db");
                using var cache = new TranslationCacheDb(dbPath);
                var options = Opts();

                var result = AiTranslationBridge.ImportToCache(options, cache, src, tr);

                Assert.Equal(2, result.Imported);
                Assert.Equal(1, result.SkippedInvalid);

                var hit = cache.LoadForSources(
                    new[] { "The sword is sharp", "Open the door", "Added to leveled lists: <Alias=Weapon>" },
                    TranslationContextProfile.CacheScope(options));
                Assert.Equal("Kılıç keskindir", hit["The sword is sharp"]);
                Assert.Equal("Kapıyı aç", hit["Open the door"]);
                Assert.False(hit.ContainsKey("Added to leveled lists: <Alias=Weapon>"));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Fact]
        public void ImportToCache_ReadsTabDelimitedFallback()
        {
            string dir = Path.Combine(Path.GetTempPath(), "aether_aibridge_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string src = Path.Combine(dir, AiTranslationBridge.SourceFileName);
                File.WriteAllLines(src, new[] { "{\"i\":1,\"en\":\"Hello there\"}" }, new UTF8Encoding(false));
                string tr = Path.Combine(dir, AiTranslationBridge.ResultFileName);
                File.WriteAllLines(tr, new[] { "1\tMerhaba" }, new UTF8Encoding(false));

                using var cache = new TranslationCacheDb(Path.Combine(dir, "cache.db"));
                var options = Opts();
                var result = AiTranslationBridge.ImportToCache(options, cache, src, tr);
                Assert.Equal(1, result.Imported);
                var hit = cache.LoadForSources(new[] { "Hello there" }, TranslationContextProfile.CacheScope(options));
                Assert.Equal("Merhaba", hit["Hello there"]);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }
}
