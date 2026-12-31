using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Games;

/// <summary>Mod dosyası başına Türkçe görünen / görünmeyen satır sayısı (tahmin). Ölçüm salt okunurdur.</summary>
public static class ModTurkishShare
{
    public sealed record Count(int Turkish, int Other);

    public static string FilePath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "mod_turkce_orani.json");

    /// <summary>Yazı yoksa null. Kalan satır varken hiçbir zaman 100 dönmez.</summary>
    public static int? Percent(int turkish, int other) => turkish + other == 0 ? null : (int)(turkish * 100L / (turkish + other));

    public static Dictionary<string, Count> Load(GameType game)
    {
        var all = ReadAll();
        return new Dictionary<string, Count>(all.TryGetValue(game.ToString(), out var found) ? found : new(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Kurulu oyunun mod metinlerini okuyup sayar ve kaydeder. Oyun bulunamazsa false.</summary>
    public static bool Measure(GameType gameType)
    {
        var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == gameType && g.Found);
        if (game?.Profile == null) return false;
        var mods = PluginScanner.ScanPlugins(game.Profile, game.InstallPath)
            .Where(p => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory)).ToList();
        foreach (var m in mods) m.Selected = true;
        var ws = PluginScanner.ExtractAllTranslatableText(game.Profile, game.InstallPath, mods, forceUtf8: true);
        var counts = ws.Entries.GroupBy(e => e.PluginFileName, StringComparer.OrdinalIgnoreCase).ToDictionary(
            g => g.Key,
            g => new Count(g.Count(e => TurkishTextHeuristics.LooksTurkish(e.OriginalText)),
                           g.Count(e => e.OriginalText.Count(char.IsLetter) >= 2 && !TurkishTextHeuristics.LooksTurkish(e.OriginalText))),
            StringComparer.OrdinalIgnoreCase);
        var all = ReadAll();
        all[gameType.ToString()] = counts;
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(all), new UTF8Encoding(false));
        return true;
    }

    private static Dictionary<string, Dictionary<string, Count>> ReadAll()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Count>>>(File.ReadAllText(FilePath)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }
}
