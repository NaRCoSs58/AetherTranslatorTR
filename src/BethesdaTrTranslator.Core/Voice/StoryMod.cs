using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Voice
{
    /// <summary>
    /// Programın kendi küçük Skyrim eklentisi: hancılar "Fener Bekçisi" adlı özgün hikâyeyi anlatır. Yazı Türkçe, ses İngilizcedir.
    /// Hafif eklentidir (ESL işaretli); oyundaki hiçbir kaydı değiştirmez, kaldırılınca iz bırakmaz.
    /// </summary>
    public static class StoryMod
    {
        public const string FileName = "AetherHikaye.esp";
        private const uint Quest = 0x01000800, Branch = 0x01000801, InnkeeperFaction = 0x0005091B;

        private sealed record Node(string Id, string PromptTr, string PromptEn, (string Tr, string En)[] Lines, string[] Next);

        private static readonly Node[] Nodes =
        {
            new("Basla", "Bana yol üstünde duyulmayan bir hikâye anlat.", "Tell me a story I won't hear on the road.", new[]
            {
                ("Çek bir sandalye öyleyse. Adı Fener Bekçisi. Yalnızca ateş sönmeye yüz tutunca anlatırım.", "Pull up a chair, then. This one is called The Lantern Keeper, and I only tell it when the fire is low."),
                ("Vaktiyle kuzeyde eski bir köprü vardı. Halvar adında bir adam, yolcular yolunu şaşırmasın diye her gece oraya bir fener asardı.", "Long ago, an old bridge stood in the north. Every night a man named Halvar hung a lantern there, so that no traveler would lose the road."),
                ("Bir kış öyle bir fırtına koptu ki kurtlar bile ininden çıkmadı. Halvar önce kapıya baktı, sonra fenere.", "One winter the storm was so fierce that even the wolves stayed home. Halvar looked at the door, and then at the lantern."),
            }, new[] { "Cikti", "Kalirdim", "Sonra" }),
            new("Cikti", "O havada dışarı çıktı mı?", "Did he go out in that weather?", new[]
            {
                ("Çıktı. Rüzgâr önce şapkasını aldı, sonra pelerinini, ama alevi alamadı.", "He did. The wind took his hat, and then his cloak, but it never took the flame."),
                ("Köprüde yolunu yitirmiş, donmak üzere olan bir kız çocuğu buldu. Feneri eline verdi, köyün ışıklarına doğru yürümesini söyledi.", "On the bridge he found a girl, half frozen, who had lost her way. He put the lantern in her hands and told her to walk toward the village lights."),
                ("Kız şafak sökerken köye vardı. Halvar varamadı.", "She reached the village at dawn. Halvar did not."),
            }, new[] { "Fener", "Kiz", "Sonra" }),
            new("Kalirdim", "Ben olsam evde kalırdım.", "I would have stayed home.", new[]
            {
                ("Çoğumuz öyle yapardık. Çoğumuzun hikâyesi de bu yüzden anlatılmaz.", "So would most of us. That is why nobody tells stories about most of us."),
            }, new[] { "Cikti", "Sonra" }),
            new("Kiz", "Peki ya kız?", "What about the girl?", new[]
            {
                ("Derler ki yol kenarında bir han açmış, ömrü boyunca penceresinden ışığı eksik etmemiş.", "They say she opened an inn by the road, and kept a light in the window all her life."),
                ("Ninem o kızın kim olduğunu hiç söylemedi. Sorunca yalnızca gülümserdi.", "My grandmother never told me who that girl was. When I asked, she only smiled."),
            }, new[] { "Fener", "Sonra" }),
            new("Fener", "Fenere ne oldu?", "What happened to the lantern?", new[]
            {
                ("Köprü yıllar önce yıkıldı. Ama fırtınalı gecelerde yolcular hâlâ suyun üstünde gezinen küçük bir ışık görür.", "The bridge fell years ago. But on stormy nights, travelers still see a small light moving over the water."),
                ("Peşinden gidersen seni yola çıkarır. Bir gün görürsen teşekkür et. Parayla değil ya.", "Follow it, and it leads you back to the road. If you ever see it, say thank you. It costs nothing."),
            }, Array.Empty<string>()),
            new("Sonra", "Gerisini sonra dinlerim.", "I'll hear the rest later.", new[]
            {
                ("Senin için sıcak tutarım. Hikâye, yahni gibi bozulmaz.", "I'll keep it warm for you. Stories don't spoil the way stew does."),
            }, Array.Empty<string>()),
        };

        public static string PathIn(string gamePath) => Path.Combine(gamePath, "Data", FileName);

        public static void Install(string gamePath)
        {
            string data = Path.Combine(gamePath, "Data"), seq = Path.Combine(data, "Seq");
            Directory.CreateDirectory(seq);
            // Oyun başında çalışan görevler bu listede yoksa konuşma, kayıttan sonra görünmeyebilir.
            File.WriteAllBytes(Path.Combine(seq, Path.ChangeExtension(FileName, ".seq")), BitConverter.GetBytes(Quest));
            File.WriteAllBytes(PathIn(gamePath), Build(false));
        }

        public static void Uninstall(string gamePath)
        {
            string data = Path.Combine(gamePath, "Data"), voices = Path.Combine(data, "Sound", "Voice", FileName);
            File.Delete(PathIn(gamePath));
            string seq = Path.Combine(data, "Seq", Path.ChangeExtension(FileName, ".seq"));
            if (File.Exists(seq)) File.Delete(seq);
            if (Directory.Exists(voices)) Directory.Delete(voices, true);
        }

        /// <param name="english">Seslendirme için aynı eklentinin İngilizce metinlisi.</param>
        public static byte[] Build(bool english)
        {
            uint TopicId(string id) => 0x01000810u + (uint)Array.FindIndex(Nodes, n => n.Id == id);
            var topics = new MemoryStream();
            for (int i = 0; i < Nodes.Length; i++)
            {
                var n = Nodes[i];
                topics.Write(Record("DIAL", TopicId(n.Id), 0,
                    Sub("EDID", Text("AetherHikaye" + n.Id)), Sub("FULL", Text(english ? n.PromptEn : n.PromptTr)), Sub("PNAM", BitConverter.GetBytes(50f)),
                    i == 0 ? Sub("BNAM", U(Branch)) : Array.Empty<byte>(), Sub("QNAM", U(Quest)), Sub("DATA", U(0)), Sub("SNAM", Encoding.ASCII.GetBytes("CUST")), Sub("TIFC", U(1))));
                var parts = new List<byte[]> { Sub("ENAM", U(0)), Sub("CNAM", new byte[1]) };
                parts.AddRange(n.Next.Select(x => Sub("TCLT", U(TopicId(x)))));
                for (int r = 0; r < n.Lines.Length; r++)
                {
                    var response = new byte[24];
                    BitConverter.GetBytes(50).CopyTo(response, 4);
                    response[12] = (byte)(r + 1);
                    response[20] = 1;
                    parts.Add(Sub("TRDT", response));
                    parts.Add(Sub("NAM1", Text(english ? n.Lines[r].En : n.Lines[r].Tr)));
                    parts.Add(Sub("NAM2", new byte[1]));
                    parts.Add(Sub("NAM3", new byte[1]));
                }
                var condition = new byte[32]; // konuşan, hancı topluluğunda
                BitConverter.GetBytes(1f).CopyTo(condition, 4);
                condition[8] = 71;
                BitConverter.GetBytes(InnkeeperFaction).CopyTo(condition, 12);
                BitConverter.GetBytes(-1).CopyTo(condition, 28);
                parts.Add(Sub("CTDA", condition));
                topics.Write(Group(U(TopicId(n.Id)), 7, Record("INFO", 0x01000820u + (uint)i, 0, parts.ToArray())));
            }
            byte[] quest = Record("QUST", Quest, 0, Sub("EDID", Text("AetherHikaye")), Sub("DNAM", new byte[] { 0x11, 0, 30, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), Sub("NEXT", Array.Empty<byte>()), Sub("ANAM", U(0)));
            byte[] branch = Record("DLBR", Branch, 0, Sub("EDID", Text("AetherHikayeDal")), Sub("QNAM", U(Quest)), Sub("TNAM", U(0)), Sub("DNAM", U(1)), Sub("SNAM", U(TopicId(Nodes[0].Id))));
            var header = new byte[12];
            BitConverter.GetBytes(1.7f).CopyTo(header, 0);
            BitConverter.GetBytes(Nodes.Length * 3 + 2 + 3).CopyTo(header, 4);
            BitConverter.GetBytes(0x00000830).CopyTo(header, 8);
            return Record("TES4", 0, 0x200, Sub("HEDR", header), Sub("CNAM", Text("AetherTranslatorTR")), Sub("MAST", Text("Skyrim.esm")), Sub("DATA", new byte[8]))
                .Concat(Group(Encoding.ASCII.GetBytes("DIAL"), 0, topics.ToArray())).Concat(Group(Encoding.ASCII.GetBytes("QUST"), 0, quest))
                .Concat(Group(Encoding.ASCII.GetBytes("DLBR"), 0, branch)).ToArray();
        }

        private static byte[] U(uint v) => BitConverter.GetBytes(v);
        private static byte[] Text(string s) => Encoding.UTF8.GetBytes(s + "\0");
        private static byte[] Sub(string type, byte[] data) => Encoding.ASCII.GetBytes(type).Concat(BitConverter.GetBytes((ushort)data.Length)).Concat(data).ToArray();

        private static byte[] Record(string type, uint id, uint flags, params byte[][] subs)
        {
            byte[] data = subs.SelectMany(s => s).ToArray();
            return Encoding.ASCII.GetBytes(type).Concat(BitConverter.GetBytes(data.Length)).Concat(U(flags)).Concat(U(id)).Concat(U(0)).Concat(U(44)).Concat(data).ToArray();
        }

        private static byte[] Group(byte[] label, int kind, byte[] content) =>
            Encoding.ASCII.GetBytes("GRUP").Concat(BitConverter.GetBytes(content.Length + 24)).Concat(label).Concat(BitConverter.GetBytes(kind)).Concat(new byte[8]).Concat(content).ToArray();
    }
}
