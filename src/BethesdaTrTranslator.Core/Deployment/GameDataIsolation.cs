using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    public static class GameDataIsolation
    {
        public static string GetScopeRoot(GameType gameType, string gameInstallPath, string? appDataRoot = null)
        {
            string normalizedPath = Path.GetFullPath(gameInstallPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            byte[] pathHash = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedPath.ToUpperInvariant()));
            string installKey = Convert.ToHexString(pathHash.AsSpan(0, 12));
            string root = appDataRoot ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
            return Path.Combine(root, "Games", gameType.ToString(), installKey);
        }

        public static string GetTranslationCachePath(GameType gameType, string gameInstallPath, string? appDataRoot = null) =>
            Path.Combine(GetScopeRoot(gameType, gameInstallPath, appDataRoot), "translation_cache.db");
    }

    public sealed class VerifiedLocalizationSource
    {
        public byte[] Bytes { get; init; } = Array.Empty<byte>();
        public string ArchivePath { get; init; } = string.Empty;
        public string ArchiveEntry { get; init; } = string.Empty;
        public string Language { get; init; } = "en";
        public bool IsTrustedGameArchive { get; init; }
        public long ArchiveLength { get; init; }
        public DateTime ArchiveLastWriteUtc { get; init; }
    }

    public static class LocalizationSourceValidator
    {
        private static readonly string[] TurkishMarkers =
        {
            "hayır", "hayir", "lütfen", "lutfen", "şimdi", "simdi", "için", "icin",
            "devam et", "devam etmek", "kaydet", "yükle", "yukle", "görev", "gorev",
            "oyun", "beceri", "emin misiniz", "istediğiniz", "istediginiz", "olmalı", "olmali"
        };

        private static bool ContainsWholeWord(string text, string marker)
        {
            int from = 0;
            while (from < text.Length)
            {
                int ix = text.IndexOf(marker, from, StringComparison.OrdinalIgnoreCase);
                if (ix < 0) return false;
                bool startOk = ix == 0 || !char.IsLetter(text[ix - 1]);
                int end = ix + marker.Length;
                bool endOk = end >= text.Length || !char.IsLetter(text[end]);
                if (startOk && endOk) return true;
                from = ix + 1;
            }
            return false;
        }

        public static bool LooksTurkishStringsFile(string relativePath, byte[] bytes)
        {
            // Yalnızca .STRINGS/.DLSTRINGS/.ILSTRINGS tabloları bu şekilde okunur; Interface\*.txt gibi düz metin
            // dosyaları bu ikili biçimde okunamaz (okunamaması Türkçe sayılmasına yol açmamalı).
            if (!Path.GetExtension(relativePath).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase)) return false;
            var kind = Formats.StringsFileCodec.DetectKind(relativePath);
            List<Formats.StringsEntry> entries;
            try
            {
                entries = Formats.StringsFileCodec.Read(bytes, kind, new UTF8Encoding(false));
            }
            catch
            {
                return true; // malformed English-named localization input fails closed
            }

            var distinctMarkers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                string text = entry.Text;
                foreach (string marker in TurkishMarkers)
                    if (ContainsWholeWord(text, marker)) // whole words only: "icin" must not match inside "slicing"
                        distinctMarkers.Add(marker);
            }
            return distinctMarkers.Count >= 2 || (distinctMarkers.Count == 1 && entries.Count < 20);
        }
    }
}
