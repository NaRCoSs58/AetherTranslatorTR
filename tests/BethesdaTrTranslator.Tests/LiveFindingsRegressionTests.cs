using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Regressions found by measuring the real Skyrim SE install (13.12.2026): every line below came from the game files.</summary>
    public class LiveFindingsRegressionTests
    {
        private static ContentDisposition Classify(string text, string record = "INFO:NAM1 ()") =>
            ContentAnalyzer.Classify(new TranslatableEntry { RecordType = record, OriginalText = text }, true, GameFamily.Skyrim);

        [Theory]
        [InlineData("Go on.")]
        [InlineData("Go on...")]
        [InlineData("Go on, then.")]
        [InlineData("Oh. Hi.")]
        [InlineData("Hi Ma!")]
        [InlineData("Oh no...")]
        [InlineData("Bo nu. Quickly.")]
        [InlineData("At once. Zu'u fen al.")]
        [InlineData("Kruziikrel! Relonikiv! Now!")]
        public void EnglishLinesThatShareShortWordsWithDovahzulAreTranslated(string line) =>
            Assert.Equal(ContentDisposition.Translate, Classify(line));

        [Theory]
        [InlineData("Lah...Haas!")]
        [InlineData("Hah Dov!")]
        [InlineData("Ro Dah!")]
        [InlineData("Toor...Shul!")]
        [InlineData("Nahkriin fah zaamhus!")]
        [InlineData("Vobalaam in! Dovahkiin los nu thuri!")]
        [InlineData("Sahrotaar, ziil los dii du!")]
        public void RealDragonSpeechStaysUntouched(string line) =>
            Assert.Equal(ContentDisposition.SkipDragonOrNonEnglish, Classify(line));

        [Theory]
        [InlineData("HumanSkinBaseTan")]
        [InlineData("OrcSkin03")]
        [InlineData("DragonFire01")]
        [InlineData("GreenTintDark")]
        [InlineData("LipsWoodElfMale02")]
        public void PascalCaseTintAndPresetIdentifiersAreTechnical(string text) =>
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical, Classify(text, "STRINGS"));

        [Theory]
        [InlineData("Dark Blond")]
        [InlineData("Auburn")]
        [InlineData("Steel Grey")]
        [InlineData("Skyrim")]
        public void RealColourNamesStayTranslatable(string text) =>
            Assert.Equal(ContentDisposition.Translate, Classify(text, "STRINGS"));

        [Fact]
        public void LocalizedWordOfPowerNamesAreRecordedSoTheyCanBeProtected()
        {
            byte[] plugin = BuildLocalizedWoop(fullStringId: 77, tnamStringId: 78);
            string path = Path.Combine(Path.GetTempPath(), $"woop_{Guid.NewGuid():N}.esm");
            File.WriteAllBytes(path, plugin);
            try
            {
                var r = PluginRecordCodec.Extract(path, new UTF8Encoding(false), GameType.SkyrimSE);
                Assert.True(r.LocalizedContexts.TryGetValue((TextSourceKind.StringsFile, 77u), out string? full));
                Assert.StartsWith("WOOP:FULL", full);
                // ...and the analyzer then keeps even a one-word Dovahzul name verbatim.
                Assert.Equal(ContentDisposition.SkipDragonOrNonEnglish, Classify("Zol", full!));
                Assert.True(r.LocalizedContexts.TryGetValue((TextSourceKind.StringsFile, 78u), out string? tnam));
                Assert.StartsWith("WOOP:TNAM", tnam);
                Assert.Equal(ContentDisposition.Translate, Classify("Zombie", tnam!));
            }
            finally { File.Delete(path); }
        }

        private static byte[] BuildLocalizedWoop(uint fullStringId, uint tnamStringId)
        {
            static void Sub(Stream s, string type, byte[] data)
            {
                s.Write(Encoding.ASCII.GetBytes(type));
                s.Write(BitConverter.GetBytes((ushort)data.Length));
                s.Write(data);
            }
            using var subs = new MemoryStream();
            Sub(subs, "EDID", Encoding.UTF8.GetBytes("WordZol\0"));
            Sub(subs, "FULL", BitConverter.GetBytes(fullStringId));
            Sub(subs, "TNAM", BitConverter.GetBytes(tnamStringId));
            byte[] payload = subs.ToArray();

            using var ms = new MemoryStream();
            ms.Write(Encoding.ASCII.GetBytes("TES4"));
            ms.Write(BitConverter.GetBytes(0u));
            ms.Write(BitConverter.GetBytes(0x81u));
            ms.Write(new byte[12]);
            ms.Write(Encoding.ASCII.GetBytes("GRUP"));
            ms.Write(BitConverter.GetBytes((uint)(24 + 24 + payload.Length)));
            ms.Write(Encoding.ASCII.GetBytes("WOOP"));
            ms.Write(new byte[12]);
            ms.Write(Encoding.ASCII.GetBytes("WOOP"));
            ms.Write(BitConverter.GetBytes((uint)payload.Length));
            ms.Write(BitConverter.GetBytes(0u));
            ms.Write(BitConverter.GetBytes(0x200u));
            ms.Write(new byte[8]);
            ms.Write(payload);
            return ms.ToArray();
        }

        [Theory]
        [InlineData("Mudcrab")]
        [InlineData("Dwarven Armored Mudcrab")]
        [InlineData("Ghostly Apparition")]
        [InlineData("Reclamation Priest")]
        [InlineData("Dwarven Sphere Overseer")]
        [InlineData("The Guardian")]
        public void CreatureAndRoleDescriptionsOfUniqueActorsAreNotNames(string text)
        {
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
            Assert.False(CharacterNameGuard.ContainsProperNameToken(text, glossary));
        }

        [Theory]
        [InlineData("Majid the Mad")]
        [InlineData("Smaref Ice-Blade")]
        [InlineData("Seeks-Ancient-Artifacts")]
        [InlineData("Redoran Guard")]
        [InlineData("Watchman Sindras")]
        [InlineData("Vellonus")]
        public void RealNamesStillCount(string text)
        {
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
            Assert.True(CharacterNameGuard.ContainsProperNameToken(text, glossary));
        }

        [Fact]
        public void GlossaryEntryThatKeepsAWordUntranslatedDoesNotMakeItGeneric()
        {
            var glossary = new TurkishGlossary();
            glossary.AddOrUpdate("Hadvar", "Hadvar");
            Assert.True(CharacterNameGuard.ContainsProperNameToken("Hadvar", glossary));
        }
    }
}
