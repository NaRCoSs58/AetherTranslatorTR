using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Menü yazıları oyundaki kutuya sığmalı: kısa karşılık, korunan kenar boşluğu, bozulmayan etiket.</summary>
    public class MenuTextFitterTests
    {
        private static TranslatableEntry Gmst(string id, string english, string turkish) => new()
        {
            RecordType = $"GMST:DATA ({id})", SourceKind = TextSourceKind.StringsFile,
            OriginalText = english, TranslatedText = turkish, QualityValidated = true
        };

        [Fact]
        public void WaitMenuDate_IsShort_AndWordsStaySeparate()
        {
            var parts = new[]
            {
                Gmst("sTimePM", "PM", "ÖĞLEDEN SONRA"), Gmst("sDefaultOrdSuffix", "th", "o"),
                Gmst("sOf", " of ", "ile ilgili"), Gmst("sTimeAM", "AM", "AM")
            };
            MenuTextFitter.Apply(parts);
            Assert.Equal(new[] { "ÖS", ".", " ", "ÖÖ" }, parts.Select(p => p.TranslatedText));
            string date = "Pazar, 5:13 " + parts[0].TranslatedText + ", 24" + parts[1].TranslatedText +
                PatchInstaller.KeepEdges(" of ", parts[2].TranslatedText) + "Son Cemre";
            Assert.Equal("Pazar, 5:13 ÖS, 24. Son Cemre", date);
            Assert.True(date.Length <= "Sundas, 5:13 PM, 24th of Last Seed".Length);
        }

        [Fact]
        public void InterfaceKeys_UseCuratedShortText()
        {
            var e = new TranslatableEntry
            {
                SourceKind = TextSourceKind.InterfaceText, InterfaceKey = "$Wait how long?",
                OriginalText = "Wait how long?", TranslatedText = "Bekle, ne kadar?", QualityValidated = true
            };
            MenuTextFitter.Apply(new[] { e });
            Assert.Equal("Kaç saat beklensin?", e.TranslatedText);
        }

        [Theory]
        [InlineData("Disable", "Devre dışı bırak", "Kapat")]
        [InlineData("DISABLE", "DEVRE DIŞI BIRAK", "KAPAT")]
        [InlineData("RENAME", "YENİDEN ADLANDIR", "ADLANDIR")]
        [InlineData("Load this game?", "Bu oyunu yüklemek istediğinizden emin misiniz?", "Bu oyunu yüklemek istiyor musun?")]
        [InlineData("Settings", "Ayarlar", "Ayarlar")]
        public void Fit_ShortensOnlyWhenTooLong(string en, string tr, string expected) =>
            Assert.Equal(expected, MenuTextFitter.Fit(en, tr));

        [Fact]
        public void Fit_LeavesDialogueAlone()
        {
            var e = new TranslatableEntry
            {
                RecordType = "INFO:NAM1", SourceKind = TextSourceKind.IlStringsFile,
                OriginalText = "Buy?", TranslatedText = "Satın al, sonra devre dışı bırak.", QualityValidated = true
            };
            Assert.Equal(0, MenuTextFitter.Apply(new[] { e }));
        }

        [Fact]
        public void EdgeSpaces_AreKept() =>
            Assert.Equal(" kuşanıldı.", PatchInstaller.KeepEdges(" equipped.", "kuşanıldı."));
    }
}
