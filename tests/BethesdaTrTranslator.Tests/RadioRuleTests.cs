using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class RadioRuleTests
    {
        [Theory]
        [InlineData("ACTI", "FULL")]
        [InlineData("TACT", "FULL")]
        [InlineData("DIAL", "FULL")]
        [InlineData("INFO", "NAM1")]
        [InlineData("MESG", "DESC")]
        [InlineData("MESG", "FULL")]
        public void RadioTextSubrecordsAreTranslated(string rec, string sub)
        {
            Assert.True(RecordSubrecordRules.TryGetTextSourceKind(rec, sub, null, out _));
        }

        [Theory]
        [InlineData("SOUN", "FULL")]
        [InlineData("SNDR", "FULL")]
        [InlineData("MUST", "CNAM")]
        [InlineData("MUSC", "FNAM")]
        [InlineData("ACTI", "RADR")]
        [InlineData("SOUN", "EDID")]
        public void AudioAndRadioDataAreNotTranslated(string rec, string sub)
        {
            Assert.False(RecordSubrecordRules.TryGetTextSourceKind(rec, sub, null, out _));
        }

        [Theory]
        [InlineData("Sound\\Voice\\Radio\\song01.wav", true)]
        [InlineData("music\\radio\\a.xwm", true)]
        [InlineData("Galaxy News Radio", false)]
        [InlineData("", false)]
        public void AudioPathDetection(string s, bool expected)
        {
            Assert.Equal(expected, RadioTextRules.LooksLikeAudioPath(s));
        }

        [Fact]
        public void AudioRecordTypes()
        {
            Assert.True(RadioTextRules.IsAudioRecord("MUST"));
            Assert.False(RadioTextRules.IsAudioRecord("INFO"));
            Assert.True(RadioTextRules.IsNonTextRadioSubrecord("ACTI", "RADR"));
        }
    }
}
