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

        public bool IsBigEndian { get; init; }
        public ushort GameId { get; init; }
        public int StringTableOffset { get; internal set; }
        public int StringTableEnd { get; internal set; }
        public int StringCount => Strings.Count;

        public string GetString(int index, Encoding encoding) => LenientUtf8.Decode(encoding, Strings[index], 0, Strings[index].Length);
    }

    public sealed class PexText
    {
        public int Index { get; init; }
        public string Text { get; init; } = string.Empty;
    }

    public sealed class PexAnalysis
    {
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
        private const byte OpAssign = 13, OpCast = 14, OpCallMethod = 23, OpCallParent = 24, OpCallStatic = 25, OpStrCat = 27,
            OpNot = 10, OpCmpEq = 15, OpJumpTrue = 21, OpJumpFalse = 22, OpReturn = 26, OpPropGet = 28, OpArrayCreate = 30, OpArrayLength = 31, OpArrayGet = 32, OpArraySet = 33;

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
            ["SetMenuDialogOptions"] = new[] { 0 },
            // SkyUI MCM, durum adıyla çalışan sürümler: ilk parametre durum adıdır, çevrilmez.
            ["AddTextOptionST"] = new[] { 1, 2 },
            ["AddToggleOptionST"] = new[] { 1 },
            ["AddSliderOptionST"] = new[] { 1, 3 },
            ["AddMenuOptionST"] = new[] { 1, 2 },
            ["AddColorOptionST"] = new[] { 1 },
            ["AddKeyMapOptionST"] = new[] { 1 },
            ["AddInputOptionST"] = new[] { 1, 2 },
            ["SetTextOptionValueST"] = new[] { 0 },
            ["SetMenuOptionValueST"] = new[] { 0 },
            ["SetInputOptionValueST"] = new[] { 0 },
            ["SetSliderOptionValueST"] = new[] { 1 },
            // UILib / UIExtensions liste ve yazı pencereleri
            ["ShowList"] = new[] { 0, 1 },
            ["ShowTextInput"] = new[] { 0 },
            ["AddEntryItem"] = new[] { 0 },
            // Nether's Follower Framework bildirimi
            ["UINotifyPlayer"] = new[] { 0 },
            // ObjectReference / Actor
            ["SetDisplayName"] = new[] { 0 },
        };

        // Calls whose string arguments are harmless to translate (logging only).
        private static readonly HashSet<string> NeutralStaticCalls = new(StringComparer.OrdinalIgnoreCase)
        {
            "debug.trace", "debug.tracestack", "debug.traceuser", "debug.traceconditional", "debug.tracefunction"
        };

        // Dönen metni doğrudan ekrana yazılan işlevler (SkyUI tuş çakışması iletisi).
        private static readonly HashSet<string> UiReturnFunctions = new(StringComparer.OrdinalIgnoreCase) { "GetCustomControl" };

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

        public static PexAnalysis Analyze(PexScript script, Encoding encoding)
        {
            var analysis = new PexAnalysis();
            foreach (int idx in script.LiteralIndices.OrderBy(i => i))
            {
                if (script.StructuralIndices.Contains(idx))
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
            return analysis;
        }

        private static bool IsTranslatable(PexScript s, int idx, Encoding encoding)
        {
            if (!s.UiLiteralIndices.Contains(idx) || s.RiskyLiteralIndices.Contains(idx) || s.StructuralIndices.Contains(idx))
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
                if (idx < 0 || idx >= script.Strings.Count || !IsTranslatable(script, idx, encoding))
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

            public Reader(byte[] raw) { _b = raw; }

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
                _flow = new ObjectFlow { Name = NameText() };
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
                        if ((flags & 1) != 0) ReadFunction(string.Empty);
                        if ((flags & 2) != 0) ReadFunction(string.Empty);
                    }
                }
                int states = U16();
                for (int i = 0; i < states; i++)
                {
                    Name();
                    int fns = U16();
                    for (int j = 0; j < fns; j++) { string fn = NameText(); ReadFunction(fn); }
                }
                ResolveFlow();
                if (!_be && _s.GameId == 3)
                {
                    // Fallout 76 (v3.15): trailing per-object list of state names (u16 count + u16 indices).
                    // Not in Champollion 1.3.2; derived from 7,308 shipped client scripts, all consumed exactly.
                    int extra = U16();
                    for (int i = 0; i < extra; i++) Name();
                }
            }

            /// <summary>
            /// Bir betik nesnesinin metin akışı. Öğe: sıfır ve üstü = metin tablosu sırası, sıfırın altı = düğüm
            /// (değişken, parametre, dizi, dönüş değeri). Kararlar nesnenin tamamı okunduktan sonra verilir; böylece
            /// parça parça kurulan cümleler ve dizi menüler de yalnızca ekrana gidiyorsa çevrilebilir.
            /// </summary>
            private sealed class ObjectFlow
            {
                public string Name = string.Empty;
                public readonly Dictionary<string, int> Ids = new(StringComparer.OrdinalIgnoreCase);
                public readonly Dictionary<int, HashSet<int>> Content = new(), Alias = new(); // Alias: aynı diziyi gösteren düğümler
                public readonly HashSet<int> Ui = new(), Risky = new(), Fragments = new(), External = new();
                public readonly HashSet<string> Functions = new(StringComparer.OrdinalIgnoreCase);
                public readonly Dictionary<string, HashSet<string>> Calls = new(StringComparer.OrdinalIgnoreCase);
                public readonly List<string> PageWriters = new();
                public readonly List<(int Page, int Other)> PageCompares = new();

                public int Node(string key)
                {
                    if (!Ids.TryGetValue(key, out int id)) { id = -1 - Ids.Count; Ids[key] = id; Content[id] = new HashSet<int>(); Alias[id] = new HashSet<int>(); }
                    return id;
                }
            }

            private const string PagesKey = "m:::Pages_var";
            private const string CurrentPageKey = "m:::CurrentPage_var";
            private ObjectFlow _flow = new();
            private string _fn = string.Empty;
            private int _fnSeq;
            private Dictionary<string, int> _params = new(StringComparer.OrdinalIgnoreCase);
            private HashSet<string> _locals = new(StringComparer.OrdinalIgnoreCase);

            private void ReadFunction(string name)
            {
                _fn = name; _fnSeq++;
                _params = new(StringComparer.OrdinalIgnoreCase);
                _locals = new(StringComparer.OrdinalIgnoreCase);
                if (name.Length > 0) _flow.Functions.Add(name);
                Name(); Name(); _p += 4; _p += 1; // return type, doc, user flags, flags
                int pars = U16();
                for (int i = 0; i < pars; i++) { _params[NameText()] = i; Name(); }
                int locals = U16();
                for (int i = 0; i < locals; i++) { _locals.Add(NameText()); Name(); }

                var temps = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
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
                    Track(op, args, varArgs, temps);
                }
            }

            private static bool IsTemp(string name) => name.StartsWith("::temp", StringComparison.OrdinalIgnoreCase);

            private int VarNode(string name)
            {
                if (_params.TryGetValue(name, out int p)) return ParamNode(_fn, p);
                if (_locals.Contains(name)) return _flow.Node($"l:{_fnSeq}:{name}");
                int id = _flow.Node("m:" + name);
                _flow.External.Add(id); // betik üyesi: başka betik de okuyabilir
                return id;
            }

            private int ParamNode(string fn, int i) => _flow.Node(fn.Length == 0 ? $"p:{_fnSeq}::{i}" : $"p:{fn}:{i}");

            private void Track(byte op, Value[] args, Value[] varArgs, Dictionary<string, HashSet<int>> temps)
            {
                HashSet<int> Carried(Value v)
                {
                    if (v.IsLiteral) return new HashSet<int> { v.Index };
                    if (!v.IsIdentifier) return new HashSet<int>();
                    string n = Text(v.Index);
                    if (IsTemp(n)) return temps.TryGetValue(n, out var set) ? new HashSet<int>(set) : new HashSet<int>();
                    return n.Equals("self", StringComparison.OrdinalIgnoreCase) ? new HashSet<int>() : new HashSet<int> { VarNode(n) };
                }
                void Store(Value dest, HashSet<int> items)
                {
                    if (!dest.IsIdentifier) return;
                    string n = Text(dest.Index);
                    if (IsTemp(n)) { temps[n] = items; return; }
                    int node = VarNode(n);
                    items.Remove(node);
                    _flow.Content[node].UnionWith(items);
                    _flow.Alias[node].UnionWith(items.Where(i => i < 0));
                }
                void Drop(Value dest) { if (dest.IsIdentifier && IsTemp(Text(dest.Index))) temps.Remove(Text(dest.Index)); }
                bool IsSelf(Value v) => v.IsIdentifier && Text(v.Index).Equals("self", StringComparison.OrdinalIgnoreCase);

                switch (op)
                {
                    case OpAssign:
                    case OpCast:
                        Store(args[0], Carried(args[1]));
                        return;
                    case OpStrCat:
                    {
                        var set = Carried(args[1]);
                        set.UnionWith(Carried(args[2]));
                        foreach (var v in new[] { args[1], args[2] })
                            foreach (int i in Carried(v)) _flow.Fragments.Add(i);
                        Store(args[0], set);
                        return;
                    }
                    case OpCmpEq:
                    {
                        // Boş metinle karşılaştırma çeviriden etkilenmez.
                        if (args.Skip(1).Any(v => v.IsLiteral && _s.Strings[v.Index].Length == 0)) { Drop(args[0]); return; }
                        var left = Carried(args[1]); var right = Carried(args[2]);
                        int? page = PageItem(left) ?? PageItem(right);
                        if (page != null)
                            foreach (int i in left.Concat(right)) { if (i != page) _flow.PageCompares.Add((page.Value, i)); }
                        // Sabitle karşılaştırılan değişkenin öteki metinleri sonucu değiştirmez; yalnız o sabit yerinde kalmalıdır.
                        else if (args[1].IsLiteral || args[2].IsLiteral) _flow.Risky.UnionWith(args[1].IsLiteral ? left : right);
                        else { _flow.Risky.UnionWith(left); _flow.Risky.UnionWith(right); }
                        Drop(args[0]);
                        return;
                    }
                    case OpArrayCreate:
                        Store(args[0], new HashSet<int> { _flow.Node($"a:{_fnSeq}:{_p}") });
                        return;
                    case OpArrayLength:
                        Drop(args[0]);
                        return;
                    case OpArrayGet:
                        Store(args[0], Carried(args[1]));
                        return;
                    case OpArraySet:
                    {
                        var value = Carried(args[2]);
                        var todo = new Stack<int>(Carried(args[0]).Where(i => i < 0));
                        var seen = new HashSet<int>();
                        while (todo.Count > 0)
                        {
                            int node = todo.Pop();
                            if (!seen.Add(node)) continue;
                            if (node == _flow.Node(PagesKey) && _fn.Length > 0) _flow.PageWriters.Add(_fn);
                            foreach (int inner in _flow.Alias[node]) todo.Push(inner);
                            _flow.Content[node].UnionWith(value.Where(i => i != node));
                        }
                        if (seen.Count == 0) _flow.Risky.UnionWith(value);
                        return;
                    }
                    case OpPropGet when IsSelf(args[1]):
                        Store(args[2], new HashSet<int> { VarNode("::" + Text(args[0].Index) + "_var") });
                        return;
                    case OpReturn when _fn.Length > 0:
                    {
                        int ret = _flow.Node("r:" + _fn);
                        _flow.External.Add(ret);
                        _flow.Content[ret].UnionWith(Carried(args[0]).Where(i => i != ret));
                        if (UiReturnFunctions.Contains(_fn)) _flow.Ui.Add(ret);
                        return;
                    }
                }

                int[]? uiParams = null;
                bool neutral = false;
                string own = string.Empty;
                if (op == OpCallStatic && args[0].IsIdentifier && args[1].IsIdentifier)
                {
                    string key = Text(args[0].Index) + "." + Text(args[1].Index);
                    UiStaticCalls.TryGetValue(key, out uiParams);
                    neutral = NeutralStaticCalls.Contains(key);
                    if (key.Equals("stringutil.getlength", StringComparison.OrdinalIgnoreCase)) { Drop(args[2]); return; }
                    if (key.Equals("stringutil.substring", StringComparison.OrdinalIgnoreCase) && varArgs.Length > 0 && !varArgs[0].IsLiteral)
                    { Store(args[2], Carried(varArgs[0])); return; } // uzun metni kısaltma
                    if (Text(args[0].Index).Equals(_flow.Name, StringComparison.OrdinalIgnoreCase)) own = Text(args[1].Index);
                }
                else if ((op == OpCallMethod || op == OpCallParent) && args[0].IsIdentifier)
                {
                    UiMethodCalls.TryGetValue(Text(args[0].Index), out uiParams);
                    if (op == OpCallMethod && IsSelf(args[1])) own = Text(args[0].Index);
                }
                if (own.Length > 0 && _fn.Length > 0)
                {
                    if (!_flow.Calls.TryGetValue(_fn, out var called)) _flow.Calls[_fn] = called = new(StringComparer.OrdinalIgnoreCase);
                    called.Add(own);
                }

                for (int i = 0; i < varArgs.Length; i++)
                {
                    var carried = Carried(varArgs[i]);
                    if (carried.Count == 0 || neutral) continue;
                    if (uiParams != null) (Array.IndexOf(uiParams, i) >= 0 ? _flow.Ui : _flow.Risky).UnionWith(carried);
                    else if (own.Length > 0) // aynı betiğin kendi işlevi: metnin sonunu o işlevin içi belirler
                    {
                        int node = ParamNode(own, i);
                        _flow.Content[node].UnionWith(carried.Where(x => x != node));
                    }
                    else _flow.Risky.UnionWith(carried);
                }

                int dest = DestArg.TryGetValue(op, out int d) ? d : -1;
                for (int i = 0; i < args.Length; i++)
                {
                    if (i == dest) continue;
                    if ((op == OpCallMethod || op == OpCallParent || op == OpCallStatic) && i <= 1) continue; // names/self
                    if (op is OpJumpTrue or OpJumpFalse or OpNot) continue; // yalnızca "boş mu" sorusu
                    _flow.Risky.UnionWith(Carried(args[i]));
                }
                if (dest < 0) return;
                if (own.Length > 0) Store(args[dest], new HashSet<int> { _flow.Node("r:" + own) });
                else Drop(args[dest]);
            }

            private int? PageItem(HashSet<int> items)
            {
                foreach (int i in items)
                    if (i == _flow.Node("p:OnPageReset:0") || i == _flow.Node(CurrentPageKey)) return i;
                return null;
            }

            /// <summary>Nesne bitince: riskli ve görünür işaretlerini düğümlerin içeriğine yayar, sonucu betiğe yazar.</summary>
            private void ResolveFlow()
            {
                var f = _flow;
                // Kayıtlı oyunda sayfa adları eski haliyle durur; yalnız her menü açılışında yeniden yazılıyorsa çevrilebilir.
                var open = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var todo = new Stack<string>(new[] { "OnConfigOpen" });
                while (todo.Count > 0)
                {
                    string fn = todo.Pop();
                    if (!open.Add(fn) || !f.Calls.TryGetValue(fn, out var next)) continue;
                    foreach (string c in next) todo.Push(c);
                }
                int pages = f.Node(PagesKey);
                bool pagesSafe = f.PageWriters.Count > 0 && f.Functions.Contains("OnConfigOpen") && f.PageWriters.Any(open.Contains);
                if (pagesSafe) { f.Ui.Add(pages); f.External.Remove(pages); }
                else
                {
                    f.Risky.Add(pages);
                    foreach (var (_, other) in f.PageCompares) f.Risky.Add(other);
                }
                foreach (var kv in f.Ids.Where(k => k.Key.StartsWith("p:", StringComparison.Ordinal)))
                {
                    string fn = kv.Key.Split(':')[1];
                    if (fn.Length > 0 && !f.Functions.Contains(fn)) f.Risky.Add(kv.Value); // işlev başka betikte: ne yaptığı bilinmiyor
                }
                HashSet<int> Spread(IEnumerable<int> start)
                {
                    var seen = new HashSet<int>();
                    var stack = new Stack<int>(start);
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop();
                        if (!seen.Add(i) || i >= 0) continue;
                        foreach (int c in f.Content[i]) stack.Push(c);
                    }
                    return seen;
                }
                var risky = Spread(f.Risky);
                var ui = Spread(f.Ui);
                var external = Spread(f.External);
                var fragments = Spread(f.Fragments);
                foreach (int i in risky) if (i >= 0) _s.RiskyLiteralIndices.Add(i);
                foreach (int i in ui) if (i >= 0) _s.UiLiteralIndices.Add(i);
                // Başka betiklerin de okuyabildiği değerlerde yalnızca açıkça yazı olanlar (boşluklu) çevrilir; "Health" gibi adlar kalır.
                foreach (int i in external)
                    if (i >= 0 && !Text(i).Contains(' ')) _s.RiskyLiteralIndices.Add(i);
                foreach (int i in fragments)
                    if (i >= 0 && !IsReadableFragment(i)) _s.RiskyLiteralIndices.Add(i);
            }
            private string Text(int index) => Encoding.ASCII.GetString(_s.Strings[index]);

            /// <summary>Birleştirilen cümlenin parçası gerçekten okunan bir yazı mı (biçim kodu, ek ya da yol değil)?</summary>
            private bool IsReadableFragment(int index)
            {
                string t = System.Text.RegularExpressions.Regex.Replace(Text(index), "<[^>]*>", " ").Trim();
                if (t.IndexOfAny(new[] { '<', '>', '\\', '$', '_' }) >= 0) return false;
                return t.Count(char.IsLetter) >= 3;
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

            private string NameText()
            {
                int i = Index();
                _s.StructuralIndices.Add(i);
                return Text(i);
            }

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
