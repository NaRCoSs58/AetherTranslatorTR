using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class RecordRulesCoverageTests
    {
        [Theory]
        [InlineData("LCTN", "FULL")]
        [InlineData("OMOD", "FULL")]
        [InlineData("OMOD", "DESC")]
        [InlineData("CMPO", "FULL")]
        public void PlayerVisibleRecordsAreExtractedFromEmbeddedPlugins(string record, string sub)
        {
            Assert.True(RecordSubrecordRules.IsRelevantRecordType(record));
            Assert.True(RecordSubrecordRules.TryGetTextSourceKind(record, sub, "TestEditorId", out _));
        }

        [Theory]
        [InlineData("WOOP", "FULL")]
        [InlineData("LCTN", "EDID")]
        [InlineData("OMOD", "MODL")]
        public void TechnicalOrDragonFieldsStayExcluded(string record, string sub)
        {
            Assert.False(RecordSubrecordRules.TryGetTextSourceKind(record, sub, "TestEditorId", out _));
        }
    }
}
