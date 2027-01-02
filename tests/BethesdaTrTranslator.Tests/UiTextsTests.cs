using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public class UiTextsTests
{
    private static CultureInfo C(string c) => CultureInfo.GetCultureInfo(c);

    [Theory]
    [InlineData("auto", "tr-TR", "tr")]
    [InlineData("auto", "ru-RU", "ru")]
    [InlineData("auto", "en-GB", "en")]
    [InlineData("auto", "de-DE", "en")]
    [InlineData("tr-TR", "ru-RU", "tr")]
    [InlineData("ru", "tr-TR", "ru")]
    [InlineData(null, "tr-TR", "tr")]
    public void PicksWindowsLanguageUnlessChosen(string? saved, string windows, string expected)
        => Assert.Equal(expected, UiTexts.Default.Resolve(saved, C(windows)));

    [Fact]
    public void HalfReadyLanguageIsNotPickedAlone()
    {
        var t = new UiTexts("tr\ten\tde\nAyarlar\tSettings\tEinstellungen\nKapat\tClose\t\n");
        Assert.Equal("en", t.Resolve("auto", C("de-DE")));
        Assert.Equal("de", t.Resolve("de", C("tr-TR")));
        Assert.Equal("Close", t.Find("Kapat", "de"));
        Assert.Equal(0.5, t.Share("de"));
    }

    [Fact]
    public void FillsValuesAndJoinedLines()
    {
        var t = new UiTexts("tr\ten\n{0}: {1} satır çevrildi\t{1} lines done in {0}\nHazır\tReady\nİptal et\tCancel it\n");
        Assert.Equal("12 lines done in Skyrim", t.Find("Skyrim: 12 satır çevrildi", "en"));
        Assert.Equal("Ready • Ready", t.Find("Hazır • Hazır", "en"));
        Assert.Equal("CANCEL IT", t.Find("İPTAL ET", "en"));
        Assert.Null(t.Find("Bilinmeyen", "en"));
        Assert.Null(t.Find("Hazır", "tr"));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 3050 Laptop GPU, 4 GB, orta altı sınıf, sürücü 621.47")]
    [InlineData("90 ortak kayıt (88 konuşma satırı, 2 görev). Oyunda geçerli olan: a.esp.")]
    [InlineData("Dengeli ayarı yapılacak. Son ölçüm: 60 FPS, en düşük 32. Akıcı çalıştığı için bu ayar korundu. 144 Hz kare kilidi açılıp 60 FPS'e sabitlenir.")]
    [InlineData("Oyuncunun görmediği iç adlar: 3.688\nKod, etiket ve özgün kalan metinler (Ejderha dili gibi): 1.614\nBilerek özgün kalan özel adlar: 93")]
    [InlineData("Dizüstü, ekran kartı gücü en çok 95 W, 4 hızlı çekirdek")]
    public void JoinedTextsLeaveNoTurkish(string text)
    {
        foreach (string lang in new[] { "en", "ru" })
        {
            string? shown = UiTexts.Default.Find(text, lang);
            Assert.NotNull(shown);
            Assert.DoesNotMatch("[ğşıİĞŞçÇöÖüÜ]", shown!);
        }
    }

    [Fact]
    public void ShippedFileIsCompleteAndKeepsValues()
    {
        foreach (string lang in new[] { "en", "ru" }) Assert.True(UiTexts.Default.Share(lang) >= UiTexts.ReadyShare, $"{lang}: {UiTexts.Default.Share(lang):P0}");
    }
}