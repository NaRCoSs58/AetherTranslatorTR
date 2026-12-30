using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests;

/// <summary>Salt okunur canlı tarama (AETHER_RUN_LIVE_TESTS=1, AETHER_LIVE_OUT=klasör): mod başına Türkçe görünmeyen satır sayısı.</summary>
public class LiveModScanTests
{
    private readonly ITestOutputHelper output;
    public LiveModScanTests(ITestOutputHelper output) => this.output = output;

    [Theory]
    [InlineData(GameType.SkyrimSE)]
    [InlineData(GameType.Fallout4)]
    public void ScanMods(GameType gameType)
    {
        string? outDir = Environment.GetEnvironmentVariable("AETHER_LIVE_OUT");
        if (Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_TESTS") != "1" || string.IsNullOrEmpty(outDir)) return;
        var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == gameType && g.Found);
        if (game?.Profile == null) { output.WriteLine($"{gameType}: bulunamadı"); return; }

        var mods = PluginScanner.ScanPlugins(game.Profile, game.InstallPath)
            .Where(p => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory)).ToList();
        foreach (var m in mods) m.Selected = true;
        var ws = PluginScanner.ExtractAllTranslatableText(game.Profile, game.InstallPath, mods, forceUtf8: true);

        static bool HasWords(string s) => s.Count(char.IsLetter) >= 2;
        var rows = ws.Entries.GroupBy(e => e.PluginFileName, StringComparer.OrdinalIgnoreCase).ToDictionary(
            g => g.Key,
            g => (Total: g.Count(), Turkish: g.Count(e => TurkishTextHeuristics.LooksTurkish(e.OriginalText)),
                  Other: g.Count(e => HasWords(e.OriginalText) && !TurkishTextHeuristics.LooksTurkish(e.OriginalText)),
                  Kinds: string.Join(",", g.GroupBy(e => e.SourceKind).Select(k => $"{k.Key}:{k.Count()}"))),
            StringComparer.OrdinalIgnoreCase);
        foreach (var m in mods)
            rows.TryAdd(m.FileName, (0, 0, 0, "yazı yok"));

        var tsv = new StringBuilder("mod\ttoplam\tturkce_gorunen\tturkce_gorunmeyen\tkaynaklar\n");
        foreach (var r in rows.OrderByDescending(r => r.Value.Other))
            tsv.AppendLine($"{r.Key}\t{r.Value.Total}\t{r.Value.Turkish}\t{r.Value.Other}\t{r.Value.Kinds}");

        // Arşiv türü ve sürümü gerçek dosya başlığından (BA2: BTDX+sürüm+tür, BSA: BSA\0+sürüm).
        var versions = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string arch in Directory.GetFiles(Path.Combine(game.InstallPath, "Data"), "*" + game.Profile.ArchiveExtension))
        {
            var head = new byte[12];
            using (var fs = File.OpenRead(arch)) fs.Read(head);
            string magic = Encoding.ASCII.GetString(head, 0, 4).TrimEnd('\0');
            string key = $"{magic} v{BitConverter.ToUInt32(head, 4)}" + (magic == "BTDX" ? " " + Encoding.ASCII.GetString(head, 8, 4) : "");
            versions[key] = versions.GetValueOrDefault(key) + 1;
        }

        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, $"mod_tarama_{gameType}.tsv"), tsv.ToString(), new UTF8Encoding(true));
        string summary = $"{gameType}: mod {mods.Count}, satır {rows.Values.Sum(v => v.Total)}, Türkçe görünen {rows.Values.Sum(v => v.Turkish)}, " +
            $"görünmeyen {rows.Values.Sum(v => v.Other)}, yazısız {rows.Values.Count(v => v.Total == 0)}; arşivler: {string.Join(", ", versions.Select(v => $"{v.Key}={v.Value}"))}";
        File.WriteAllText(Path.Combine(outDir, $"mod_tarama_{gameType}_ozet.txt"), summary, new UTF8Encoding(true));
        output.WriteLine(summary);
    }
}
