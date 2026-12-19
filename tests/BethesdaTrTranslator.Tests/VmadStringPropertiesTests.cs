using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class VmadStringPropertiesTests
    {
        private static void WStr(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s); w.Write((ushort)b.Length); w.Write(b); }

        private static byte[] Build()
        {
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write((short)5); w.Write((short)2); w.Write((ushort)1);
            WStr(w, "MCM_Script"); w.Write((byte)0); w.Write((ushort)4);
            WStr(w, "Page1"); w.Write((byte)2); w.Write((byte)1); WStr(w, "Alchemy");
            WStr(w, "Num"); w.Write((byte)3); w.Write((byte)1); w.Write(7);
            WStr(w, "Obj"); w.Write((byte)1); w.Write((byte)1); w.Write(new byte[8]);
            WStr(w, "Arr"); w.Write((byte)12); w.Write((byte)1); w.Write(2u); WStr(w, "One"); WStr(w, "Two");
            w.Write(new byte[] { 9, 9, 9 }); // trailing fragment bytes
            return ms.ToArray();
        }

        [Fact]
        public void ParsesStringsAndRewritesOnlyThose()
        {
            byte[] raw = Build();
            var props = VmadStringProperties.Parse(raw, Encoding.UTF8);
            Assert.Equal(new[] { "Alchemy", "One", "Two" }, props.Select(p => p.Value).ToArray());
            var repl = new Dictionary<VmadStringProperty, string> { [props[0]] = "Simya", [props[2]] = "İki" };
            byte[] outp = VmadStringProperties.Apply(raw, props, repl, Encoding.UTF8);
            var again = VmadStringProperties.Parse(outp, Encoding.UTF8);
            Assert.Equal(new[] { "Simya", "One", "İki" }, again.Select(p => p.Value).ToArray());
            Assert.Equal(new byte[] { 9, 9, 9 }, outp.Skip(outp.Length - 3).ToArray());
        }

        [Fact]
        public void UnknownLayoutIsNeverTouched()
        {
            byte[] raw = Build(); raw[0] = 9; // unsupported version
            Assert.Empty(VmadStringProperties.Parse(raw, Encoding.UTF8));
        }
    }
}
