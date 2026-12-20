using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests;

/// <summary>Opt-in (AETHER_DIAG=1): inspects an existing community Turkish patch BSA for reference.</summary>
public sealed class RefPatchDiagnosticsTests
{
    [DiagnosticFact]
    public void ListReferencePatch()
    {
        if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1") return;
        string dir = Path.Combine(Path.GetTempPath(), "aether_ref_yama");
        string bsa = Directory.GetFiles(dir, "*.bsa", SearchOption.AllDirectories).First();
        var sb = new StringBuilder();
        using var r = ArchiveFactory.Open(bsa);
        sb.AppendLine($"files={r.Files.Count}");
        foreach (var g in r.Files.GroupBy(f => Path.GetExtension(f.VirtualPath).ToLowerInvariant()).OrderByDescending(g => g.Count()))
            sb.AppendLine($"ext {g.Key} = {g.Count()}");
        foreach (var f in r.Files.Where(f => !f.VirtualPath.EndsWith(".pex", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.VirtualPath).Take(400))
            sb.AppendLine(f.VirtualPath);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_ref_list.txt"), sb.ToString());
        string outDir = Path.Combine(Path.GetTempPath(), "aether_ref_files"); Directory.CreateDirectory(outDir);
        foreach (string p in new[] { "interface\\fontconfig.txt", "interface\\fonts_tr.swf", "interface\\fonts_console.swf", "interface\\translate_english.txt", "interface\\credits.txt", "strings\\ccbgssse001-fish_english.strings", "strings\\ccbgssse001-fish_english.dlstrings", "strings\\ccafdsse001-dwesanctuary_english.strings", "strings\\skyrim_english.strings" })
            if (r.Contains(p)) File.WriteAllBytes(Path.Combine(outDir, p.Replace("\\", "__")), r.ReadFile(p));
    }
}

