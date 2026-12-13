using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Tests;

public sealed class GameSpecificTranslationTests
{
    [Theory]
    [InlineData(GameFamily.Skyrim, ContentDisposition.SkipDragonOrNonEnglish)]
    [InlineData(GameFamily.Fallout3, ContentDisposition.Translate)]
    [InlineData(GameFamily.FalloutNV, ContentDisposition.Translate)]
    [InlineData(GameFamily.Fallout4, ContentDisposition.Translate)]
    [InlineData(GameFamily.Fallout76, ContentDisposition.Translate)]
    [InlineData(GameFamily.OblivionClassic, ContentDisposition.Translate)]
    [InlineData(GameFamily.OblivionRemastered, ContentDisposition.Translate)]
    public void DovahzulProtectionIsAppliedOnlyToSkyrim(GameFamily family, ContentDisposition expected)
    {
        var entry = new TranslatableEntry { OriginalText = "Fus Ro Dah", RecordType = "INFO:NAM1" };
        Assert.Equal(expected, ContentAnalyzer.Classify(entry, true, family));
    }

    [Theory]
    [InlineData("Aam")]
    [InlineData("Aam is a normal spoken line.")]
    public void DragonWordOverlapDoesNotDropNormalDialogue(string line)
    {
        var entry = new TranslatableEntry { OriginalText = line, RecordType = "INFO:FULL" };
        Assert.Equal(ContentDisposition.Translate, ContentAnalyzer.Classify(entry, true, GameFamily.Skyrim));
    }

    [Fact]
    public void OblivionDragonLanguageIsNotAssumedWithoutEvidence()
    {
        var entry = new TranslatableEntry { OriginalText = "Fus", RecordType = "WOOP:FULL" };
        Assert.Equal(ContentDisposition.Translate, ContentAnalyzer.Classify(entry, true, GameFamily.OblivionClassic));
        Assert.Equal(ContentDisposition.SkipDragonOrNonEnglish, ContentAnalyzer.Classify(entry, true, GameFamily.Skyrim));
    }

    [Theory]
    [InlineData(GameFamily.Skyrim)]
    [InlineData(GameFamily.OblivionClassic)]
    [InlineData(GameFamily.OblivionRemastered)]
    public void LiteraryBookProfilesAreLimitedToElderScrolls(GameFamily family)
    {
        Assert.True(TranslationContextProfile.IsLiteraryBookSupported(family));
        string context = TranslationContextProfile.Build("Formal", true, family);
        Assert.Contains("in-game book", context);
        Assert.Contains("paragraph and line structure", context);
        Assert.Contains("do not omit meaning or invent lore", context);
    }

    [Theory]
    [InlineData(GameFamily.Fallout3, "Capital Wasteland")]
    [InlineData(GameFamily.FalloutNV, "Mojave Wasteland")]
    [InlineData(GameFamily.Fallout4, "Institute")]
    [InlineData(GameFamily.Fallout76, "Appalachia")]
    [InlineData(GameFamily.OblivionClassic, "Oblivion Gate")]
    [InlineData(GameFamily.OblivionRemastered, "Imperial City")]
    public void BuiltInTerminologyIsScopedToSelectedGameFamily(GameFamily family, string term)
    {
        var glossary = new TurkishGlossary();
        glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
        glossary.LoadEmbeddedForFamily(family);
        Assert.Equal(family, glossary.ActiveGameFamily);
        Assert.True(glossary.TryExactMatch(term, out _));
        Assert.False(glossary.TryExactMatch("Dragonborn", out _));
    }

    [Fact]
    public void SkyrimPhraseTemplatesDoNotRunForOblivion()
    {
        var entry = new TranslatableEntry { OriginalText = "Dragonbone Sword", RecordType = "WEAP:FULL" };
        var skyrimGlossary = new TurkishGlossary();
        skyrimGlossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
        Assert.True(SmartSkyrimPhraseEngine.TryTranslate(entry, skyrimGlossary, GameFamily.Skyrim, out _));

        var oblivionGlossary = new TurkishGlossary();
        oblivionGlossary.LoadEmbeddedForFamily(GameFamily.OblivionClassic);
        Assert.False(SmartSkyrimPhraseEngine.TryTranslate(entry, oblivionGlossary, GameFamily.OblivionClassic, out _));
        Assert.False(oblivionGlossary.TryContextualMatch(
            new TranslatableEntry { OriginalText = "Bat", RecordType = "WEAP:FULL" }, GameFamily.OblivionClassic, out _));
        Assert.Equal("Elektrikli Zırh", oblivionGlossary.ApplyPostTranslationConsistency(
            "Power Armor", "Elektrikli Zırh", GameFamily.OblivionClassic));
    }

    [Fact]
    public void ExternalGameNamedDictionariesDoNotBleedAcrossProfiles()
    {
        string root = Path.Combine(Path.GetTempPath(), $"AetherGameGlossary_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "fallout_tr_glossary.json"), "{\"Wasteland Term\":\"Fallout Terimi\"}");
            File.WriteAllText(Path.Combine(root, "skyrim_tr_glossary.json"), "{\"Dragonborn\":\"Ejderdoğan\"}");
            File.WriteAllText(Path.Combine(root, "oblivion_classic_tr_glossary.json"), "{\"Cyrodiil Term\":\"Cyrodiil Terimi\"}");

            var glossary = new TurkishGlossary();
            glossary.LoadFromDirectory(root, GameFamily.OblivionClassic);
            Assert.True(glossary.TryExactMatch("Cyrodiil Term", out _));
            Assert.False(glossary.TryExactMatch("Wasteland Term", out _));
            Assert.False(glossary.TryExactMatch("Dragonborn", out _));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Theory]
    [InlineData(GameFamily.Fallout3, "Fallout 3")]
    [InlineData(GameFamily.FalloutNV, "Fallout: New Vegas")]
    [InlineData(GameFamily.Fallout4, "Fallout 4")]
    [InlineData(GameFamily.Fallout76, "Fallout 76")]
    public void FalloutContextNeverContainsElderScrollsOrLiteraryBookRules(GameFamily family, string expectedContext)
    {
        Assert.False(TranslationContextProfile.IsLiteraryBookSupported(family));
        string context = TranslationContextProfile.Build("Heroic", true, family);
        Assert.Contains(expectedContext, context);
        Assert.Contains("post-nuclear", context);
        Assert.Contains("do not omit meaning or invent lore", context);
        Assert.DoesNotContain("Elder Scrolls", context);
        Assert.DoesNotContain("in-game book", context);
        Assert.DoesNotContain("fantasy-hero", context);
    }
}
