using System.Collections.Generic;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class CreditsTextCodecTests
    {
        private const string Sample =
            "<img src='SkyrimLogo' height=\"244\" width=\"129\">\n\nBethesda Game Studios\n\nLEAD PRODUCER\nMaja Jevremovic\r\n\r\nSTUDIO HEAD & CREATIVE DIRECTOR\nTodd Howard\n";

        [Fact]
        public void ReadHeadings_TakesOnlyUpperCaseTitles()
        {
            var h = CreditsTextCodec.ReadHeadings(Encoding.UTF8.GetBytes(Sample)).Select(x => x.Text).ToList();
            Assert.Equal(new[] { "LEAD PRODUCER", "STUDIO HEAD & CREATIVE DIRECTOR" }, h);
        }

        [Fact]
        public void Write_TranslatesTitlesKeepsNamesAndLayout()
        {
            byte[] src = Encoding.UTF8.GetBytes(Sample);
            var map = CreditsTextCodec.ReadHeadings(src).ToDictionary(x => x.Index,
                x => x.Text == "LEAD PRODUCER" ? "Baş yapımcı" : "Stüdyo başkanı ve yaratıcı direktör");
            string outText = CreditsTextCodec.Decode(CreditsTextCodec.Write(src, map));

            Assert.Equal(Sample
                .Replace("LEAD PRODUCER", "BAŞ YAPIMCI")
                .Replace("STUDIO HEAD & CREATIVE DIRECTOR", "STÜDYO BAŞKANI VE YARATICI DİREKTÖR"), outText);
        }

        [Fact]
        public void Write_IgnoresTranslationsWithMarkup()
        {
            byte[] src = Encoding.UTF8.GetBytes(Sample);
            var map = CreditsTextCodec.ReadHeadings(src).ToDictionary(x => x.Index, x => "<b>X</b>");
            Assert.Equal(Sample, CreditsTextCodec.Decode(CreditsTextCodec.Write(src, map)));
        }
    }
}
