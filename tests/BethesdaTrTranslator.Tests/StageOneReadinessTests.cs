using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public sealed class StageOneReadinessTests
{
    [Theory]
    [InlineData("CHAL")] [InlineData("RCPE")] [InlineData("CCRD")] [InlineData("HAIR")]
    [InlineData("IMOD")] [InlineData("CMNY")] [InlineData("REPU")]
    public void NewVegasRecordTypes_AreTranslatable(string type) =>
        Assert.True(RecordSubrecordRules.IsRelevantRecordType(type));

    [Fact]
    public void BitmapFonts_AppliesOnlyToGamebryoGames()
    {
        Assert.True(BitmapFontDeployer.Applies(GameCatalog.Fallout3));
        Assert.True(BitmapFontDeployer.Applies(GameCatalog.FalloutNV));
        Assert.True(BitmapFontDeployer.Applies(GameCatalog.OblivionClassic));
        Assert.False(BitmapFontDeployer.Applies(GameCatalog.SkyrimSE));
        Assert.False(BitmapFontDeployer.Applies(GameCatalog.Fallout4));
    }

    [Fact]
    public void OblivionClassic_IsFullySupported_AndDlcNamesAreCorrect()
    {
        Assert.True(GameCatalog.OblivionClassic.IsFullTranslationSupported);
        Assert.Contains("Knights.esp", GameCatalog.OblivionClassic.OfficialDlcNames);
        Assert.Contains("DLCOrrery.esp", GameCatalog.OblivionClassic.OfficialDlcNames);
        Assert.Contains("CaravanPack.esm", GameCatalog.FalloutNV.OfficialDlcNames);
    }

    [Fact]
    public void BitmapFontPatcher_RejectsGarbageWithoutThrowing()
    {
        var ok = BitmapFontTurkishPatcher.Verify(new byte[16], new byte[16], out var msg);
        Assert.False(ok);
        Assert.False(string.IsNullOrEmpty(msg));
    }
}