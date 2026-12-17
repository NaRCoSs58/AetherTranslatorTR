using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Fonts
{
    public sealed class BitmapFontDeployReport
    {
        public int Patched { get; set; }
        public List<string> Notes { get; } = new();
    }

    /// <summary>
    /// Fallout 3 / New Vegas / Oblivion draw text with Gamebryo bitmap fonts (.fnt + _0_lod_a.tex), not Scaleform SWF.
    /// Collects every font the game ships (loose files win over archives), adds the Turkish CP1254 glyphs and returns the
    /// patched pair under the same Data-relative path, so the output mod overrides the original without touching it.
    /// Fonts that cannot be patched safely (e.g. Oblivion's decorative Daedric alphabet) are left out and reported.
    /// </summary>
    public static class BitmapFontDeployer
    {
        public static bool Applies(GameProfile profile) =>
            profile.GameType is GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic;

        public static BitmapFontDeployReport Build(GameProfile profile, string gameInstallPath, IDictionary<string, byte[]> generatedFiles)
        {
            var report = new BitmapFontDeployReport();
            string data = Path.Combine(gameInstallPath, "Data");
            if (!Applies(profile) || !Directory.Exists(data))
                return report;

            var fonts = new Dictionary<string, (byte[] Fnt, byte[] Tex, string TexPath)>(StringComparer.OrdinalIgnoreCase);
            foreach (string archive in Directory.GetFiles(data, "*" + profile.ArchiveExtension).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    using var reader = ArchiveFactory.Open(archive);
                    foreach (var entry in reader.Files)
                    {
                        string path = entry.VirtualPath;
                        if (!IsFontPath(path)) continue;
                        string texPath = TexPathFor(path);
                        if (!reader.Contains(texPath)) continue;
                        fonts[path] = (reader.ReadFile(path), reader.ReadFile(texPath), texPath);
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
                {
                    report.Notes.Add($"{Path.GetFileName(archive)} okunamadı: {ex.Message}");
                }
            }

            foreach (string loose in Directory.EnumerateFiles(data, "*.fnt", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(data, loose);
                if (!IsFontPath(rel)) continue;
                string texRel = TexPathFor(rel);
                string texLoose = Path.Combine(data, texRel);
                byte[]? tex = File.Exists(texLoose) ? File.ReadAllBytes(texLoose)
                    : fonts.TryGetValue(rel, out var archived) ? archived.Tex : null;
                if (tex == null) continue;
                fonts[rel] = (File.ReadAllBytes(loose), tex, texRel);
            }

            foreach (var (path, font) in fonts.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                var result = BitmapFontTurkishPatcher.Patch(font.Fnt, font.Tex);
                if (!result.Success)
                {
                    report.Notes.Add($"{Path.GetFileName(path)}: {result.Message}");
                    continue;
                }
                generatedFiles[path] = result.Fnt;
                generatedFiles[font.TexPath] = result.Tex;
                report.Patched++;
            }
            return report;
        }

        private static bool IsFontPath(string path) =>
            path.EndsWith(".fnt", StringComparison.OrdinalIgnoreCase) &&
            path.Replace('/', '\\').Contains(@"fonts\", StringComparison.OrdinalIgnoreCase);

        public static string TexPathFor(string fntPath) => fntPath.Substring(0, fntPath.Length - 4) + "_0_lod_a.tex";
    }
}
