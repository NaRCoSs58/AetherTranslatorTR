using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Post-deployment game compatibility & integrity test suite.
    /// Verifies generated STRINGS tables, rewritten ESM/ESP/ESL binary structure,
    /// Turkish glyph presence in fonts_en.swf, and game executable presence.
    /// </summary>
    public static class GameCompatibilityTester
    {
        public static GameCompatibilityTestReport VerifyDeployment(
            GameProfile profile,
            string gameInstallPath,
            DeploymentResult deployment,
            TranslationOptions options)
        {
            var report = new GameCompatibilityTestReport();
            Encoding encoding = profile.GetStringsEncoding(options.ForceUtf8);

            report.GameExecutableFound = profile.ExecutableNames.Any(exe =>
                File.Exists(Path.Combine(gameInstallPath, exe)));

            string rootToInspect = deployment.OutputFolder;
            if (string.IsNullOrWhiteSpace(rootToInspect) || !Directory.Exists(rootToInspect))
            {
                report.Passed = false;
                report.Summary = "Dosya uyumluluk kontrolü başarısız: Çıktı klasörü bulunamadı.";
                return report;
            }

            // Manager mod folders expose Strings/Interface/Plugins directly at the mod root.
            // ZIP packages retain the conventional Data/ prefix; legacy nested Data output is still readable.
            string nestedDataRoot = Path.Combine(rootToInspect, "Data");
            if (Directory.Exists(nestedDataRoot))
                rootToInspect = nestedDataRoot;

            // 1. Verify all generated .STRINGS / .DLSTRINGS / .ILSTRINGS files round-trip cleanly in parallel
            string stringsDir = Path.Combine(rootToInspect, "Strings");
            if (Directory.Exists(stringsDir))
            {
                var stringFiles = Directory.GetFiles(stringsDir, "*.*STRINGS");
                string? failedStringFile = null;
                int verifiedStrings = 0;

                System.Threading.Tasks.Parallel.ForEach(
                    stringFiles,
                    new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 4, 12) },
                    (sf, state) =>
                    {
                        byte[] bytes = File.ReadAllBytes(sf);
                        var kind = StringsFileCodec.DetectKind(sf);
                        var parsed = StringsFileCodec.Read(bytes, kind, encoding);
                        if (parsed.Count == 0 && bytes.Length > 16)
                        {
                            System.Threading.Interlocked.CompareExchange(ref failedStringFile, Path.GetFileName(sf), null);
                            state.Stop();
                            return;
                        }
                        System.Threading.Interlocked.Increment(ref verifiedStrings);
                    });

                if (failedStringFile != null)
                {
                    report.Passed = false;
                    report.Summary = $"Dosya uyumluluk kontrolü başarısız: {failedStringFile} okunamadı.";
                    return report;
                }
                report.VerifiedStringsFiles = verifiedStrings;
            }

            // 2. Verify all rewritten plugins (.esm/.esp/.esl) pass binary TES4/GRUP integrity check in parallel
            var pluginFiles = Directory.GetFiles(rootToInspect, "*.*")
                .Where(f => f.EndsWith(".esp", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".esl", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            int verifiedPlugins = 0;
            System.Threading.Tasks.Parallel.ForEach(
                pluginFiles,
                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 4, 12) },
                pluginFile =>
                {
                    byte[] pBytes = File.ReadAllBytes(pluginFile);
                    PluginRecordCodec.VerifyPluginBinaryIntegrity(pBytes, profile.GameType);
                    System.Threading.Interlocked.Increment(ref verifiedPlugins);
                });
            report.VerifiedPlugins = verifiedPlugins;

            // 2b. Every written Papyrus script must still parse completely (string table + code layout).
            string scriptsDir = Path.Combine(rootToInspect, "Scripts");
            if (Directory.Exists(scriptsDir))
            {
                foreach (string pex in Directory.EnumerateFiles(scriptsDir, "*.pex", SearchOption.AllDirectories))
                {
                    try
                    {
                        PexFileCodec.Read(File.ReadAllBytes(pex));
                        report.VerifiedScripts++;
                    }
                    catch (InvalidDataException)
                    {
                        report.Passed = false;
                        report.Summary = $"Dosya uyumluluk kontrolü başarısız: {Path.GetFileName(pex)} betiği okunamadı.";
                        return report;
                    }
                }
            }

            // 3. Verify Turkish glyphs inside output fonts_en.swf if font patching was enabled
            string outFontPath = Path.Combine(rootToInspect, profile.FontSwfRelativePath);
            if (File.Exists(outFontPath))
            {
                byte[] swf = File.ReadAllBytes(outFontPath);
                var (_, fontCheck) = SwfTurkishFontPatcher.PatchTurkishGlyphs(swf);
                // If already patched cleanly, second pass must add 0 missing glyphs
                report.FontGlyphsVerified = !fontCheck.WasModified && fontCheck.FontsInspected > 0;
            }
            else
            {
                report.FontGlyphsVerified = !options.PatchTurkishFontGlyphs || deployment.FontReport?.WasModified != true;
            }

            report.Passed = report.GameExecutableFound &&
                            (report.VerifiedStringsFiles > 0 || report.VerifiedPlugins > 0) &&
                            report.FontGlyphsVerified;

            report.Summary = report.Passed
                ? $"Dosya yapısı doğrulandı: {report.VerifiedStringsFiles} Strings tablosu, {report.VerifiedPlugins} eklenti, {report.VerifiedScripts} betik ve Türkçe font glifleri. Gerçek oyun başlatma/yükleme testi yapılmadı."
                : "Dosya yapısı doğrulanamadı: yama tamamlanmış sayılmıyor.";

            return report;
        }
    }
}
