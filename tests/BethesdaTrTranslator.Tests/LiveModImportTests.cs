using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>mod_cevrilen_oyun.jsonl satırlarını yedek alarak oyunun çeviri belleğine yazar (yalnız elle).</summary>
    public class LiveModImportTests
    {
        [Theory]
        [InlineData(GameType.SkyrimSE)]
        [InlineData(GameType.Fallout4)]
        public void ImportModTranslations(GameType gameType)
        {
            string? dir = Environment.GetEnvironmentVariable("AETHER_LIVE_OUT");
            if (Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_IMPORT") != "1" || string.IsNullOrEmpty(dir)) return;

            var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == gameType && g.Found);
            Assert.NotNull(game);
            var utf8 = new UTF8Encoding(false);
            var rows = File.ReadLines(Path.Combine(dir, $"mod_cevrilen_{gameType}.jsonl"))
                .Where(l => l.Length > 0)
                .Select(l => JsonDocument.Parse(l).RootElement)
                .Select(e => (En: e.GetProperty("en").GetString()!, Tr: e.GetProperty("tr").GetString()!))
                .ToList();
            string source = Path.Combine(dir, $"ice_aktar_kaynak_{gameType}.jsonl");
            string translated = Path.Combine(dir, $"ice_aktar_tr_{gameType}.jsonl");
            File.WriteAllLines(source, rows.Select((r, i) => JsonSerializer.Serialize(new { i, en = r.En })), utf8);
            File.WriteAllLines(translated, rows.Select((r, i) => JsonSerializer.Serialize(new { i, tr = r.Tr })), utf8);

            var family = GameCatalog.GetFamily(gameType);
            var options = new TranslationOptions { TargetGameFamily = family };
            var neutral = new TranslationOptions { TargetGameFamily = family, CharacterProfile = "Neutral" };
            string db = GameDataIsolation.GetTranslationCachePath(gameType, game.InstallPath);
            if (File.Exists(db))
            {
                foreach (string part in new[] { db, db + "-wal", db + "-shm" }.Where(File.Exists))
                    { var yedek = part.Replace("translation_cache.db", "translation_cache.db.mod-oncesi"); if (!File.Exists(yedek)) File.Copy(part, yedek); }
            }

            using var cache = new TranslationCacheDb(db);
            var result = AiTranslationBridge.ImportToCache(options, cache, source, translated,
                new[] { TranslationContextProfile.CacheScope(neutral) });
            var sources = rows.Select(r => r.En).Distinct().ToList();
            int okMain = cache.LoadForSources(sources, TranslationContextProfile.CacheScope(options)).Count;
            int okMod = cache.LoadForSources(sources, TranslationContextProfile.CacheScope(neutral)).Count;
            File.WriteAllText(Path.Combine(dir, $"ice_aktar_sonuc_{gameType}.txt"),
                $"satir={rows.Count} kaynak={sources.Count} aktarilan={result.Imported} ana={okMain} mod={okMod}\nyedek={db}.mod-oncesi", utf8);
        }
    }
}
