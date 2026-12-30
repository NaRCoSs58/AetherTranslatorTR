using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public class ModClassificationTests
{
    [Fact]
    public void PercentNeverShows100WhileLinesRemain()
    {
        Assert.Equal(99, ModTurkishShare.Percent(9999, 1));
        Assert.Equal(100, ModTurkishShare.Percent(5, 0));
        Assert.Null(ModTurkishShare.Percent(0, 0));
    }

    [Fact]
    public void ManualChoiceOverridesAndCanBeReset()
    {
        string old = ModCategoryStore.FilePath;
        ModCategoryStore.FilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var auto = ModClassifier.Classify("", false, new List<PluginRecordSummary>());
            Assert.Equal(ModClassifier.Unknown, auto.Category);
            ModCategoryStore.Set("k", new ModCategoryStore.Choice("Silah", "ses"));
            Assert.Equal("Silah", ModCategoryStore.Apply("k", auto).Category);
            ModCategoryStore.Set("k", null);
            Assert.Equal(ModClassifier.Unknown, ModCategoryStore.Apply("k", auto).Category);
        }
        finally { File.Delete(ModCategoryStore.FilePath); ModCategoryStore.FilePath = old; }
    }

    [Fact]
    public void ReadRecordsRejectsNonPlugin()
    {
        string file = Path.GetTempFileName();
        try { Assert.Null(ModClassifier.ReadRecords(file)); }
        finally { File.Delete(file); }
    }
}
