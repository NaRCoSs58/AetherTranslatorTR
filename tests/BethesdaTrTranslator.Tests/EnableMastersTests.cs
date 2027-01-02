using System.Text;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class EnableMastersTests
    {
        private static void Plugin(string file, params string[] masters)
        {
            var fields = new MemoryStream();
            foreach (string m in masters)
            {
                fields.Write(Encoding.ASCII.GetBytes("MAST"));
                fields.Write(BitConverter.GetBytes((ushort)(m.Length + 1)));
                fields.Write(Encoding.ASCII.GetBytes(m + "\0"));
            }
            var head = new byte[24];
            Encoding.ASCII.GetBytes("TES4").CopyTo(head, 0);
            BitConverter.GetBytes((int)fields.Length).CopyTo(head, 4);
            File.WriteAllBytes(file, head.Concat(fields.ToArray()).ToArray());
        }

        [Fact]
        public void EnablesDisabledMastersAndCanUndo()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string data = Path.Combine(root, "oyun", "Data"), local = Path.Combine(root, "local");
                Directory.CreateDirectory(data);
                Directory.CreateDirectory(Path.Combine(local, "Skyrim Special Edition"));
                Plugin(Path.Combine(data, "a.esp"), "b.esm", "yok.esm");
                Plugin(Path.Combine(data, "b.esm"), "c.esm");
                Plugin(Path.Combine(data, "c.esm"));
                Plugin(Path.Combine(data, "kapali.esp"));
                string list = Path.Combine(local, "Skyrim Special Edition", "plugins.txt");
                File.WriteAllLines(list, new[] { "# liste", "b.esm", "*a.esp", "kapali.esp" });

                var (enabled, backup) = ConflictScanner.EnableMasters(GameType.SkyrimSE, Path.Combine(root, "oyun"), Path.Combine(root, "app"), Path.Combine(root, "belge"), local);

                Assert.Equal(new[] { "b.esm", "c.esm" }, enabled);
                var after = File.ReadAllLines(list);
                Assert.Contains("*b.esm", after);
                Assert.Contains("*c.esm", after);
                Assert.Contains("kapali.esp", after);
                ConflictScanner.UndoEnableMasters(GameType.SkyrimSE, backup!, local);
                Assert.Equal(new[] { "# liste", "b.esm", "*a.esp", "kapali.esp" }, File.ReadAllLines(list));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
