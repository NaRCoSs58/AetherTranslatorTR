using System;
using System.IO;
using System.Text;
using BethesdaTrTranslator.Core.Diagnostics;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public sealed class InterfaceTextCodecTests
{
    [Fact]
    public void InterfaceTranslate_ReplacesOnlyValueAndPreservesKeyTagsAndEscapedNewlines()
    {
        string source = "$KEY_HEALTH\tHealth <b>Current</b>\\nNext\r\n# keep this line\r\n$KEY_MAGICKA\tMagicka";
        byte[] bytes = new UnicodeEncoding(false, true).GetPreamble().Concat(new UnicodeEncoding(false, true).GetBytes(source)).ToArray();
        var document = InterfaceTextCodec.Read(bytes);
        int healthLine = Assert.Single(document.Lines, line => line.Key == "$KEY_HEALTH").Index;
        byte[] result = InterfaceTextCodec.Write(document, new Dictionary<int, string> { [healthLine] = "Can <b>Mevcut</b>\\nSonraki" });
        string decoded = new UnicodeEncoding(false, true, true).GetString(result, 2, result.Length - 2);

        Assert.StartsWith("\uFEFF$KEY_HEALTH\tCan <b>Mevcut</b>\\nSonraki\r\n# keep this line", decoded);
        Assert.Contains("$KEY_MAGICKA\tMagicka", decoded);
        Assert.True(result[0] == 0xFF && result[1] == 0xFE);
    }

    [Fact]
    public void InterfaceTranslate_RejectsOddUtf16ByteLength()
    {
        Assert.Throws<InvalidDataException>(() => InterfaceTextCodec.Read(new byte[] { 0xFF, 0xFE, 0x41 }));
    }

    [Fact]
    public void InterfaceTranslate_RequiresLittleEndianBom()
    {
        byte[] noBom = new UnicodeEncoding(false, false, true).GetBytes("$KEY\tValue");
        Assert.Throws<InvalidDataException>(() => InterfaceTextCodec.Read(noBom));
        Assert.Throws<InvalidDataException>(() => InterfaceTextCodec.Read(new byte[] { 0xFE, 0xFF, 0x00, 0x41 }));
    }

    [Fact]
    public void InterfaceTranslate_SanitizesControlCharactersAndKeepsEscapedNewlines()
    {
        string source = "$KEY\tOld\\nValue";
        var encoding = new UnicodeEncoding(false, true);
        byte[] bytes = encoding.GetPreamble().Concat(encoding.GetBytes(source)).ToArray();
        var document = InterfaceTextCodec.Read(bytes);
        byte[] result = InterfaceTextCodec.Write(document, new Dictionary<int, string> { [0] = "New\tLine\r\nSafe\\nNext" });
        string decoded = new UnicodeEncoding(false, true, true).GetString(result, 2, result.Length - 2);

        Assert.Contains("$KEY\tNew Line  Safe\\nNext", decoded);
        Assert.DoesNotContain("\r", decoded);
        Assert.DoesNotContain("\n", decoded);
    }

    [Fact]
    public void InterfaceTranslate_BrokenTagParityPreservesOriginalValue()
    {
        string source = "$KEY\tOpen <b>door</b>";
        var encoding = new UnicodeEncoding(false, true);
        byte[] bytes = encoding.GetPreamble().Concat(encoding.GetBytes(source)).ToArray();
        var document = InterfaceTextCodec.Read(bytes);
        byte[] result = InterfaceTextCodec.Write(document, new Dictionary<int, string> { [0] = "Aç <b>kapıyı</i>" });
        string decoded = new UnicodeEncoding(false, true, true).GetString(result, 2, result.Length - 2);

        Assert.Contains("$KEY\tOpen <b>door</b>", decoded);
        Assert.DoesNotContain("Aç <b>kapıyı</i>", decoded);
    }

    [Fact]
    public void TagProtector_PreservesLiteralEscapedNewLineAndInterfaceKeyTokens()
    {
        const string text = "Ready\\nNext <b>%s</b>";
        var masked = BethesdaTrTranslator.Core.Translation.TagProtector.Mask(text);
        string restored = BethesdaTrTranslator.Core.Translation.TagProtector.Restore(masked.MaskedText, masked.Tokens);
        Assert.True(BethesdaTrTranslator.Core.Translation.TagProtector.ValidateTagParity(text, restored));
        Assert.Contains("\\n", restored);
    }

    [Fact]
    public void CrashLogWriter_RecordsSourceAndFullExceptionInRequestedDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AetherCrashLogTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            Exception exception;
            try { throw new InvalidOperationException("test failure", new ArgumentException("inner")); }
            catch (Exception ex) { exception = ex; }
            string path = CrashLogWriter.TryWriteToDirectory(directory, exception, "unit-test")!;
            string log = File.ReadAllText(path);
            Assert.Contains("unit-test", log);
            Assert.Contains("InvalidOperationException: test failure", log);
            Assert.Contains("at ", log);
            Assert.Contains("ArgumentException: inner", log);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
