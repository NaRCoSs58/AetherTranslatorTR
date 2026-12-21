using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    public class PexFileCodecTests
    {
        private readonly ITestOutputHelper _output;
        public PexFileCodecTests(ITestOutputHelper output) => _output = output;

        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        [Theory]
        [InlineData(true)]   // Skyrim: big-endian
        [InlineData(false)]  // Fallout 4: little-endian
        public void FindsOnlyPlayerVisibleLiterals(bool bigEndian)
        {
            var b = new PexBuilder(bigEndian);
            b.CallStatic("debug", "notification", Lit("Hello traveler"));
            b.CallStatic("debug", "trace", Lit("Hello traveler"));               // log only: neutral
            b.CallStatic("storageutil", "setintvalue", None(), Lit("MyKey"), Int(1)); // data key: risky
            b.StrCat("::temp0", Lit("You found "), Lit(" gold"));
            b.CallStatic("debug", "messagebox", Id("::temp0"));
            b.Assign("::temp1", Lit("Shared"));
            b.CallStatic("debug", "notification", Id("::temp1"));
            b.CmpEq("::temp2", Id("::temp1"), Lit("Shared"));                    // compared: risky
            b.CallStatic("debug", "notification", Lit("OnInit"));                // also a function name: structural
            b.CallMethod("AddTextOption", Id("self"), Lit("Enable feature"), Lit("On"), Int(0));
            b.CallMethod("AddToggleOption", Id("self"), Lit("$MCM_Key"), Int(0));  // SkyUI translation key: untouched

            var script = PexFileCodec.Read(b.Build());
            var analysis = PexFileCodec.Analyze(script, Utf8);

            var translatable = analysis.Translatable.Select(t => t.Text).OrderBy(t => t, StringComparer.Ordinal).ToList();
            Assert.Equal(new[] { "Enable feature", "Hello traveler", "On" }, translatable);
            // Concatenated fragments and translation keys are never auto-translated.
            Assert.Contains(analysis.SkippedRisky, t => t.Text == "You found ");
            Assert.Contains(analysis.SkippedRisky, t => t.Text == " gold");
            Assert.Contains(analysis.SkippedRisky, t => t.Text == "$MCM_Key");
            Assert.Contains(analysis.SkippedRisky, t => t.Text == "MyKey");
            Assert.Contains(analysis.SkippedRisky, t => t.Text == "Shared");
            Assert.DoesNotContain(analysis.Translatable, t => t.Text == "OnInit");
            Assert.Equal(bigEndian, script.IsBigEndian);
        }

        [Fact]
        public void ConcatenatedSentence_IsTranslatedAsTemplateAndSplitBack()
        {
            var b = new PexBuilder(bigEndian: true);
            b.StrCat("::temp0", Lit("Are you sure you want to delete "), Id("name"));
            b.StrCat("::temp1", Id("::temp0"), Lit("?"));
            b.CallMethod("ShowMessage", Id("self"), Id("::temp1"), Int(1));
            var script = PexFileCodec.Read(b.Build());
            var analysis = PexFileCodec.Analyze(script, Utf8);
            var tpl = Assert.Single(analysis.Templates);
            Assert.Equal("Are you sure you want to delete {0}?", tpl.Text);
            Assert.True(PexFileCodec.TrySplitTemplate(tpl.Parts, "{0} silinsin mi?", out var frags));
            byte[] patched = PexFileCodec.ApplyTranslations(script, frags, Utf8);
            var again = PexFileCodec.Read(patched);
            Assert.Equal("", again.GetString(tpl.Parts[0], Utf8));
            Assert.Equal(" silinsin mi?", again.GetString(tpl.Parts[2], Utf8));
            // Değişken sırası bozulursa bölünmez.
            Assert.False(PexFileCodec.TrySplitTemplate(new[] { 1, -1, 2, -1 }, "{1} ve {0}", out _));
        }

        [Fact]
        public void ColoredSentence_SplitsAroundUnchangedFontTags()
        {
            var parts = new[] { 1, 2, -1, 3 };
            var texts = new string?[] { "Love: ", "<font color='#FF5555'>", null, "</font>" };
            Assert.True(PexFileCodec.TrySplitTemplate(parts, texts, "Sevgi: <font color='#FF5555'>{0}</font>", out var f));
            Assert.Equal("Sevgi: ", f[1]);
            Assert.False(f.ContainsKey(2));
            Assert.False(f.ContainsKey(3));
            // Etiket kaybolduysa bölünmez.
            Assert.False(PexFileCodec.TrySplitTemplate(parts, texts, "Sevgi: {0}", out _));
        }

        [Fact]
        public void McmScript_PageNamesComparedInSameScript_AreTranslatable()
        {
            var b = new PexBuilder(bigEndian: true);
            b.CallStatic("ski_configbase", "noop", Lit("x"));                 // betik SKI_ConfigBase'e dayanıyor
            b.CmpEq("::temp0", Id("page"), Lit("Settings"));                   // OnPageReset: page == "Settings"
            b.CallStatic("storageutil", "setintvalue", None(), Lit("Debug"), Int(1)); // veri anahtarı: riskli kalır
            b.CmpEq("::temp1", Id("page"), Lit("Debug"));
            var analysis = PexFileCodec.Analyze(PexFileCodec.Read(b.Build()), Utf8);
            Assert.Contains(analysis.Translatable, t => t.Text == "Settings");
            Assert.DoesNotContain(analysis.Translatable, t => t.Text == "Debug");
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ApplyTranslations_RewritesOnlyTheStringTable(bool bigEndian)
        {
            var b = new PexBuilder(bigEndian);
            b.CallStatic("debug", "notification", Lit("Hello traveler"));
            b.CallStatic("storageutil", "setintvalue", None(), Lit("MyKey"), Int(1));
            byte[] original = b.Build();

            var script = PexFileCodec.Read(original);
            var analysis = PexFileCodec.Analyze(script, Utf8);
            int helloIdx = analysis.Translatable.Single(t => t.Text == "Hello traveler").Index;

            byte[] patched = PexFileCodec.ApplyTranslations(script,
                new Dictionary<int, string> { [helloIdx] = "Merhaba yolcu, şuraya bak: ığüşöç İĞÜŞÖÇ" }, Utf8);

            var reread = PexFileCodec.Read(patched);
            Assert.Equal("Merhaba yolcu, şuraya bak: ığüşöç İĞÜŞÖÇ", reread.GetString(helloIdx, Utf8));
            Assert.Equal("MyKey", reread.GetString(analysis.SkippedRisky.Single(t => t.Text == "MyKey").Index, Utf8));
            Assert.Equal(script.StringCount, reread.StringCount);

            // Header bytes and everything after the string table are byte-identical.
            Assert.Equal(original.Take(script.StringTableOffset), patched.Take(script.StringTableOffset));
            Assert.Equal(original.Skip(script.StringTableEnd), patched.Skip(reread.StringTableEnd));
        }

        [Fact]
        public void IdentityApplyReproducesTheExactFile()
        {
            var b = new PexBuilder(bigEndian: true);
            b.CallStatic("debug", "notification", Lit("Hello"));
            byte[] original = b.Build();
            var script = PexFileCodec.Read(original);
            Assert.Equal(original, PexFileCodec.ApplyTranslations(script, new Dictionary<int, string>(), Utf8));
        }

        [Fact]
        public void RejectsTranslationsForNonTranslatableIndices()
        {
            var b = new PexBuilder(bigEndian: true);
            b.CallStatic("storageutil", "setintvalue", None(), Lit("MyKey"), Int(1));
            var script = PexFileCodec.Read(b.Build());
            int keyIdx = PexFileCodec.Analyze(script, Utf8).SkippedRisky.Single().Index;

            Assert.Throws<InvalidOperationException>(() =>
                PexFileCodec.ApplyTranslations(script, new Dictionary<int, string> { [keyIdx] = "Anahtar" }, Utf8));
        }

        [Fact]
        public void InvalidOrTruncatedFilesAreRejected()
        {
            Assert.Throws<InvalidDataException>(() => PexFileCodec.Read(new byte[] { 1, 2, 3, 4, 5, 6 }));
            var b = new PexBuilder(bigEndian: true);
            b.CallStatic("debug", "notification", Lit("Hello"));
            byte[] full = b.Build();
            Assert.Throws<InvalidDataException>(() => PexFileCodec.Read(full.Take(full.Length - 3).ToArray()));
        }

        /// <summary>
        /// Real-file check: set AETHER_PEX_SAMPLES to a folder of extracted .pex files (e.g. unpacked with BSArch).
        /// Every file must parse, and an identity rewrite must be byte-identical. No-op when the variable is unset.
        /// </summary>
        [Fact]
        public void RealPexSamples_ParseAndRoundTrip()
        {
            string? dir = Environment.GetEnvironmentVariable("AETHER_PEX_SAMPLES");
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                _output.WriteLine("AETHER_PEX_SAMPLES not set; real-file check skipped.");
                return;
            }

            int files = 0, translatable = 0, risky = 0;
            var failures = new List<string>();
            foreach (string path in Directory.EnumerateFiles(dir, "*.pex", SearchOption.AllDirectories))
            {
                files++;
                try
                {
                    byte[] raw = File.ReadAllBytes(path);
                    var script = PexFileCodec.Read(raw);
                    Assert.Equal(raw, PexFileCodec.ApplyTranslations(script, new Dictionary<int, string>(), Utf8));
                    var a = PexFileCodec.Analyze(script, Utf8);
                    translatable += a.Translatable.Count; risky += a.SkippedRisky.Count;
                    foreach (var t in a.Translatable.Take(2))
                        _output.WriteLine($"{Path.GetFileName(path)} [{t.Index}] {t.Text}");
                    foreach (var t in a.SkippedRisky.Where(t => t.Text.Contains(' ') && t.Text.Length > 12).Take(2))
                        _output.WriteLine($"RISKY {Path.GetFileName(path)} [{t.Index}] {t.Text}");
                }
                catch (Exception ex) when (ex is InvalidDataException or Xunit.Sdk.XunitException)
                {
                    failures.Add($"{path}: {ex.Message}");
                }
            }
            _output.WriteLine($"files={files} translatable={translatable} risky={risky} failures={failures.Count}");
            foreach (string f in failures.Take(10)) _output.WriteLine("FAIL " + f);
            Assert.True(files > 0);
            Assert.Empty(failures);
        }

        /// <summary>
        /// Writes a translated synthetic Skyrim script to AETHER_PEX_EXPORT so an independent decompiler
        /// (Champollion) can confirm the rewritten file. No-op when the variable is unset.
        /// </summary>
        [Fact]
        public void ExportTranslatedSampleForExternalDecompiler()
        {
            string? dir = Environment.GetEnvironmentVariable("AETHER_PEX_EXPORT");
            if (string.IsNullOrWhiteSpace(dir)) return;
            Directory.CreateDirectory(dir);

            var b = new PexBuilder(bigEndian: true);
            b.CallStatic("debug", "notification", Lit("Hello traveler"));
            b.StrCat("::temp0", Lit("You found "), Lit(" gold"));
            b.CallStatic("debug", "messagebox", Id("::temp0"));
            b.CallStatic("storageutil", "setintvalue", None(), Lit("MyKey"), Int(1));
            var script = PexFileCodec.Read(b.Build());
            var tr = PexFileCodec.Analyze(script, Utf8).Translatable.ToDictionary(t => t.Index, t => t.Text switch
            {
                "Hello traveler" => "Merhaba yolcu",
                "You found " => "Şunu buldun: ",
                " gold" => " altın",
                _ => t.Text
            });
            File.WriteAllBytes(Path.Combine(dir, "MyScript_original.pex"), b.Build());
            File.WriteAllBytes(Path.Combine(dir, "MyScript.pex"), PexFileCodec.ApplyTranslations(script, tr, Utf8));
        }

        // ---------- synthetic .pex builder (one object, one state, one function) ----------

        /// <summary>Script with one player-visible literal ("Hello traveler") and one data key ("MyKey").</summary>
        internal static byte[] BuildSamplePex(bool bigEndian = true)
        {
            var b = new PexBuilder(bigEndian);
            b.CallStatic("debug", "notification", Lit("Hello traveler"));
            b.CallStatic("storageutil", "setintvalue", None(), Lit("MyKey"), Int(1));
            return b.Build();
        }

        private static PexArg None() => new(0, null, 0);
        private static PexArg Id(string name) => new(1, name, 0);
        private static PexArg Lit(string text) => new(2, text, 0);
        private static PexArg Int(int v) => new(3, null, v);

        private sealed record PexArg(byte Type, string? Text, int Int);

        private sealed class PexBuilder
        {
            private readonly bool _be;
            private readonly List<string> _strings = new();
            private readonly List<(byte Op, PexArg[] Args, PexArg[]? VarArgs)> _code = new();

            public PexBuilder(bool bigEndian)
            {
                _be = bigEndian;
                foreach (var s in new[] { "MyScript", "", "Form", "OnInit", "None", "::NoneVar", "self" })
                    Idx(s);
            }

            private int Idx(string s)
            {
                int i = _strings.IndexOf(s);
                if (i >= 0) return i;
                _strings.Add(s);
                return _strings.Count - 1;
            }

            public void CallStatic(string obj, string fn, params PexArg[] args) =>
                _code.Add((25, new[] { Id(obj), Id(fn), Id("::NoneVar") }, args));
            public void CallMethod(string fn, PexArg self, params PexArg[] args) =>
                _code.Add((23, new[] { Id(fn), self, Id("::NoneVar") }, args));
            public void StrCat(string dest, PexArg a, PexArg b) => _code.Add((27, new[] { Id(dest), a, b }, null));
            public void Assign(string dest, PexArg src) => _code.Add((13, new[] { Id(dest), src }, null));
            public void CmpEq(string dest, PexArg a, PexArg b) => _code.Add((15, new[] { Id(dest), a, b }, null));

            public byte[] Build()
            {
                // Register every string first so the table is complete before writing.
                foreach (var (_, args, varArgs) in _code)
                    foreach (var a in args.Concat(varArgs ?? Array.Empty<PexArg>()))
                        if (a.Text != null) Idx(a.Text);
                Idx("::temp0"); Idx("::temp1"); Idx("::temp2"); Idx("string"); Idx("bool");

                using var ms = new MemoryStream();
                if (_be) ms.Write(new byte[] { 0xFA, 0x57, 0xC0, 0xDE });
                else ms.Write(new byte[] { 0xDE, 0xC0, 0x57, 0xFA });
                ms.WriteByte(3); ms.WriteByte(_be ? (byte)2 : (byte)9);
                U16(ms, _be ? (ushort)1 : (ushort)2);
                ms.Write(new byte[8]);
                Str(ms, "MyScript.psc"); Str(ms, "user"); Str(ms, "pc");

                U16(ms, (ushort)_strings.Count);
                foreach (var s in _strings) Str(ms, s);

                ms.WriteByte(0);           // no debug info
                U16(ms, 0);                // user flags

                U16(ms, 1);                // objects
                U16(ms, (ushort)Idx("MyScript"));
                using var obj = new MemoryStream();
                U16(obj, (ushort)Idx("Form"));      // parent
                U16(obj, (ushort)Idx(""));          // doc
                if (!_be) obj.WriteByte(0);         // const
                U32(obj, 0);                        // user flags
                U16(obj, (ushort)Idx(""));          // auto state
                if (!_be) U16(obj, 0);              // struct infos
                U16(obj, 0);                        // variables
                U16(obj, 0);                        // properties
                U16(obj, 1);                        // states
                U16(obj, (ushort)Idx(""));          // state name (empty state)
                U16(obj, 1);                        // functions
                U16(obj, (ushort)Idx("OnInit"));
                U16(obj, (ushort)Idx("None"));      // return type
                U16(obj, (ushort)Idx(""));          // doc
                U32(obj, 0);
                obj.WriteByte(0);                   // flags
                U16(obj, 0);                        // params
                U16(obj, 3);                        // locals
                foreach (var (n, t) in new[] { ("::temp0", "string"), ("::temp1", "string"), ("::temp2", "bool") })
                { U16(obj, (ushort)Idx(n)); U16(obj, (ushort)Idx(t)); }
                U16(obj, (ushort)_code.Count);
                foreach (var (op, args, varArgs) in _code)
                {
                    obj.WriteByte(op);
                    foreach (var a in args) Val(obj, a);
                    if (varArgs != null)
                    {
                        Val(obj, Int(varArgs.Length));
                        foreach (var a in varArgs) Val(obj, a);
                    }
                }
                byte[] objBytes = obj.ToArray();
                U32(ms, (uint)objBytes.Length + 4);
                ms.Write(objBytes);
                return ms.ToArray();
            }

            private void Val(Stream s, PexArg a)
            {
                s.WriteByte(a.Type);
                switch (a.Type)
                {
                    case 1: case 2: U16(s, (ushort)Idx(a.Text!)); break;
                    case 3: U32(s, (uint)a.Int); break;
                }
            }

            private void U16(Stream s, ushort v)
            {
                var b = BitConverter.GetBytes(v);
                if (_be) Array.Reverse(b);
                s.Write(b);
            }

            private void U32(Stream s, uint v)
            {
                var b = BitConverter.GetBytes(v);
                if (_be) Array.Reverse(b);
                s.Write(b);
            }

            private void Str(Stream s, string v)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(v);
                U16(s, (ushort)bytes.Length);
                s.Write(bytes);
            }
        }
    }
}
