using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>
    /// Opt-in live benchmark (AETHER_ENGINE_BENCH=1): each keyless engine mode translates the same ~36 Bethesda lines
    /// through the pipeline's own mask → engine → restore path, then the same QC gates the pipeline uses score the output.
    /// Writes a markdown table to AETHER_ENGINE_BENCH_OUT (default: temp).
    /// </summary>
    public sealed class EngineBenchmarkTests
    {
        internal static readonly string[] Corpus =
        {
            "Wait.", "Follow me.", "Steal", "I used to be an adventurer like you, then I took an arrow in the knee.",
            "What do you want?", "Let me guess... someone stole your sweetroll.", "Iron Sword", "Potion of Minor Healing",
            "Leather Armor", "Ebony Bow", "Dragonbone Dagger", "Pip-Boy", "Stimpak", "Combat Rifle",
            "[Activate] Search", "Press [Activate] to open the door.", "You gained %d experience points.",
            "Damage increased by <mag>%.", "Bring <Alias=Item> to <Alias=QuestGiver> in <Alias.Holdname=Hold>.",
            "Talk to <Alias=Jarl>.", "<font face='$HandwrittenFont'>Meet me at the Bannered Mare.</font>",
            "Whiterun", "Jarl Balgruuf the Greater", "Ulfric Stormcloak", "Lydia",
            "The Companions are an ancient order of warriors.",
            "Fus Ro Dah!", "Settlement", "Workshop", "Scrap", "Not enough caps.",
            "Retrieve the Dragonstone from Bleak Falls Barrow.", "Do you get to the Cloud District very often?",
            "Skill increased: One-Handed", "Brotherhood of Steel", "The power armor frame is damaged."
        };

        [Fact]
        public async Task LiveEngineBenchmark()
        {
            if (Environment.GetEnvironmentVariable("AETHER_ENGINE_BENCH") != "1") return;
            var modes = new[] { TranslationEngineMode.GoogleOnly, TranslationEngineMode.BingOnly, TranslationEngineMode.LingvaAndMyMemory, TranslationEngineMode.AutoMultiEngine };
            var sb = new StringBuilder();
            sb.AppendLine("| Mod | Batch süre (ms) | Satır/sn | Hata/boş | Etiket paritesi | IsCacheSafe | Yankı (çevrilmemiş) | Türkçe harf |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            var samples = new StringBuilder();
            foreach (var mode in modes)
            {
                using var t = new KeylessOnlineTranslator();
                var masked = Corpus.Select(c => TagProtector.Mask(c)).ToList();
                var sw = Stopwatch.StartNew();
                List<string>? res = null; int errors = 0;
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                    res = new List<string>();
                    for (int i = 0; i < masked.Count; i += 12)
                        res.AddRange(await t.TranslateBatchWithModeAsync(masked.Skip(i).Take(12).Select(m => m.MaskedText).ToList(), mode, cts.Token));
                }
                catch (Exception ex) { samples.AppendLine($"- {mode}: HATA {ex.GetType().Name}: {ex.Message}"); res = null; }
                sw.Stop();
                int n = Corpus.Length, parity = 0, safe = 0, echo = 0, trChars = 0;
                if (res == null || res.Count != n) errors = n;
                else
                    for (int i = 0; i < n; i++)
                    {
                        string r = TagProtector.Restore(res[i] ?? string.Empty, masked[i].Tokens);
                        if (string.IsNullOrWhiteSpace(r)) { errors++; continue; }
                        if (TagProtector.ValidateTagParity(Corpus[i], r)) parity++;
                        if (TranslationPipeline.IsCacheSafe(Corpus[i], r)) safe++;
                        if (string.Equals(r.Trim(), Corpus[i].Trim(), StringComparison.OrdinalIgnoreCase)) echo++;
                        if (r.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0) trChars++;
                        if (i is 0 or 2 or 3 or 15 or 16 or 18 or 20 or 22 or 31)
                            samples.AppendLine($"- {mode} | `{Corpus[i]}` → `{r}`");
                    }
                double secs = Math.Max(0.001, sw.Elapsed.TotalSeconds);
                sb.AppendLine($"| {mode} | {sw.ElapsedMilliseconds} | {(errors == n ? 0 : n / secs):F1} | {errors}/{n} | {parity}/{n} | {safe}/{n} | {echo}/{n} | {trChars}/{n} |");
                await Task.Delay(1500);
            }
            string outPath = Environment.GetEnvironmentVariable("AETHER_ENGINE_BENCH_OUT") ?? Path.Combine(Path.GetTempPath(), "engine_bench.md");
            File.WriteAllText(outPath, sb + "\n" + samples);
        }
    }
}
