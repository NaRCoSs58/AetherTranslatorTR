using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests;

/// <summary>Hazır paketi oyunun kurulu dosyalarıyla eşler (plan) ya da denetlenmiş klasörü kurar (apply).</summary>
public sealed class LiveModApplyTests
{
    [Theory]
    [InlineData(GameType.SkyrimSE)]
    [InlineData(GameType.Fallout4)]
    public void Run(GameType gameType)
    {
        string? outDir = Environment.GetEnvironmentVariable("AETHER_LIVE_OUT");
        string? mode = Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_APPLY");
        if (string.IsNullOrEmpty(mode) || string.IsNullOrEmpty(outDir)) return;

        var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == gameType && g.Found);
        Assert.NotNull(game);

        var wanted = Json(Path.Combine(outDir, $"mod_kalan_{gameType}.jsonl"))
            .Select(e => (Plugin: e.GetProperty("plugin").GetString()!, En: e.GetProperty("en").GetString()!)).ToList();
        var translated = Json(Path.Combine(outDir, $"mod_cevrilen_{gameType}.jsonl"))
            .Select(e => e.GetProperty("en").GetString()!).ToHashSet(StringComparer.Ordinal);
        var names = wanted.Where(w => translated.Contains(w.En)).Select(w => w.Plugin).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool HasText(string? dir) => !string.IsNullOrEmpty(dir) &&
            new[] { @"Interface\Translations", "MCM", "Scripts", @"F4SE\Plugins", @"SKSE\Plugins" }.Any(s =>
                Directory.Exists(Path.Combine(dir, s)) &&
                Directory.EnumerateFiles(Path.Combine(dir, s), "*", SearchOption.AllDirectories)
                    .Any(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".pex", StringComparison.OrdinalIgnoreCase)));

        var mods = PluginScanner.ScanPlugins(game!.Profile!, game.InstallPath)
            .Where(p => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory))
            .Where(p => names.Contains(p.FileName) || HasText(p.SourceDirectory)).ToList();
        foreach (var m in mods) m.Selected = true;

        bool apply = mode == "apply";
        string folder = Path.Combine(outDir, "hazir_paket", gameType + (apply ? "_onayli" : string.Empty));
        var targets = ModInPlaceWriter.Plan(mods, folder, Path.Combine(game.InstallPath, "Data"));

        if (!apply)
        {
            File.WriteAllText(Path.Combine(outDir, $"mod_plan_{gameType}.json"),
                JsonSerializer.Serialize(targets.Select(t => new
                {
                    output = t.OutputFile, target = t.TargetPath, linked = t.LinkedCopies,
                    plugin = t.IsPlugin, text = t.IsPluginText, json = t.IsMenuJson, create = t.AllowCreate, owner = t.OwnerPlugin,
                })), Encoding.UTF8);
            return;
        }

        string backupRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), BethesdaTrTranslator.Core.AppIdentity.DataFolder, "ModBackups");
        var r = ModInPlaceWriter.Apply(targets, backupRoot, gameType);
        File.WriteAllText(Path.Combine(outDir, $"mod_kurulum_{gameType}.txt"),
            $"hedef={targets.Count} degisen={r.Replaced} yeni={r.Created} atlanan={r.Skipped}\nyedek={r.BackupDirectory}\n" +
            string.Join("\n", r.Messages) + "\n", Encoding.UTF8);
    }

    private static IEnumerable<JsonElement> Json(string path) => File.ReadLines(path, Encoding.UTF8)
        .Where(l => !string.IsNullOrWhiteSpace(l))
        .Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.Clone(); });
}
