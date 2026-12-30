using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class Fo4PluginRuleTests
    {
        [Theory]
        [InlineData("TERM", "WNAM")]
        [InlineData("TERM", "ITXT")]
        [InlineData("TERM", "RNAM")]
        [InlineData("TERM", "BTXT")]
        [InlineData("NOTE", "FULL")]
        [InlineData("NOTE", "TNAM")]
        [InlineData("QUST", "NNAM")]
        [InlineData("QUST", "CNAM")]
        [InlineData("INFO", "NAM1")]
        [InlineData("INFO", "RNAM")]
        [InlineData("PERK", "DESC")]
        [InlineData("PERK", "EPF2")]
        [InlineData("OMOD", "DESC")]
        [InlineData("COBJ", "DESC")]
        [InlineData("CLFM", "FULL")]
        [InlineData("AMMO", "ONAM")]
        [InlineData("ACTI", "ATTX")]
        [InlineData("MESG", "ITXT")]
        [InlineData("NPC_", "FULL")]
        [InlineData("WEAP", "FULL")]
        public void Fo4TextSubrecordsAreTranslatable(string rec, string sub)
        {
            Assert.True(RecordSubrecordRules.IsRelevantRecordType(rec));
            Assert.True(RecordSubrecordRules.TryGetTextSourceKind(rec, sub, "Edid", out _));
        }

        [Theory]
        [InlineData("TERM", "EDID")]
        [InlineData("TERM", "MODL")]
        [InlineData("QUST", "VMAD")]
        [InlineData("COBJ", "CNAM")]
        [InlineData("COBJ", "FULL")]
        [InlineData("KYWD", "EDID")]
        [InlineData("ARMO", "RNAM")]
        [InlineData("ARMO", "ICON")]
        public void Fo4NonTextSubrecordsAreSkipped(string rec, string sub)
        {
            Assert.False(RecordSubrecordRules.TryGetTextSourceKind(rec, sub, "Edid", out _));
        }

        [Fact]
        public void Fo4EmbeddedPlugin_TranslatesTermCobjAndKeywordName_PreservesEslFlagFormIdAndEdid()
        {
            // 0x200 = ESL (light) flag, 0x1 = master; header version 0.95 as in Fallout 4 files.
            byte[] plugin = BuildPlugin(headerFlags: 0x201,
                Record("TERM", 0x00000801, Sub("EDID", Z("MyTerm")), Sub("FULL", Z("Terminal")), Sub("WNAM", Z("Welcome, Vault Dweller"))),
                Record("COBJ", 0x00000802, Sub("EDID", Z("co_Thing")), Sub("DESC", Z("A sturdy chair"))),
                Record("KYWD", 0x00000803, Sub("EDID", Z("KW_Chair")), Sub("FULL", Z("Keyword Name"))));
            string path = Path.Combine(Path.GetTempPath(), "fo4rule_" + Guid.NewGuid().ToString("N") + ".esl");
            File.WriteAllBytes(path, plugin);
            try
            {
                var utf8 = new UTF8Encoding(false);
                var ex = PluginRecordCodec.Extract(path, utf8, GameType.Fallout4);
                Assert.True(ex.Header.IsEslFlagged);
                Assert.False(ex.Header.IsLocalized);

                var map = ex.EmbeddedEntries.ToDictionary(e => e.RecordType + ":" + e.SubrecordType, e => e);
                Assert.True(map.ContainsKey("TERM:WNAM"));
                Assert.True(map.ContainsKey("COBJ:DESC"));
                Assert.True(map.ContainsKey("TERM:FULL"));
                // KYWD:FULL = silah/zırh tezgâhındaki yuva adı ("Barrel", "Grip"); oyuncu görür, çevrilir.
                Assert.Contains(ex.EmbeddedEntries, e => e.RecordType == "KYWD" && e.SubrecordType == "FULL");

                var tr = ex.EmbeddedEntries.ToDictionary(e => e.UniqueKey, e => "TR " + e.OriginalText);
                byte[] outBytes = PluginRecordCodec.ApplyEmbeddedTranslations(path, tr, utf8, GameType.Fallout4);

                // TES4 header (flags, version, masters) must be byte-identical.
                Assert.True(outBytes.AsSpan(0, 24).SequenceEqual(plugin.AsSpan(0, 24)));
                string outAscii = Encoding.UTF8.GetString(outBytes);
                Assert.Contains("TR Welcome, Vault Dweller", outAscii);
                Assert.Contains("TR A sturdy chair", outAscii);
                Assert.Contains("MyTerm", outAscii);
                Assert.Contains("KW_Chair", outAscii);
                Assert.Contains("TR Keyword Name", outAscii);
                Assert.DoesNotContain("TR MyTerm", outAscii);
                Assert.DoesNotContain("TR KW_Chair", outAscii);
            }
            finally { File.Delete(path); }
        }

        [Theory]
        [InlineData("RACE", "RNAM", new byte[] { 0x98, 0x79, 0x0B, 0x00 })]
        [InlineData("RACE", "RNAM", new byte[] { 0xF8, 0x31, 0x01, 0x00 })]
        [InlineData("LSCR", "TNAM", new byte[] { 0xF1, 0x3F, 0x21, 0x00 })]
        [InlineData("BOOK", "FULL", new byte[] { 0x40, 0xB5, 0x17, 0x00 })]
        [InlineData("BOOK", "FULL", new byte[] { 0xD0, 0x3A, 0x00, 0x02 })]
        public void RecordNumbersAreNeverRewrittenAsText(string record, string sub, byte[] number)
        {
            byte[] plugin = BuildPlugin(headerFlags: 0x1, Record(record, 0x00000801, Sub("EDID", Z("X")), Sub(sub, number)));
            string path = Path.Combine(Path.GetTempPath(), "num_" + Guid.NewGuid().ToString("N") + ".esp");
            File.WriteAllBytes(path, plugin);
            try
            {
                var utf8 = new UTF8Encoding(false);
                Assert.Empty(PluginRecordCodec.Extract(path, utf8, GameType.SkyrimSE).EmbeddedEntries);
                var forced = new Dictionary<string, string> { [PluginRecordCodec.BuildEmbeddedKey(Path.GetFileName(path), 0x801, record, sub, 0)] = "Ben" };
                if (record != "BOOK") forced.Clear();
                Assert.Equal(plugin, PluginRecordCodec.ApplyEmbeddedTranslations(path, forced, utf8, GameType.SkyrimSE));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void PerkPromptIsTranslated_ButPerkVariableNameIsNot()
        {
            byte[] plugin = BuildPlugin(headerFlags: 0x1,
                Record("PERK", 0x00000801, Sub("EDID", Z("P")),
                    Sub("EPFT", new byte[] { 6 }), Sub("EPFD", Z("bPerkQuickShot")),
                    Sub("EPFT", new byte[] { 7 }), Sub("EPFD", Z("Rip Heart Out"))));
            string path = Path.Combine(Path.GetTempPath(), "perk_" + Guid.NewGuid().ToString("N") + ".esp");
            File.WriteAllBytes(path, plugin);
            try
            {
                var utf8 = new UTF8Encoding(false);
                var entry = Assert.Single(PluginRecordCodec.Extract(path, utf8, GameType.SkyrimSE).EmbeddedEntries);
                Assert.Equal("Rip Heart Out", entry.OriginalText);
                string written = Encoding.UTF8.GetString(PluginRecordCodec.ApplyEmbeddedTranslations(path, new Dictionary<string, string> { [entry.UniqueKey] = "Kalbini Sök" }, utf8, GameType.SkyrimSE));
                Assert.Contains("Kalbini Sök", written);
                Assert.Contains("bPerkQuickShot", written);
                Assert.DoesNotContain("Rip Heart Out", written);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Fo4LocalizedPlugin_RecordsStringIdContext_NotEmbedded()
        {
            byte[] plugin = BuildPlugin(headerFlags: 0x81,
                Record("TERM", 0x00000801, Sub("EDID", Z("T")), Sub("WNAM", BitConverter.GetBytes(42u))),
                Record("COBJ", 0x00000802, Sub("EDID", Z("C")), Sub("DESC", BitConverter.GetBytes(43u))));
            string path = Path.Combine(Path.GetTempPath(), "fo4loc_" + Guid.NewGuid().ToString("N") + ".esm");
            File.WriteAllBytes(path, plugin);
            try
            {
                var ex = PluginRecordCodec.Extract(path, new UTF8Encoding(false), GameType.Fallout4);
                Assert.True(ex.Header.IsLocalized);
                Assert.Empty(ex.EmbeddedEntries);
                Assert.Contains(ex.LocalizedContexts.Keys, k => k.StringId == 42u);
                Assert.Contains(ex.LocalizedContexts.Keys, k => k.StringId == 43u);
            }
            finally { File.Delete(path); }
        }

        private static byte[] Z(string s) => Encoding.UTF8.GetBytes(s + "\0");

        private static byte[] Sub(string type, byte[] data)
        {
            var m = new MemoryStream();
            m.Write(Encoding.ASCII.GetBytes(type));
            m.Write(BitConverter.GetBytes((ushort)data.Length));
            m.Write(data);
            return m.ToArray();
        }

        private static byte[] Record(string type, uint formId, params byte[][] subs)
        {
            byte[] payload = subs.SelectMany(s => s).ToArray();
            return Header(type, (uint)payload.Length, 0, formId).Concat(payload).ToArray();
        }

        private static byte[] Header(string type, uint size, uint flags, uint formId)
        {
            var m = new MemoryStream();
            m.Write(Encoding.ASCII.GetBytes(type));
            m.Write(BitConverter.GetBytes(size));
            m.Write(BitConverter.GetBytes(flags));
            m.Write(BitConverter.GetBytes(formId));
            m.Write(BitConverter.GetBytes(0u));            // version control
            m.Write(BitConverter.GetBytes((ushort)131));   // form version
            m.Write(BitConverter.GetBytes((ushort)0));
            return m.ToArray();
        }

        private static byte[] BuildPlugin(uint headerFlags, params byte[][] records)
        {
            byte[] hedr = Sub("HEDR", BitConverter.GetBytes(0.95f).Concat(BitConverter.GetBytes(0u)).Concat(BitConverter.GetBytes(0x800u)).ToArray());
            byte[] tes4 = Header("TES4", (uint)hedr.Length, headerFlags, 0).Concat(hedr).ToArray();
            byte[] body = records.SelectMany(r => r).ToArray();
            var grup = new MemoryStream();
            grup.Write(Encoding.ASCII.GetBytes("GRUP"));
            grup.Write(BitConverter.GetBytes((uint)(24 + body.Length)));
            grup.Write(Encoding.ASCII.GetBytes("TERM"));
            grup.Write(BitConverter.GetBytes(0u));
            grup.Write(BitConverter.GetBytes(0u));
            grup.Write(BitConverter.GetBytes(0u));
            grup.Write(body);
            return tes4.Concat(grup.ToArray()).ToArray();
        }
    }
}
