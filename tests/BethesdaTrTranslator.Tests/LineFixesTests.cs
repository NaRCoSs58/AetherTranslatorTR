using System;
using System.IO;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class LineFixesTests
    {
        [Fact]
        public void SaveReplacesTheSameLineAndSearchFindsIt()
        {
            var old = HandFixes.FilePath;
            var folder = Path.Combine(Path.GetTempPath(), "satir_" + Guid.NewGuid().ToString("N"));
            HandFixes.FilePath = Path.Combine(folder, "elle.tsv");
            try
            {
                LineFixes.Save(GameFamily.Fallout4, "Right\nFoot", "Sağ");
                LineFixes.Save(GameFamily.Fallout4, "Right\nFoot", "Sağ Ayak");
                LineFixes.Save(GameFamily.Skyrim, "Right\nFoot", "Başka");

                Assert.Equal(2, File.ReadAllLines(HandFixes.FilePath).Length);
                var found = LineFixes.Search(Path.Combine(folder, "yok.db"), GameFamily.Fallout4, "sağ ayak");
                Assert.Equal(new LineFixes.Line("Right\nFoot", "Sağ Ayak"), Assert.Single(found));
            }
            finally
            {
                HandFixes.FilePath = old;
                Directory.Delete(folder, true);
            }
        }
    }
}
