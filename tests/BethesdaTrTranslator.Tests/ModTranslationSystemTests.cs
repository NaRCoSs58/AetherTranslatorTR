using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModTranslationSystemTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_modsys_" + Guid.NewGuid().ToString("N"));
        public ModTranslationSystemTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        // ------------------------------------------------------------ Snappy / LevelDB

        [Fact]
        public void Snappy_DecodesLiteralAndOverlappingCopy()
        {
            // "abc" literal + copy(len 9, offset 3) => "abcabcabcabc"
            byte[] compressed = { 12, 0x08, (byte)'a', (byte)'b', (byte)'c', 0x15, 3 };
            Assert.Equal("abcabcabcabc", Encoding.ASCII.GetString(SnappyDecoder.Decompress(compressed)));
        }

        [Fact]
        public void Snappy_RejectsCorruptInput()
        {
            Assert.Throws<InvalidDataException>(() => SnappyDecoder.Decompress(new byte[] { 5, 0x15, 9 }));
        }

        private static void Varint(List<byte> o, ulong v) { while (v >= 0x80) { o.Add((byte)(v | 0x80)); v >>= 7; } o.Add((byte)v); }

        private static byte[] Block(IEnumerable<(byte[] K, byte[] V)> entries)
        {
            var b = new List<byte>();
            foreach (var (k, v) in entries) { Varint(b, 0); Varint(b, (ulong)k.Length); Varint(b, (ulong)v.Length); b.AddRange(k); b.AddRange(v); }
            b.AddRange(BitConverter.GetBytes(0u)); // restart[0]
            b.AddRange(BitConverter.GetBytes(1u)); // num restarts
            return b.ToArray();
        }

        private static byte[] IKey(string key, ulong seq, byte type) =>
            Encoding.UTF8.GetBytes(key).Concat(BitConverter.GetBytes((seq << 8) | type)).ToArray();

        private static byte[] Table(params (string Key, ulong Seq, byte Type, string Value)[] rows)
        {
            var file = new List<byte>();
            byte[] data = Block(rows.Select(r => (IKey(r.Key, r.Seq, r.Type), Encoding.UTF8.GetBytes(r.Value))));
            int dataOff = 0; file.AddRange(data); file.Add(0); file.AddRange(new byte[4]);
            var handle = new List<byte>(); Varint(handle, (ulong)dataOff); Varint(handle, (ulong)data.Length);
            byte[] index = Block(new[] { (IKey("~", 0, 1), handle.ToArray()) });
            int idxOff = file.Count; file.AddRange(index); file.Add(0); file.AddRange(new byte[4]);
            int metaOff = file.Count; byte[] meta = Block(Array.Empty<(byte[], byte[])>()); file.AddRange(meta); file.Add(0); file.AddRange(new byte[4]);
            var footer = new List<byte>();
            Varint(footer, (ulong)metaOff); Varint(footer, (ulong)meta.Length); Varint(footer, (ulong)idxOff); Varint(footer, (ulong)index.Length);
            while (footer.Count < 40) footer.Add(0);
            footer.AddRange(BitConverter.GetBytes(0xdb4775248b80fb57UL));
            file.AddRange(footer);
            return file.ToArray();
        }

        private static byte[] Log(ulong seq, params (byte Type, string Key, string? Value)[] ops)
        {
            var batch = new List<byte>();
            batch.AddRange(BitConverter.GetBytes(seq)); batch.AddRange(BitConverter.GetBytes((uint)ops.Length));
            foreach (var (t, k, v) in ops)
            {
                batch.Add(t);
                var kb = Encoding.UTF8.GetBytes(k); Varint(batch, (ulong)kb.Length); batch.AddRange(kb);
                if (v != null) { var vb = Encoding.UTF8.GetBytes(v); Varint(batch, (ulong)vb.Length); batch.AddRange(vb); }
            }
            var rec = new List<byte>(new byte[4]);
            rec.AddRange(BitConverter.GetBytes((ushort)batch.Count)); rec.Add(1); rec.AddRange(batch);
            return rec.ToArray();
        }

        [Fact]
        public void LevelDb_NewestSequenceWins_AndLogDeletesKeys()
        {
            string db = Path.Combine(_root, "state.v2");
            Directory.CreateDirectory(db);
            File.WriteAllBytes(Path.Combine(db, "000005.ldb"), Table(
                ("a###name", 5, 1, "\"old\""),
                ("b###name", 6, 1, "\"keep\""),
                ("c###name", 7, 1, "\"gone\"")));
            File.WriteAllBytes(Path.Combine(db, "000009.log"), Log(20, (1, "a###name", "\"new\""), (0, "c###name", null)));

            var all = LevelDbReader.ReadAll(db);

            Assert.Equal("\"new\"", all["a###name"]);
            Assert.Equal("\"keep\"", all["b###name"]);
            Assert.False(all.ContainsKey("c###name"));
        }

        [Fact]
        public void VortexState_ParsesAttributesCategoryAndEnabledState()
        {
            string id = "Eternal Bond-168925-2-1-1768391736";
            string p = $"persistent###mods###skyrimse###{id}###";
            var raw = new Dictionary<string, string>
            {
                [p + "attributes###modName"] = "\"Eternal Bond - Infinite Weapon Charges\"",
                [p + "attributes###author"] = "\"DharusVI\"",
                [p + "attributes###version"] = "\"2.1\"",
                [p + "attributes###source"] = "\"nexus\"",
                [p + "attributes###category"] = "75",
                [p + "attributes###modId"] = "168925",
                [p + "attributes###shortDescription"] = "\"Forge a bond\"",
                [p + "installationPath"] = $"\"{id}\"",
                ["persistent###categories###skyrimse###75###name"] = "\"Magic - Spells & Enchantments\"",
                ["settings###profiles###lastActiveProfile###skyrimse"] = "\"prof1\"",
                [$"persistent###profiles###prof1###modState###{id}###enabled"] = "true",
            };

            var mods = VortexStateReader.Parse(raw, "skyrimse");
            Assert.Null(Assert.Single(mods.Values).Adult); // bilgi yok: bilinmiyor
            raw[p + "archiveId"] = "\"dl1\"";
            raw["persistent###downloads###files###dl1###modInfo###nexus###modInfo###contains_adult_content"] = "true";
            Assert.True(Assert.Single(VortexStateReader.Parse(raw, "skyrimse").Values).Adult);

            var m = Assert.Single(mods.Values);
            Assert.Equal("Eternal Bond - Infinite Weapon Charges", m.Name);
            Assert.Equal(168925, m.NexusModId);
            Assert.Equal(75, m.CategoryId);
            Assert.Equal("Magic - Spells & Enchantments", m.CategoryName);
            Assert.Equal("DharusVI", m.Author);
            Assert.True(m.Enabled);

            var meta = ModMetadata.Read(Path.Combine(_root, id), m);
            Assert.Equal("Nexus Mods", meta.SourceLabel);
            Assert.Equal("Büyü - Büyüler ve Efsunlar", meta.CategoryLabel);
            Assert.False(meta.CategoryIsGuess);
        }

        // ------------------------------------------------------------ metadata / decision

        [Theory]
        [InlineData("5x Quest Rewards And Gold 191059 1 2026-09-07T13-36Z yIjvuh7fY", 191059)]
        [InlineData("Collectibles Helper-130354-1-0-3-1743043259", 130354)]
        [InlineData("Address Library All in One (1.7.104.0) v13 32444 13 2026-08-27T15-29Z Ae46W7Fw2", 32444)]
        [InlineData("Infinite Ore Veins - SSE-2320-", 2320)]
        [InlineData("My Local Mod", 0)]
        public void NexusIdIsReadFromVortexFolderNames(string folder, int id) =>
            Assert.Equal(id, ModMetadata.NexusIdFromName(folder));

        [Fact]
        public void Language_EnglishTurkishAndNoText()
        {
            Assert.Equal(ModTextLanguage.English, ModTranslationAdvisor.Classify(new[] { "Burns the target for 5 points of fire damage.", "Red Eagle's Fury" }).Language);
            string tr = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes("Hedefi 5 puan ateş hasarıyla yakar."));
            string tr2 = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes("Kızıl Kartal'ın Öfkesi"));
            Assert.Equal(ModTextLanguage.Turkish, ModTranslationAdvisor.Classify(new[] { tr, tr2 }).Language);
            Assert.Equal(ModTextLanguage.NoText, ModTranslationAdvisor.Classify(Array.Empty<string>()).Language);
        }

        [Fact]
        public void Decision_SkipsFrameworksTranslationsAndPluginlessMods()
        {
            Assert.False(ModTranslationAdvisor.Decide(new ModMetadata { IsFramework = true, FrameworkReason = "skse" }).ShouldTranslate);
            Assert.False(ModTranslationAdvisor.Decide(new ModMetadata { IsTranslationMod = true, Reason = "türkçe" }).ShouldTranslate);
            var noPlugin = ModTranslationAdvisor.Decide(new ModMetadata { Name = "imGui Icons" });
            Assert.False(noPlugin.ShouldTranslate);
            Assert.Equal("EKLENTİ YOK", noPlugin.Verdict);
            Assert.False(ModTranslationAdvisor.Decide(new ModMetadata { PluginFiles = new[] { @"C:\x\_ResourcePack.esl" } }).ShouldTranslate);
            Assert.False(ModTranslationAdvisor.Decide(new ModMetadata { CategoryId = 82, CategoryLabel = "Modcu Kaynakları", PluginFiles = new[] { @"C:\x\a.esp" } }).ShouldTranslate);
        }

        [Fact]
        public void CategoryGuessIsMarkedAsGuess()
        {
            string dir = Path.Combine(_root, "mods", "Detect Aura Spell");
            Directory.CreateDirectory(dir);
            var meta = ModMetadata.Read(dir, null);
            Assert.True(meta.CategoryIsGuess);
            Assert.Equal(75, meta.CategoryId);
            Assert.False(meta.IsNonTextCategory); // a guess never blocks translation
        }

        // ------------------------------------------------------------ in-place writer

        [Fact]
        public void InPlace_BacksUpBeforeWriting_UpdatesIdenticalCopy_AndRestores()
        {
            string target = Path.Combine(_root, "mod", "Interface", "Translations", "Mod_english.txt");
            string copy = Path.Combine(_root, "staging", "Mod_english.txt");
            string output = Path.Combine(_root, "out", "Mod_english.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); Directory.CreateDirectory(Path.GetDirectoryName(copy)!); Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.WriteAllText(target, "$TYPE\tType");
            File.WriteAllText(copy, "$TYPE\tType");
            File.WriteAllText(output, "$TYPE\tTür");
            string backups = Path.Combine(_root, "backups");

            var r = ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = target, LinkedCopies = new[] { copy } } }, backups, null);

            Assert.Equal(2, r.Replaced);
            Assert.Equal("$TYPE\tTür", File.ReadAllText(target));
            Assert.Equal("$TYPE\tTür", File.ReadAllText(copy));
            Assert.Equal(2, Directory.GetFiles(r.BackupDirectory).Count(f => !f.EndsWith(ModInPlaceWriter.ManifestName)));

            var back = ModInPlaceWriter.Restore(ModInPlaceWriter.LatestBackup(backups)!);
            Assert.Equal(2, back.Replaced);
            Assert.Equal("$TYPE\tType", File.ReadAllText(target));
            Assert.Equal("$TYPE\tType", File.ReadAllText(copy));
        }

        [Fact]
        public void InPlace_CreatedFileIsRemovedOnRestore_AndChangedFilesAreLeftAlone()
        {
            string created = Path.Combine(_root, "data", "Interface", "Translations", "SkyUI_SE_english.txt");
            string output = Path.Combine(_root, "out2", "SkyUI_SE_english.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.WriteAllText(output, "$WGT\tAğırlık");
            string backups = Path.Combine(_root, "b2");

            var r = ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = created, AllowCreate = true } }, backups, null);
            Assert.Equal(1, r.Created);
            Assert.True(File.Exists(created));

            File.WriteAllText(created, "user edited");          // changed after our write → must not be deleted
            var back = ModInPlaceWriter.Restore(r.BackupDirectory);
            Assert.True(File.Exists(created));
            Assert.Equal(0, back.Replaced);
        }

        [Fact]
        public void InPlace_InvalidPluginIsNeverWritten()
        {
            string plugin = Path.Combine(_root, "m", "Mod.esp");
            string output = Path.Combine(_root, "o", "Mod.esp");
            Directory.CreateDirectory(Path.GetDirectoryName(plugin)!); Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.WriteAllBytes(plugin, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(output, Encoding.ASCII.GetBytes("not a plugin at all, definitely"));

            var r = ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = plugin, IsPlugin = true } }, Path.Combine(_root, "b3"), null);

            Assert.Equal(0, r.Replaced);
            Assert.Equal(1, r.Skipped);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(plugin));
        }
    }
}
