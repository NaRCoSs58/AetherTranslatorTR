using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>Kaldırılmış ama geri getirilebilir mod. Kartı "Kaldırıldı" olarak kütüphanede kalır.</summary>
    public sealed record RemovedMod
    {
        public string Game { get; init; } = string.Empty;
        public string Manager { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public int NexusId { get; init; }
        public string Directory { get; init; } = string.Empty;
        public string ModListPath { get; init; } = string.Empty;
        /// <summary>Vortex: indirilen arşivin kimliği. MO2: mod klasörünün kenara alındığı yer.</summary>
        public string Kept { get; init; } = string.Empty;
        /// <summary>MO2 listesinde hemen altında duran satır; geri gelince aynı sıraya konur.</summary>
        public string Before { get; init; } = string.Empty;
    }

    /// <summary>Kaldırılan modların ve kullanıcının bilerek kapattığı modların kaydı.</summary>
    public static class RemovedModStore
    {
        private sealed class Data { public List<RemovedMod> Removed { get; set; } = new(); public List<string> Off { get; set; } = new(); }
        private static readonly object Gate = new();
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        public static string FilePath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "mod_durumlari.json");

        private static Data Read()
        {
            try { return JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
        }

        private static void Change(Action<Data> edit)
        {
            lock (Gate)
            {
                var data = Read();
                edit(data);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(data, Json));
                File.Move(FilePath + ".tmp", FilePath, true);
            }
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        public static List<RemovedMod> For(string game) { lock (Gate) return Read().Removed.Where(r => Same(r.Game, game)).ToList(); }
        public static void Add(RemovedMod mod) => Change(d => { d.Removed.RemoveAll(r => Same(r.Directory, mod.Directory)); d.Removed.Add(mod); });
        public static void Forget(RemovedMod mod) => Change(d => d.Removed.RemoveAll(r => Same(r.Directory, mod.Directory)));

        /// <summary>Kullanıcının kendi kapattığı mod, gereken mod denetiminde kendiliğinden açılmaz.</summary>
        public static bool IsOffByUser(ManagedMod mod) { lock (Gate) return Read().Off.Contains(mod.Directory, StringComparer.OrdinalIgnoreCase); }
        public static void SetOffByUser(ManagedMod mod, bool off) => Change(d => { d.Off.RemoveAll(x => Same(x, mod.Directory)); if (off) d.Off.Add(mod.Directory); });
    }

    /// <summary>
    /// Mod Organizer 2'nin kendi dosyalarıyla açma, kapama ve kaldırma: profildeki modlist.txt ve plugins.txt.
    /// MO2 açıkken çağrılmaz; kapanırken kendi listesini üstüne yazar.
    /// </summary>
    public static class Mo2ModState
    {
        public const string KeptFolder = "AetherTranslatorTR_kaldirilan";

        public static bool IsRunning()
        {
            var all = System.Diagnostics.Process.GetProcessesByName("ModOrganizer");
            foreach (var p in all) p.Dispose();
            return all.Length > 0;
        }

        /// <summary>Eklenti listesinde etkin satırları yıldızla yazan oyunlar.</summary>
        public static bool UsesStars(GameType game) => game is GameType.SkyrimSE or GameType.Fallout4;

        public static bool SetEnabled(ManagedMod mod, bool enable, GameType game)
        {
            if (!ModManagerLocator.SetMo2ModEnabled(mod, enable)) return false;
            UpdatePlugins(mod, enable, UsesStars(game));
            return true;
        }

        /// <summary>Modu listeden çıkarır, klasörünü MO2'nin görmediği yan klasöre alır.</summary>
        public static RemovedMod Remove(ManagedMod mod, GameType game)
        {
            string mods = Path.GetDirectoryName(mod.Directory.TrimEnd('\\', '/'))!;
            string kept = Path.Combine(Path.GetDirectoryName(mods)!, KeptFolder, mod.Name);
            for (int i = 2; Directory.Exists(kept); i++) kept = Path.Combine(Path.GetDirectoryName(mods)!, KeptFolder, $"{mod.Name} ({i})");
            Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
            Directory.Move(mod.Directory, kept); // olmazsa listeye hiç dokunulmaz
            string before = string.Empty;
            if (File.Exists(mod.ModListPath))
            {
                var lines = File.ReadAllLines(mod.ModListPath).ToList();
                int at = lines.FindIndex(l => IsEntry(l, mod.Name));
                if (at >= 0)
                {
                    if (at + 1 < lines.Count) before = lines[at + 1].TrimStart('+', '-', '*').Trim();
                    lines.RemoveAt(at);
                    Write(mod.ModListPath, lines, new UTF8Encoding(false));
                }
                UpdatePlugins(mod, false, UsesStars(game), kept);
            }
            return new RemovedMod { Manager = "MO2", Name = mod.Name, Directory = mod.Directory, ModListPath = mod.ModListPath, Kept = kept, Before = before };
        }

        /// <summary>Kaldırılmış modu eski yerine ve sırasına koyar.</summary>
        public static bool Restore(RemovedMod gone, bool enable, GameType game)
        {
            if (!Directory.Exists(gone.Kept) || Directory.Exists(gone.Directory)) return false;
            Directory.Move(gone.Kept, gone.Directory);
            if (!File.Exists(gone.ModListPath)) return true;
            var lines = File.ReadAllLines(gone.ModListPath).ToList();
            if (!lines.Any(l => IsEntry(l, gone.Name)))
            {
                int at = gone.Before.Length > 0 ? lines.FindIndex(l => IsEntry(l, gone.Before)) : -1;
                if (at < 0) at = lines.FindIndex(l => l.Length > 0 && l[0] != '#');
                lines.Insert(at < 0 ? lines.Count : at, "-" + gone.Name);
                Write(gone.ModListPath, lines, new UTF8Encoding(false));
            }
            return SetEnabled(new ManagedMod { Manager = "MO2", Name = gone.Name, Directory = gone.Directory, ModListPath = gone.ModListPath }, enable, game);
        }

        private static bool IsEntry(string line, string name) =>
            line.Length > 1 && line[0] is '+' or '-' or '*' && string.Equals(line[1..].Trim(), name, StringComparison.OrdinalIgnoreCase);

        private static void UpdatePlugins(ManagedMod mod, bool enable, bool stars, string? folder = null)
        {
            string list = Path.Combine(Path.GetDirectoryName(mod.ModListPath)!, "plugins.txt");
            if (!File.Exists(list)) return;
            // MO2 bu dosyayı sistem kod sayfasıyla yazar; ASCII dışı adlar MO2'nin kendisine bırakılır, satırlar bayt bayt korunur.
            var plugins = Plugins(folder ?? mod.Directory).Where(p => p.All(c => c < 128)).ToList();
            if (!enable)
            {
                // Aynı eklentiyi (örneğin Türkçe sürümünü) başka açık bir mod da veriyorsa satır kalır.
                string mods = Path.GetDirectoryName(mod.Directory.TrimEnd('\\', '/'))!;
                var others = File.ReadLines(mod.ModListPath).Where(l => l.Length > 1 && l[0] == '+' && !IsEntry(l, mod.Name))
                    .SelectMany(l => Plugins(Path.Combine(mods, l[1..].Trim()))).ToHashSet(StringComparer.OrdinalIgnoreCase);
                plugins.RemoveAll(others.Contains);
            }
            if (plugins.Count == 0) return;
            var lines = File.ReadAllLines(list, Encoding.Latin1).ToList();
            foreach (string p in plugins)
            {
                int at = lines.FindIndex(l => string.Equals(l.TrimStart('*').Trim(), p, StringComparison.OrdinalIgnoreCase));
                string on = (stars ? "*" : string.Empty) + p;
                if (!enable) { if (at >= 0) lines.RemoveAt(at); }
                else if (at >= 0) lines[at] = on;
                else lines.Add(on);
            }
            Write(list, lines, Encoding.Latin1);
        }

        private static IEnumerable<string> Plugins(string dir) => !Directory.Exists(dir) ? Array.Empty<string>()
            : Directory.EnumerateFiles(dir).Select(f => Path.GetFileName(f)).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".esp" or ".esm" or ".esl");

        private static void Write(string file, IEnumerable<string> lines, Encoding encoding)
        {
            File.WriteAllLines(file + ".tmp", lines, encoding);
            File.Move(file + ".tmp", file, true);
        }
    }
}
