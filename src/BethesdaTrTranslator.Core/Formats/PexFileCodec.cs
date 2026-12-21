using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>A parsed compiled Papyrus script (.pex). Only the string table is ever rewritten.</summary>
    public sealed class PexScript
    {
        internal byte[] Raw { get; init; } = Array.Empty<byte>();
        internal List<byte[]> Strings { get; } = new();
        /// <summary>String-table indices referenced as names, identifiers, types, docs or debug data.</summary>
        internal HashSet<int> StructuralIndices { get; } = new();
        /// <summary>Indices used as string literal values (ValueType.String) anywhere in code or defaults.</summary>
        internal HashSet<int> LiteralIndices { get; } = new();
        /// <summary>Literals proven to reach a player-visible text parameter.</summary>
        internal HashSet<int> UiLiteralIndices { get; } = new();
        /// <summary>Literals that also reach a data sink (comparison, non-UI call, property, array, return...).</summary>
        internal HashSet<int> RiskyLiteralIndices { get; } = new();
        /// <summary>Yalnızca karşılaştırma (==) veya dizi elemanı olarak kullanılan sabitler. MCM betiğinde
        /// sayfa adları/menü seçenekleri böyledir: dizge tablosu paylaşıldığı için çevirisi betik içinde tutarlı kalır.</summary>
        internal HashSet<int> SoftLiteralIndices { get; } = new();
        public bool IsMcmScript { get; internal set; }
        /// <summary>Tanı: sabitin neden riskli sayıldığı (işlem kodu/çağrı adı).</summary>
        public Dictionary<int, string> RiskReasons { get; } = new();
        /// <summary>Birleştirmeyle (StrCat) kurulup oyuncuya gösterilen cümleler: sabit index ya da -1 (değişken).</summary>
        public List<int[]> RawTemplates { get; } = new();
        /// <summary>StrCat ile birleştirilen sabitler.</summary>
        internal HashSet<int> StrCatFragments { get; } = new();
        /// <summary>Doğrulanmış bir cümle şablonunun parçası olan sabitler (yalnızca şablon olarak çevrilir).</summary>
        internal HashSet<int> TemplateFragmentIndices { get; } = new();
        /// <summary>Doğrulanmış cümle şablonları.</summary>
        public List<int[]> Templates { get; } = new();
        /// <summary>Bu betikte bulunan, parametresini ekrana yazan fonksiyonlar (ad → parametre sıraları).</summary>
        public Dictionary<string, int[]> UiWrappers { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsBigEndian { get; init; }
        public ushort GameId { get; init; }
        public int StringTableOffset { get; internal set; }
        public int StringTableEnd { get; internal set; }
        public int StringCount => Strings.Count;

        public string GetString(int index, Encoding encoding) => encoding.GetString(Strings[index]);
    }

    public sealed class PexText
    {
        public int Index { get; init; }
        public string Text { get; init; } = string.Empty;
    }

    public sealed class PexTemplate
    {
        /// <summary>Sabit dizge index'i ya da -1 (değişken). Çeviri anahtarı olarak da kullanılır.</summary>
        public int[] Parts { get; init; } = Array.Empty<int>();
        /// <summary>"Remove {0} from the Ignore List?" biçiminde cümle.</summary>
        public string Text { get; init; } = string.Empty;
        public string Key => string.Join(",", Parts);
    }

    public sealed class PexAnalysis
    {
        /// <summary>Birleştirilerek gösterilen cümleler: bütün olarak çevrilip parçalara geri bölünür.</summary>
        public List<PexTemplate> Templates { get; } = new();
        /// <summary>Şablon parçaları tek başına (şablon bölünemezse yedek çeviri için).</summary>
        public List<PexText> TemplateFragments { get; } = new();
        public List<PexText> Translatable { get; } = new();
        /// <summary>String literals left untouched because they are not proven to be player-visible only.</summary>
        public List<PexText> SkippedRisky { get; } = new();
    }

    /// <summary>
    /// Reader/rewriter for compiled Papyrus scripts: Skyrim (big-endian, magic FA57C0DE) and
    /// Fallout 4 / 76 (little-endian, extra const/struct/debug fields). Layout follows Champollion's
    /// Pex::FileReader (github.com/Orvid/Champollion). Because code references strings by table index,
    /// translating = replacing table entries; every byte after the table is copied verbatim.
    /// </summary>
    public static class PexFileCodec
    {
        private const byte OpReturn = 26, OpCmpEq = 15, OpArraySetElement = 33, OpAssign = 13, OpCast = 14, OpCallMethod = 23, OpCallParent = 24, OpCallStatic = 25, OpStrCat = 27;

        // (fixed args, has varargs) per opcode, index = opcode (Champollion Instruction.cpp).
        private static readonly (int Args, bool VarArgs)[] OpInfo =
        {
            (0,false),(3,false),(3,false),(3,false),(3,false),(3,false),(3,false),(3,false),(3,false),(3,false),
            (2,false),(2,false),(2,false),(2,false),(2,false),(3,false),(3,false),(3,false),(3,false),(3,false),
            (1,false),(2,false),(2,false),(3,true),(2,true),(3,true),(1,false),(3,false),(3,false),(3,false),
            (2,false),(2,false),(3,false),(3,false),(4,false),(4,false),(3,false),(1,false),(3,false),(3,false),
            (5,false),(5,false),(3,false),(3,false),(1,false),(3,false),(1,false),(6,false),(0,true),(0,true),(1,true)
        };

        // Fixed-arg positions that are written (destinations), per opcode. Everything else is a read.
        private static readonly Dictionary<byte, int> DestArg = new()
        {
            [1] = 0, [2] = 0, [3] = 0, [4] = 0, [5] = 0, [6] = 0, [7] = 0, [8] = 0, [9] = 0, [10] = 0, [11] = 0, [12] = 0,
            [13] = 0, [14] = 0, [15] = 0, [16] = 0, [17] = 0, [18] = 0, [19] = 0, [23] = 2, [24] = 1, [25] = 2, [27] = 0,
            [28] = 2, [30] = 0, [31] = 0, [32] = 0, [34] = 1, [35] = 1, [36] = 0, [37] = 0, [38] = 0, [40] = 1, [41] = 1
        };

        // Player-visible text parameters (vararg positions). Static calls are keyed "object.function".
        private static readonly Dictionary<string, int[]> UiStaticCalls = new(StringComparer.OrdinalIgnoreCase)
        {
            ["debug.notification"] = new[] { 0 },
            ["debug.messagebox"] = new[] { 0 },
        };

        private static readonly Dictionary<string, int[]> UiMethodCalls = new(StringComparer.OrdinalIgnoreCase)
        {
            // SkyUI MCM (SKI_ConfigBase)
            ["AddHeaderOption"] = new[] { 0 },
            ["AddTextOption"] = new[] { 0, 1 },
            ["AddToggleOption"] = new[] { 0 },
            ["AddSliderOption"] = new[] { 0, 2 },
            ["AddMenuOption"] = new[] { 0, 1 },
            ["AddColorOption"] = new[] { 0 },
            ["AddKeyMapOption"] = new[] { 0 },
            ["AddInputOption"] = new[] { 0, 1 },
            ["SetInfoText"] = new[] { 0 },
            ["SetTextOptionValue"] = new[] { 1 },
            ["SetMenuOptionValue"] = new[] { 1 },
            ["SetInputOptionValue"] = new[] { 1 },
            ["SetSliderOptionValue"] = new[] { 2 },
            ["ShowMessage"] = new[] { 0, 2, 3 },
            ["SetTitleText"] = new[] { 0 },
            // ObjectReference / Actor
            ["SetDisplayName"] = new[] { 0 },
        };

        // Calls whose string arguments are harmless to translate (logging only).
        private static readonly HashSet<string> NeutralStaticCalls = new(StringComparer.OrdinalIgnoreCase)
        {
            "debug.trace", "debug.tracestack", "debug.traceuser", "debug.traceconditional", "debug.tracefunction"
        };

        private static Dictionary<string, int[]> s_externalWrappers = new(StringComparer.OrdinalIgnoreCase);
        private static readonly object s_wrapGate = new();

        /// <summary>
        /// Bir modun tüm betiklerinde, başka betikten çağrılan ekran-yazdırma fonksiyonlarını bulur
        /// (ör. FrameworkScript.UINotifyPlayer(msg) → Debug.Notification) ve sonraki Read çağrılarında kullanılmak üzere ayarlar.
        /// Tarama ve kurulum aynı küme ile çalışmalıdır (aynı süreçte, tarama önce).
        /// </summary>
        public static void PrepareCrossScriptWrappers(IEnumerable<byte[]> scripts)
        {
            var list = scripts.ToList();
            // Birikimli: aynı süreçte taranan tüm modların fonksiyonları tutulur; kurulumdaki yeniden okuma aynı sonucu verir.
            Dictionary<string, int[]> found;
            lock (s_wrapGate) found = new Dictionary<string, int[]>(s_externalWrappers, StringComparer.OrdinalIgnoreCase);
            for (int round = 0; round < 4; round++)
            {
                int before = found.Count;
                foreach (var raw in list)
                {
                    try { foreach (var kv in Read(raw).UiWrappers) found[kv.Key] = kv.Value; }
                    catch (InvalidDataException) { }
                }
                lock (s_wrapGate) s_externalWrappers = new Dictionary<string, int[]>(found, StringComparer.OrdinalIgnoreCase);
                if (found.Count == before) break;
            }
        }

        public static PexScript Read(byte[] raw)
        {
            try
            {
                return new Reader(raw).ReadScript();
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException or IndexOutOfRangeException or EndOfStreamException)
            {
                throw new InvalidDataException("Truncated or malformed .pex file.", ex);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex MarkupRx =
            new(@"^(\s*(<[^<>]*>|&[A-Za-z]+;|&#\d+;)\s*)+$", System.Text.RegularExpressions.RegexOptions.Compiled);
        /// <summary>Yalnızca biçim etiketi (renk/yazı tipi) ya da HTML varlığı içeren sabit: çevrilmez, aynen korunur.</summary>
        public static bool IsMarkup(string text) => text.Length > 0 && MarkupRx.IsMatch(text);

        // MCM menü/sayfa metni gibi görünen sabit: harf içerir, yol/anahtar/biçim kodu değildir.
        private static bool LooksLikeUiText(string t)
        {
            string s = t.Trim();
            if (s.Length < 2 || s.StartsWith('$')) return false;
            if (s.IndexOfAny(new[] { '\\', '/', '<', '>', '{', '}', '_', '=' }) >= 0) return false;
            int letters = 0; foreach (char c in s) if (char.IsLetter(c)) letters++;
            return letters >= 2 && char.IsUpper(s.First(char.IsLetter));
        }

        public static PexAnalysis Analyze(PexScript script, Encoding encoding)
        {
            var analysis = new PexAnalysis();
            foreach (int idx in script.LiteralIndices.OrderBy(i => i))
            {
                if (script.StructuralIndices.Contains(idx) || script.TemplateFragmentIndices.Contains(idx))
                    continue;
                string text = script.GetString(idx, encoding);
                if (string.IsNullOrWhiteSpace(text))
                    continue;
                var item = new PexText { Index = idx, Text = text };
                if (IsTranslatable(script, idx, encoding))
                    analysis.Translatable.Add(item);
                else
                    analysis.SkippedRisky.Add(item);
            }
            foreach (var parts in script.Templates)
            {
                var sb = new StringBuilder(); int v = 0;
                foreach (int p in parts) sb.Append(p < 0 ? "{" + v++ + "}" : script.GetString(p, encoding));
                analysis.Templates.Add(new PexTemplate { Parts = parts, Text = sb.ToString() });
            }
            foreach (int idx in script.TemplateFragmentIndices.OrderBy(i => i))
                analysis.TemplateFragments.Add(new PexText { Index = idx, Text = script.GetString(idx, encoding) });
            return analysis;
        }

        private static bool IsTranslatable(PexScript s, int idx, Encoding encoding)
        {
            bool ui = s.UiLiteralIndices.Contains(idx) || (s.IsMcmScript && s.SoftLiteralIndices.Contains(idx) && LooksLikeUiText(s.GetString(idx, encoding)));
            // MCM dışı betikte karşılaştırma/dizi kullanımı eskisi gibi risklidir (dış veriyle eşleşebilir).
            if (!s.IsMcmScript && s.SoftLiteralIndices.Contains(idx)) return false;
            if (!ui || s.RiskyLiteralIndices.Contains(idx) || s.StructuralIndices.Contains(idx))
                return false;
            // "$Key" literals are SkyUI translation keys resolved from Interface\Translations; edge
            // whitespace is lost by the translation pipeline and usually means concatenation.
            string text = s.GetString(idx, encoding);
            // Kenar boşlukları ("Added to leveled lists: " + ad) çeviri sonrası PatchInstaller'da aynen geri eklenir.
            return !text.StartsWith('$') && text.Trim().Length > 0;
        }

        /// <summary>
        /// Returns a new .pex with the given table entries replaced. Only indices reported as translatable by
        /// <see cref="Analyze"/> are accepted; anything else throws so script logic can never be altered.
        /// </summary>
        public static byte[] ApplyTranslations(PexScript script, IReadOnlyDictionary<int, string> translations, Encoding encoding)
        {
            foreach (int idx in translations.Keys)
            {
                if (idx < 0 || idx >= script.Strings.Count || !(IsTranslatable(script, idx, encoding) || script.TemplateFragmentIndices.Contains(idx)))
                    throw new InvalidOperationException($"String table entry {idx} is not a player-visible literal and must not be changed.");
            }

            using var ms = new MemoryStream(script.Raw.Length + 256);
            ms.Write(script.Raw, 0, script.StringTableOffset);
            WriteU16(ms, (ushort)script.Strings.Count, script.IsBigEndian);
            for (int i = 0; i < script.Strings.Count; i++)
            {
                byte[] bytes = translations.TryGetValue(i, out string? tr) ? encoding.GetBytes(tr) : script.Strings[i];
                if (bytes.Length > ushort.MaxValue)
                    throw new InvalidOperationException($"String table entry {i} exceeds 65535 bytes.");
                WriteU16(ms, (ushort)bytes.Length, script.IsBigEndian);
                ms.Write(bytes, 0, bytes.Length);
            }
            ms.Write(script.Raw, script.StringTableEnd, script.Raw.Length - script.StringTableEnd);
            return ms.ToArray();
        }

        /// <summary>
        /// Çevrilmiş şablonu ("{0} kişisini Yoksayma Listesinden çıkar?") sabit parçalara böler. Değişkenler
        /// aynı sırada kalmalı (bayt kodu sırayı değiştiremez). Renk/biçim etiketi parçaları aynen kalır;
        /// çeviride grubun başında/sonunda aynen bulunmaları gerekir. <paramref name="partTexts"/>: parça metinleri (değişken için null).
        /// </summary>
        public static bool TrySplitTemplate(IReadOnlyList<int> parts, IReadOnlyList<string?> partTexts, string translated, out Dictionary<int, string> fragments)
        {
            fragments = new Dictionary<int, string>();
            var ph = System.Text.RegularExpressions.Regex.Matches(translated, @"\{(\d+)\}");
            int vars = parts.Count(p => p < 0);
            if (ph.Count != vars) return false;
            for (int i = 0; i < ph.Count; i++) if (ph[i].Groups[1].Value != i.ToString()) return false;
            var segs = new List<string>(); int pos = 0;
            foreach (System.Text.RegularExpressions.Match m in ph) { segs.Add(translated.Substring(pos, m.Index - pos)); pos = m.Index + m.Length; }
            segs.Add(translated.Substring(pos));

            // Parçaları değişkenlere göre gruplara ayır: grup k = k. değişkenden önceki sabitler.
            var groups = new List<List<int>> { new() };
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] < 0) groups.Add(new List<int>());
                else groups[^1].Add(i);
            }
            for (int g = 0; g < groups.Count; g++)
            {
                string seg = segs[g];
                var items = groups[g];
                int textPos = items.FindIndex(i => !IsMarkup(partTexts[i] ?? ""));
                // Baştaki etiketler
                int lead = textPos < 0 ? items.Count : textPos;
                for (int k = 0; k < lead; k++)
                {
                    string m = partTexts[items[k]] ?? "";
                    int at = seg.IndexOf(m.Trim(), StringComparison.Ordinal);
                    if (at < 0 || seg.Substring(0, at).Trim().Length > 0 && textPos < 0) return false;
                    if (at < 0) return false;
                    if (textPos < 0) { seg = seg.Substring(at + m.Trim().Length); continue; }
                    if (seg.Substring(0, at).Trim().Length > 0) return false;
                    seg = seg.Substring(at + m.Trim().Length);
                }
                // Sondaki etiketler
                for (int k = items.Count - 1; k > textPos && textPos >= 0; k--)
                {
                    string m = (partTexts[items[k]] ?? "").Trim();
                    int at = seg.LastIndexOf(m, StringComparison.Ordinal);
                    if (at < 0 || seg.Substring(at + m.Length).Trim().Length > 0) return false;
                    seg = seg.Substring(0, at);
                }
                if (textPos < 0) { if (seg.Trim().Length > 0) return false; continue; }
                string original = partTexts[items[textPos]] ?? "";
                // Etiket kenarındaki boşlukları özgün parçadaki gibi koru.
                if (lead > 0 && !original.StartsWith(' ')) seg = seg.TrimStart();
                if (textPos < items.Count - 1 && !original.EndsWith(' ')) seg = seg.TrimEnd();
                fragments[parts[items[textPos]]] = seg;
            }
            return true;
        }

        /// <summary>Geriye dönük: etiket parçası olmayan şablonlar için.</summary>
        public static bool TrySplitTemplate(IReadOnlyList<int> parts, string translated, out Dictionary<int, string> fragments) =>
            TrySplitTemplate(parts, parts.Select(p => p < 0 ? null : "x").ToList(), translated, out fragments);
        private static void WriteU16(Stream s, ushort v, bool bigEndian)
        {
            if (bigEndian) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
            else { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }
        }

        private readonly struct Value
        {
            public readonly byte Type;
            public readonly int Index; // string index for Identifier/String
            public readonly int Int;
            public Value(byte type, int index, int i) { Type = type; Index = index; Int = i; }
            public bool IsLiteral => Type == 2;
            public bool IsIdentifier => Type == 1;
        }

        private sealed class Reader
        {
            private readonly byte[] _b;
            private int _p;
            private bool _be;
            private PexScript _s = null!;

            public Reader(byte[] raw)
            {
                _b = raw;
                lock (s_wrapGate) foreach (var kv in s_externalWrappers) _wrappers[kv.Key] = kv.Value;
            }

            public PexScript ReadScript()
            {
                if (_b.Length < 4) throw new InvalidDataException("File too small for a .pex header.");
                if (_b[0] == 0xFA && _b[1] == 0x57 && _b[2] == 0xC0 && _b[3] == 0xDE) _be = true;
                else if (_b[0] == 0xDE && _b[1] == 0xC0 && _b[2] == 0x57 && _b[3] == 0xFA) _be = false;
                else throw new InvalidDataException("Not a compiled Papyrus script (bad magic).");
                _p = 4;
                _p += 2;                    // major, minor
                ushort gameId = U16();
                _p += 8;                    // compilation time
                SkipString(); SkipString(); SkipString(); // source, user, computer

                _s = new PexScript { Raw = _b, IsBigEndian = _be, GameId = gameId, StringTableOffset = _p };
                int count = U16();
                for (int i = 0; i < count; i++)
                {
                    int len = U16();
                    _s.Strings.Add(Bytes(len));
                }
                _s.StringTableEnd = _p;

                ReadDebugInfo();
                int flagCount = U16();
                for (int i = 0; i < flagCount; i++) { Name(); _p += 1; }

                int objects = U16();
                for (int i = 0; i < objects; i++) ReadObject();

                if (_p != _b.Length)
                    throw new InvalidDataException($"Unexpected trailing data at offset {_p} (file length {_b.Length}).");
                AnalyzeFunctions();
                foreach (var fn in _fns.Where(f => f.Name >= 0))
                    if (_wrappers.TryGetValue(Text(fn.Name), out var w)) _s.UiWrappers[Text(fn.Name)] = w;
                ValidateTemplates();
                _s.IsMcmScript = _s.Strings.Any(b => Encoding.ASCII.GetString(b).Equals("SKI_ConfigBase", StringComparison.OrdinalIgnoreCase));
                return _s;
            }

            private void ReadDebugInfo()
            {
                if (U8() == 0) return;
                _p += 8; // modification time
                int fnCount = U16();
                for (int i = 0; i < fnCount; i++)
                {
                    Name(); Name(); Name();
                    _p += 1; // function type
                    int lines = U16();
                    _p += lines * 2;
                }
                if (_be) return;
                int groups = U16();
                for (int i = 0; i < groups; i++)
                {
                    Name(); Name(); Name();
                    _p += 4;
                    int n = U16();
                    for (int j = 0; j < n; j++) Name();
                }
                int orders = U16();
                for (int i = 0; i < orders; i++)
                {
                    Name(); Name();
                    int n = U16();
                    for (int j = 0; j < n; j++) Name();
                }
            }

            private void ReadObject()
            {
                Name();
                _p += 4;                     // object data size
                Name(); Name();              // parent, doc
                if (!_be) _p += 1;           // const
                _p += 4;                     // user flags
                Name();                      // auto state
                if (!_be)
                {
                    int structs = U16();
                    for (int i = 0; i < structs; i++)
                    {
                        Name();
                        int members = U16();
                        for (int j = 0; j < members; j++)
                        {
                            Name(); Name(); _p += 4; DefaultValue(); _p += 1; Name();
                        }
                    }
                }
                int vars = U16();
                for (int i = 0; i < vars; i++)
                {
                    Name(); Name(); _p += 4; DefaultValue();
                    if (!_be) _p += 1;
                }
                if (!_be && _s.GameId == 4)
                {
                    int guards = U16();
                    for (int i = 0; i < guards; i++) Name();
                }
                int props = U16();
                for (int i = 0; i < props; i++)
                {
                    Name(); Name(); Name(); _p += 4;
                    byte flags = U8();
                    if ((flags & 4) != 0) Name();
                    else
                    {
                        if ((flags & 1) != 0) ReadFunction();
                        if ((flags & 2) != 0) ReadFunction();
                    }
                }
                int states = U16();
                for (int i = 0; i < states; i++)
                {
                    Name();
                    int fns = U16();
                    for (int j = 0; j < fns; j++) { int fn = Index(); _s.StructuralIndices.Add(fn); ReadFunction(fn); }
                }
                if (!_be && _s.GameId == 3)
                {
                    // Fallout 76 (v3.15): trailing per-object list of state names (u16 count + u16 indices).
                    // Not in Champollion 1.3.2; derived from 7,308 shipped client scripts, all consumed exactly.
                    int extra = U16();
                    for (int i = 0; i < extra; i++) Name();
                }
            }

            private sealed class FnBody
            {
                public int Name = -1;
                public List<int> Params = new();
                public List<(byte Op, Value[] Args, Value[] VarArgs)> Ins = new();
            }
            private readonly List<FnBody> _fns = new();

            private void ReadFunction(int nameIdx = -1)
            {
                var body = new FnBody { Name = nameIdx };
                _fns.Add(body);
                Name(); Name(); _p += 4; _p += 1; // return type, doc, user flags, flags
                int pars = U16();
                for (int i = 0; i < pars; i++) { int pn = Index(); _s.StructuralIndices.Add(pn); body.Params.Add(pn); Name(); }
                int locals = U16();
                for (int i = 0; i < locals; i++) { Name(); Name(); }

                int count = U16();
                for (int n = 0; n < count; n++)
                {
                    byte op = U8();
                    if (op >= OpInfo.Length) throw new InvalidDataException($"Invalid opcode 0x{op:X2}.");
                    var (argCount, hasVarArgs) = OpInfo[op];
                    var args = new Value[argCount];
                    for (int i = 0; i < argCount; i++) args[i] = ReadValue();
                    Value[] varArgs = Array.Empty<Value>();
                    if (hasVarArgs)
                    {
                        var c = ReadValue();
                        if (c.Type != 3 || c.Int < 0) throw new InvalidDataException("Invalid vararg count.");
                        varArgs = new Value[c.Int];
                        for (int i = 0; i < c.Int; i++) varArgs[i] = ReadValue();
                    }
                    body.Ins.Add((op, args, varArgs));
                }
            }

            // Betik içi fonksiyonlar: parametresini ekrana yazan "sarmalayıcılar" (ör. UINotifyPlayer(msg) → Debug.Notification)
            // ve döndürdüğü sabitler. Önce bunlar bulunur (sabit nokta), sonra asıl izleme yapılır.
            private readonly Dictionary<string, int[]> _wrappers = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, HashSet<int>> _returns = new(StringComparer.OrdinalIgnoreCase);
            private bool _dry;
            private HashSet<int> _dryUi = new(), _dryRet = new();

            private void AnalyzeFunctions()
            {
                _dry = true;
                for (int round = 0; round < 6; round++)
                {
                    bool changed = false;
                    foreach (var fn in _fns.Where(f => f.Name >= 0))
                    {
                        _dryUi = new HashSet<int>(); _dryRet = new HashSet<int>();
                        var flow = new Dictionary<int, HashSet<int>>(); _parts.Clear();
                        for (int i = 0; i < fn.Params.Count; i++) flow[fn.Params[i]] = new HashSet<int> { -(1000 + i) };
                        foreach (var (op, args, va) in fn.Ins) Track(op, args, va, flow);
                        string name = Text(fn.Name);
                        if (_dryUi.Count > 0)
                        {
                            var arr = _dryUi.OrderBy(x => x).ToArray();
                            if (!_wrappers.TryGetValue(name, out var old) || !old.SequenceEqual(arr)) { _wrappers[name] = arr; changed = true; }
                        }
                        if (_dryRet.Count > 0 && (!_returns.TryGetValue(name, out var oldR) || !oldR.SetEquals(_dryRet))) { _returns[name] = _dryRet; changed = true; }
                    }
                    if (!changed) break;
                }
                _dry = false;
                foreach (var fn in _fns)
                {
                    var flow = new Dictionary<int, HashSet<int>>(); _parts.Clear();
                    foreach (var (op, args, va) in fn.Ins) Track(op, args, va, flow);
                }
            }

            private readonly Dictionary<int, List<int>> _parts = new();

            private List<int> Parts(Value v) =>
                v.IsLiteral ? new List<int> { v.Index }
                : v.IsIdentifier && _parts.TryGetValue(v.Index, out var p) ? new List<int>(p) : new List<int> { -1 };

            private void Track(byte op, Value[] args, Value[] varArgs, Dictionary<int, HashSet<int>> flow)
            {
                HashSet<int> Carried(Value v)
                {
                    if (v.IsLiteral) return new HashSet<int> { v.Index };
                    if (v.IsIdentifier && flow.TryGetValue(v.Index, out var set)) return set;
                    return new HashSet<int>();
                }

                if (op == OpAssign || op == OpCast)
                {
                    flow[args[0].Index] = new HashSet<int>(Carried(args[1]));
                    if (args[1].IsIdentifier && _parts.TryGetValue(args[1].Index, out var cp)) _parts[args[0].Index] = new List<int>(cp);
                    else _parts.Remove(args[0].Index);
                    return;
                }
                if (op == OpStrCat)
                {
                    // Sentence fragments ("You found " + n + " gold") cannot be translated one piece at a time:
                    // Turkish word order differs and edge spaces would be lost. They stay English until a
                    // sentence-level rewrite exists, and are listed in SkippedRisky.
                    var set = new HashSet<int>(Carried(args[1]));
                    set.UnionWith(Carried(args[2]));
                    // İstisna: "Etiket: " + değer kalıbı (ör. "Added to leveled lists: " + ad). Sözcük sırası
                    // değişmediği için etiket parçası tek başına güvenle çevrilir; kenar boşluğu geri eklenir.
                    // Riskli sayılması şablon doğrulamasına (ReadScript sonu) ertelenir.
                    if (!_dry) _s.StrCatFragments.UnionWith(set.Where(x => x >= 0));
                    flow[args[0].Index] = set;
                    var joined = Parts(args[1]); joined.AddRange(Parts(args[2]));
                    _parts[args[0].Index] = joined;
                    return;
                }

                // == karşılaştırması ve dizi elemanı ataması: "yumuşak" kullanım (yalnızca MCM betiğinde çevrilir).
                if (op == OpCmpEq)
                {
                    if (!_dry) { _s.SoftLiteralIndices.UnionWith(Carried(args[1]).Where(x => x >= 0)); _s.SoftLiteralIndices.UnionWith(Carried(args[2]).Where(x => x >= 0)); }
                    if (args[0].IsIdentifier) flow.Remove(args[0].Index);
                    return;
                }
                if (op == OpArraySetElement)
                {
                    if (!_dry) { _s.SoftLiteralIndices.UnionWith(Carried(args[2]).Where(x => x >= 0)); _s.RiskyLiteralIndices.UnionWith(Carried(args[1]).Where(x => x >= 0)); }
                    return;
                }
                if (op == OpReturn)
                {
                    // Döndürülen sabit: kullanım yeri çağıranda izlenir (çağrı sonucu değişkene akar).
                    if (_dry) _dryRet.UnionWith(Carried(args[0]).Where(x => x >= 0));
                    return;
                }

                int[]? uiParams = null;
                bool neutral = false;
                if (op == OpCallStatic && args[0].IsIdentifier && args[1].IsIdentifier)
                {
                    string key = Text(args[0].Index) + "." + Text(args[1].Index);
                    UiStaticCalls.TryGetValue(key, out uiParams);
                    neutral = NeutralStaticCalls.Contains(key);
                }
                else if ((op == OpCallMethod || op == OpCallParent) && args[0].IsIdentifier)
                {
                    UiMethodCalls.TryGetValue(Text(args[0].Index), out uiParams);
                }
                string? callee = op == OpCallStatic && args[1].IsIdentifier ? Text(args[1].Index)
                    : (op == OpCallMethod || op == OpCallParent) && args[0].IsIdentifier ? Text(args[0].Index) : null;
                if (callee != null && _wrappers.TryGetValue(callee, out var wrap))
                    uiParams = uiParams == null ? wrap : uiParams.Union(wrap).ToArray();

                for (int i = 0; i < varArgs.Length; i++)
                {
                    var carried = Carried(varArgs[i]);
                    if (carried.Count == 0 || neutral) continue;
                    if (uiParams != null && Array.IndexOf(uiParams, i) >= 0)
                    {
                        if (_dry) { foreach (int c in carried) if (c <= -1000) _dryUi.Add(-c - 1000); continue; }
                        _s.UiLiteralIndices.UnionWith(carried);
                        if (varArgs[i].IsIdentifier && _parts.TryGetValue(varArgs[i].Index, out var tp)) _s.RawTemplates.Add(tp.ToArray());
                    }
                    else if (_dry) continue;
                    else { _s.RiskyLiteralIndices.UnionWith(carried); foreach (int c in carried) _s.RiskReasons.TryAdd(c, "call:" + (args[0].IsIdentifier ? Text(args[op == OpCallStatic ? 1 : 0].Index) : op.ToString()) + "#" + i); }
                }

                int dest = DestArg.TryGetValue(op, out int d) ? d : -1;
                for (int i = 0; i < args.Length; i++)
                {
                    if (i == dest) continue;
                    if ((op == OpCallMethod || op == OpCallParent || op == OpCallStatic) && i <= 1) continue; // names/self
                    if (!_dry) _s.RiskyLiteralIndices.UnionWith(Carried(args[i]).Where(x => x >= 0));
                }
                if (dest >= 0 && args[dest].IsIdentifier)
                {
                    flow.Remove(args[dest].Index); _parts.Remove(args[dest].Index);
                    // Betik içi fonksiyonun döndürdüğü sabitler çağrı sonucuna akar.
                    if (callee != null && _returns.TryGetValue(callee, out var rets)) flow[args[dest].Index] = new HashSet<int>(rets);
                } // overwritten by a non-literal result
            }

            private string Text(int index) => Encoding.ASCII.GetString(_s.Strings[index]);

            /// <summary>
            /// Şablon doğrulaması: her sabit parça tek bir cümleye aittir, başka yerde veri olarak kullanılmaz,
            /// iki sabit yan yana gelmez ve en az bir değişken vardır. Geçemeyen birleştirme parçaları eskisi gibi riskli kalır.
            /// </summary>
            private void ValidateTemplates()
            {
                var unique = _s.RawTemplates.GroupBy(p => string.Join(",", p)).Select(g => g.First()).ToList();
                foreach (var p in unique)
                {
                    bool ok = p.Any(x => x < 0) && p.Any(x => x >= 0 && !IsMarkup(Text(x)) && Text(x).Any(char.IsLetter));
                    int textInGroup = 0;
                    for (int i = 0; ok && i < p.Length; i++)
                    {
                        if (p[i] < 0) { textInGroup = 0; continue; }
                        if (IsMarkup(Text(p[i]))) continue; // <font ...>, </font>, &amp; : aynen kalır
                        // Değişkenler arasındaki grupta en fazla bir metin parçası olabilir (bölünebilmesi için).
                        if (++textInGroup > 1 || _s.RiskyLiteralIndices.Contains(p[i]) || _s.SoftLiteralIndices.Contains(p[i])
                            || _s.StructuralIndices.Contains(p[i]) || Text(p[i]).Contains('$')) ok = false;
                    }
                    if (!ok) continue;
                    _s.Templates.Add(p);
                    foreach (int x in p.Where(x => x >= 0 && !IsMarkup(Text(x)))) _s.TemplateFragmentIndices.Add(x);
                }                foreach (int idx in _s.StrCatFragments)
                    if (!_s.TemplateFragmentIndices.Contains(idx) && !IsLabelFragment(idx)) _s.RiskyLiteralIndices.Add(idx);
            }

            private bool IsLabelFragment(int index)
            {
                if (!_s.LiteralIndices.Contains(index)) return false;
                string t = Text(index).Trim();
                if (t.Length < 4 || !t.EndsWith(':')) return false;
                if (t.IndexOfAny(new[] { '%', '{', '}', '<', '>', '[', ']', '$', '\\', '/' }) >= 0) return false;
                int letters = 0;
                foreach (char c in t) if (char.IsLetter(c)) letters++;
                return letters >= 3;
            }

            private Value ReadValue()
            {
                byte type = U8();
                switch (type)
                {
                    case 0: return new Value(0, -1, 0);
                    case 1: { int i = Index(); _s.StructuralIndices.Add(i); return new Value(1, i, 0); }
                    case 2: { int i = Index(); _s.LiteralIndices.Add(i); return new Value(2, i, 0); }
                    case 3: return new Value(3, -1, (int)U32());
                    case 4: _p += 4; return new Value(4, -1, 0);
                    case 5: _p += 1; return new Value(5, -1, 0);
                    default: throw new InvalidDataException($"Invalid value type {type}.");
                }
            }

            /// <summary>Default values of variables/struct members: a literal there is data, never UI text.</summary>
            private void DefaultValue()
            {
                var v = ReadValue();
                if (v.IsLiteral) _s.RiskyLiteralIndices.Add(v.Index);
            }

            private void Name() => _s.StructuralIndices.Add(Index());

            private int Index()
            {
                int i = U16();
                if (i >= _s.Strings.Count) throw new InvalidDataException($"String index {i} out of range.");
                return i;
            }

            private void SkipString() { int len = U16(); Need(len); _p += len; }

            private byte[] Bytes(int len)
            {
                Need(len);
                var r = new byte[len];
                Buffer.BlockCopy(_b, _p, r, 0, len);
                _p += len;
                return r;
            }

            private void Need(int n)
            {
                if (n < 0 || _p + n > _b.Length) throw new InvalidDataException("Truncated .pex file.");
            }

            private byte U8() { Need(1); return _b[_p++]; }

            private ushort U16()
            {
                Need(2);
                ushort v = _be ? (ushort)((_b[_p] << 8) | _b[_p + 1]) : (ushort)(_b[_p] | (_b[_p + 1] << 8));
                _p += 2;
                return v;
            }

            private uint U32()
            {
                Need(4);
                uint v = _be
                    ? (uint)((_b[_p] << 24) | (_b[_p + 1] << 16) | (_b[_p + 2] << 8) | _b[_p + 3])
                    : (uint)(_b[_p] | (_b[_p + 1] << 8) | (_b[_p + 2] << 16) | (_b[_p + 3] << 24));
                _p += 4;
                return v;
            }
        }
    }
}
