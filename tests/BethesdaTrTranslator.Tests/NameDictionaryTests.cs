using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class NameDictionaryTests
    {
        public static IEnumerable<object[]> Rows()
        {
            using var s = typeof(ScreenTextCleaner).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.ad_sozlugu_tr.tsv")!;
            using var r = new StreamReader(s);
            while (r.ReadLine() is { } line) yield return new object[] { line };
        }

        [Fact]
        public void Every_name_comes_out_as_decided_twice()
        {
            var wrong = new List<string>();
            foreach (var row in Rows())
            {
                var c = ((string)row[0]).Split('\t');
                var game = c[0] == "Skyrim" ? GameType.SkyrimSE : Enum.Parse<GameType>(c[0]);
                string once = ScreenTextCleaner.Clean(c[1], "eski", game);
                if (once != c[2] || ScreenTextCleaner.Clean(c[1], once, game) != c[2]) wrong.Add(c[0] + ": " + c[1] + " -> " + once);
            }
            Assert.Empty(wrong);
        }
    }
}
