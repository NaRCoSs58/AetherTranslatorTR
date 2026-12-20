using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class SystemArchiveRerunTests
    {
        [Fact]
        public void SecondRunWithChangedFontAndProvenance_DoesNotThrow_AndKeepsOldCopy()
        {
            string baseDir = Path.Combine(Path.GetTempPath(), "aether_rerun_" + Guid.NewGuid().ToString("N"));
            try
            {
                const string font = @"Interface\fonts_en.swf";
                void Run(byte[] fontBytes) => BackupManager.SaveSystemPatchAndOriginalArchive(
                    GameType.SkyrimSE, new Dictionary<string, byte[]>(), fontBytes, font,
                    new Dictionary<string, byte[]>(), baseDir, null, "1.0",
                    new Dictionary<string, VerifiedLocalizationSource>
                    {
                        [font] = new VerifiedLocalizationSource { Bytes = fontBytes, ArchivePath = "x.bsa", ArchiveEntry = font, Language = "binary", IsTrustedGameArchive = true }
                    });

                Run(new byte[] { 1, 2, 3 });
                Run(new byte[] { 4, 5, 6 });

                string root = BackupManager.GetSystemArchiveRoot(GameType.SkyrimSE, baseDir);
                string fontPath = Path.Combine(root, "OriginalEnglish", font);
                Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(fontPath));
                Assert.Single(Directory.GetFiles(Path.GetDirectoryName(fontPath)!, "fonts_en.swf.eski_*"));
                Assert.Single(Directory.GetFiles(root, "source_manifest.json.eski_*"));
            }
            finally
            {
                if (Directory.Exists(baseDir)) Directory.Delete(baseDir, true);
            }
        }
    }
}
