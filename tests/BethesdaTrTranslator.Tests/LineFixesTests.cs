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

                var db = Path.Combine(folder, "hafiza.db");
                using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False"))
                {
                    connection.Open();
                    using var command = connection.CreateCommand();
                    command.CommandText = "CREATE TABLE translations (source_text TEXT, translated_text TEXT); INSERT INTO translations VALUES ('Mark', 'İşaret'), ('Item', 'Eşya')";
                    command.ExecuteNonQuery();
                }
                Assert.Equal("Mark", Assert.Single(LineFixes.Search(db, GameFamily.OblivionClassic, "işaret")).Source);
                Assert.Equal("Item", Assert.Single(LineFixes.Search(db, GameFamily.OblivionClassic, "item")).Source);
            }
            finally
            {
                HandFixes.FilePath = old;
                Directory.Delete(folder, true);
            }
        }
    }
}
