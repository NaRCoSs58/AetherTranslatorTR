using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModLanguagePackTests
    {
        private sealed class Fake : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string t, CancellationToken ct = default) => Task.FromResult("Привет");
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> t, CancellationToken ct = default) => Task.FromResult(t.Select(_ => "Привет").ToList());
        }

        [Fact]
        public async Task TranslatesModFilesIntoSeparateFolder()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string folder = Path.Combine(root, "oyun", "Data", "Interface", "Translations");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "Mod_english.txt"), "$Key\tHello\r\n$Other\t$Key", Encoding.Unicode);
                File.WriteAllText(Path.Combine(folder, "Done_english.txt"), "$K\tHi", Encoding.Unicode);
                File.WriteAllText(Path.Combine(folder, "Done_russian.txt"), "$K\tx", Encoding.Unicode);
                var profile = GameCatalog.GetByType(GameType.SkyrimSE);

                var (files, lines) = await ModLanguagePack.BuildAsync(profile, Path.Combine(root, "oyun"), Path.Combine(root, "cikti"), ModLanguagePack.Russian, new Fake());

                Assert.Equal((1, 1), (files, lines));
                Assert.Equal("$Key\tПривет\r\n$Other\t$Key", File.ReadAllText(Path.Combine(root, "cikti", "Interface", "Translations", "Mod_russian.txt")));
                Assert.Equal("$Key\tHello\r\n$Other\t$Key", File.ReadAllText(Path.Combine(folder, "Mod_english.txt")));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
