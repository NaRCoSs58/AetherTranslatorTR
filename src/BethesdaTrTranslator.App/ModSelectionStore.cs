using BethesdaTrTranslator.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BethesdaTrTranslator.App;

/// <summary>Mod çevirisi seçimi: Otomatik (hepsi) veya Manuel (Mod Kütüphanesi'nde işaretlenenler). Kalıcıdır.</summary>
public static class ModSelectionStore
{
    private sealed class Data { public bool Manual { get; set; } public List<string> Unselected { get; set; } = new(); }

    private static string PathFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "mod_selection.json");
    private static Data _d = Load();

    private static Data Load()
    {
        try { if (File.Exists(PathFile)) return JsonSerializer.Deserialize<Data>(File.ReadAllText(PathFile)) ?? new Data(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new Data();
    }

    private static void Save()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(PathFile)!); File.WriteAllText(PathFile, JsonSerializer.Serialize(_d)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static bool Manual { get => _d.Manual; set { _d.Manual = value; Save(); } }
    // Varsayılan: çevrilebilen her mod işaretli. Kullanıcı işareti kaldırırsa "Unselected" listesine girer.
    public static bool IsSelected(string modDir) => !_d.Unselected.Contains(modDir, StringComparer.OrdinalIgnoreCase);
    public static void SetSelected(string modDir, bool on)
    {
        _d.Unselected.RemoveAll(s => string.Equals(s, modDir, StringComparison.OrdinalIgnoreCase));
        if (!on) _d.Unselected.Add(modDir);
        Save();
    }

    /// <summary>Eklenti dosyası, manuel modda işareti kaldırılmış bir mod klasörünün içinde mi? (Değilse izinli.)</summary>
    public static bool Allows(string pluginPath, string? modDirectory = null)
    {
        if (!_d.Manual) return true;
        return !_d.Unselected.Any(d =>
            string.Equals(d, pluginPath, StringComparison.OrdinalIgnoreCase) ||                       // Data'ya elle kurulmuş mod
            (modDirectory != null && string.Equals(d.TrimEnd('\\'), modDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) || // Vortex: Data kopyası
            pluginPath.StartsWith(d.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }
}
