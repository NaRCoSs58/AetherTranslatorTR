using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Harf tutarlılığı (bir tarafı büyük bir tarafı küçük kalmasın), Türkçe yazım onarımı ve eksik mod bulma.</summary>
    public sealed class TextPolishAndMissingModTests
    {
        [Theory]
        [InlineData("New game", "YENİ OYUN", "Yeni oyun")]
        [InlineData("SETTINGS", "Ayarlar", "AYARLAR")]
        [InlineData("Biological research station", "Bİyolojik araştırma istasyonu", "Biyolojik araştırma istasyonu")]
        [InlineData("Open the door.", "kapıyı aç.", "Kapıyı aç.")]
        [InlineData("Press E to open", "Açmak için E tuşuna bas", "Açmak için E tuşuna bas")]
        public void Polish_MirrorsTheCaseOfTheOriginal(string english, string turkish, string expected) =>
            Assert.Equal(expected, TextPolisher.Polish(english, turkish, false));

        [Theory]
        [InlineData("QUST:FULL", "", true, "The Blade Master", "Kılıç Ustası", "KILIÇ USTASI")]
        [InlineData("QUST", "FULL", true, "Danger Ahead", "İlerideki Tehlike", "İLERİDEKİ TEHLİKE")]
        [InlineData("QUST", "FULL", true, "Trouble in Riften", "Riften Kapısında Sorun", "RIFTEN KAPISINDA SORUN")]
        [InlineData("QUST", "FULL", true, "Kill the Leader of <Alias=Hold>", "<Alias=Hold> Liderini Öldür", "<Alias=Hold> LİDERİNİ ÖLDÜR")]
        [InlineData("AVIF:FULL", "", true, "Light Armor", "Hafif Zırh", "HAFİF ZIRH")]
        [InlineData("QUST", "NNAM", true, "Find the sword", "Kılıcı bul", "Kılıcı bul")]
        [InlineData("WEAP:FULL", "", true, "Iron Sword", "Demir Kılıç", "Demir Kılıç")]
        [InlineData("QUST:FULL", "", false, "The Blade Master", "Kılıç Ustası", "Kılıç Ustası")]
        public void Apply_WritesNamesSkyrimCapitalizesInTurkishCapitals(string record, string sub, bool skyrim, string english, string turkish, string expected)
        {
            var e = new BethesdaTrTranslator.Core.Models.TranslatableEntry
            { RecordType = record, SubrecordType = sub, OriginalText = english, TranslatedText = turkish, QualityValidated = true };
            for (int i = 0; i < 2; i++) TextPolisher.Apply(new[] { e }, null, skyrim);
            Assert.Equal(expected, e.TranslatedText);
        }

        private static TurkishSpelling Spelling() => new(Enumerable.Range(0, 60).SelectMany(i => new[]
        {
            new KeyValuePair<string, string>($"I hope you will be fine {i}", "Umarım iyi olacaksın, çünkü kapı açık."),
            new KeyValuePair<string, string>($"The door is closed {i}", "Kapı kapalı ama ışık yanıyor."),
            new KeyValuePair<string, string>($"Dual wield attacks do more damage {i}", "Çift el saldırıları daha fazla hasar verir.")
        }));

        [Fact]
        public void Spelling_RestoresDroppedTurkishLetters() =>
            Assert.Equal("Umarım kapı açık.", Spelling().Repair("I hope the door is open.", "Umarim kapi acik."));

        [Fact]
        public void Spelling_CorrectWordsStayAsTheyAre()
        {
            const string ok = "Bunu insanlar nazik karşılamayabilir, dünyadaki saatinde yapabilirsin.";
            Assert.Equal(ok, Spelling().Repair("People may not take it kindly.", ok));
        }

        [Fact]
        public void Spelling_QuestionParticle()
        {
            Assert.Equal("Hazır mısın?", Spelling().Repair("Are you ready?", "Hazır misin?"));
            Assert.Equal("Metal misin?", Spelling().Repair("Are you metal?", "Metal misin?"));
        }

        [Fact]
        public void Spelling_TurkishSourceIsRecognised()
        {
            var s = Spelling();
            Assert.True(s.IsTurkishSource("Kapı kapalı ama ışık yanıyor."));
            Assert.False(s.IsTurkishSource("The door is closed but the light is on."));
        }

        [Fact]
        public void MissingMaster_IsReported_InstalledOneIsNot()
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_missing_" + Guid.NewGuid().ToString("N"));
            string game = Path.Combine(root, "game"), data = Path.Combine(game, "Data"), mod = Path.Combine(root, "mod");
            Directory.CreateDirectory(data); Directory.CreateDirectory(mod);
            try
            {
                File.WriteAllBytes(Path.Combine(data, "Skyrim.esm"), Plugin());
                File.WriteAllBytes(Path.Combine(mod, "MyMod.esp"), Plugin("Skyrim.esm", "NeededMod.esm"));
                var mods = new[] { new ManagedMod { Manager = "MO2", Name = "MyMod", Directory = mod } };
                var profile = GameCatalog.GetByType(BethesdaTrTranslator.Core.Models.GameType.SkyrimSE);
                var missing = Assert.Single(MissingModFinder.Find(profile, game, mods, Array.Empty<string>()));
                Assert.Equal("NeededMod.esm", missing.Requirement);
                Assert.Equal(MissingModState.NotFound, missing.State);
                File.WriteAllBytes(Path.Combine(data, "NeededMod.esm"), Plugin());
                Assert.Empty(MissingModFinder.Find(profile, game, mods, Array.Empty<string>()));
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>En küçük geçerli TES4 başlığı (HEDR + MAST/DATA).</summary>
        private static byte[] Plugin(params string[] masters)
        {
            using var body = new MemoryStream();
            using (var w = new BinaryWriter(body, System.Text.Encoding.ASCII, true))
            {
                w.Write("HEDR".ToCharArray()); w.Write((ushort)12); w.Write(1.7f); w.Write(0); w.Write(0x800);
                foreach (string m in masters)
                {
                    w.Write("MAST".ToCharArray()); w.Write((ushort)(m.Length + 1)); w.Write(System.Text.Encoding.ASCII.GetBytes(m)); w.Write((byte)0);
                    w.Write("DATA".ToCharArray()); w.Write((ushort)8); w.Write(0L);
                }
            }
            using var file = new MemoryStream();
            using (var w = new BinaryWriter(file, System.Text.Encoding.ASCII, true))
            {
                w.Write("TES4".ToCharArray()); w.Write((uint)body.Length); w.Write(0); w.Write(0); w.Write(0); w.Write((ushort)44); w.Write((ushort)0);
                w.Write(body.ToArray());
            }
            return file.ToArray();
        }
    }
}
