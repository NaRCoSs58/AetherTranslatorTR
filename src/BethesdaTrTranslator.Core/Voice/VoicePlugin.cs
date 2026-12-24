using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace BethesdaTrTranslator.Core.Voice
{
    /// <summary>Bir INFO kaydındaki tek konuşma satırı.</summary>
    public sealed class DialogueLine
    {
        public uint InfoId { get; init; }
        public int Response { get; init; }
        public byte[] RawText { get; init; } = Array.Empty<byte>();
        public string Quest { get; init; } = string.Empty;
        public uint QuestId { get; init; }
        public string Topic { get; init; } = string.Empty;
        /// <summary>Konuşan karaktere bakan koşullar: (işlev, 1. parametre, "eşit mi" sonucu).</summary>
        public IReadOnlyList<(int Function, uint Parameter, bool Wanted, bool Or)> Conditions { get; init; } = Array.Empty<(int, uint, bool, bool)>();
    }

    /// <summary>Oyunun beklediği ses dosyası adı: görev(10)_konu(15)_FormID_sıra.</summary>
    public static class VoiceFileName
    {
        public static string Stem(string quest, string topic, uint infoId, int response)
        {
            // İkisinin toplamı 25 harfi geçerse görev 10, konu 15 harfe iner.
            if (quest.Length + topic.Length > 25)
            {
                if (quest.Length > 10) quest = quest[..10];
                if (quest.Length + topic.Length > 25) topic = topic[..(25 - quest.Length)];
            }
            return $"{quest}_{topic}_{infoId & 0xFFFFFF:x8}_{response}";
        }
    }

    /// <summary>Skyrim eklentisindeki konuşmaları, ses tiplerini ve karakterleri salt okunur çıkarır.</summary>
    public sealed class VoicePlugin
    {
        public List<string> Masters { get; } = new();
        public bool IsLocalized { get; private set; }
        public List<DialogueLine> Lines { get; } = new();
        /// <summary>Ses tipi FormID → (ad, kadın mı). DNAM bayrağı 2 = kadın.</summary>
        public Dictionary<uint, (string Name, bool Female)> VoiceTypes { get; } = new();
        public Dictionary<uint, string> Quests { get; } = new();
        public Dictionary<uint, uint> NpcVoice { get; } = new();
        public Dictionary<uint, List<uint>> Lists { get; } = new();

        public static VoicePlugin Read(byte[] bytes)
        {
            var p = new VoicePlugin();
            var quests = p.Quests;
            var topics = new Dictionary<uint, (string Name, uint Quest)>();
            var pending = new List<(uint Topic, uint Info, List<(string Type, byte[] Data)> Subs)>();
            uint topic = 0;
            int at = 0;
            while (at + 24 <= bytes.Length)
            {
                string type = Encoding.ASCII.GetString(bytes, at, 4);
                int size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at + 4));
                if (type == "GRUP")
                {
                    int groupType = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at + 12));
                    if (groupType == 7) topic = U32(bytes, at + 8);
                    bool wanted = groupType != 0 || Encoding.ASCII.GetString(bytes, at + 8, 4) is "DIAL" or "QUST" or "VTYP" or "NPC_" or "FLST";
                    at += wanted ? 24 : Math.Max(24, size);
                    continue;
                }
                if (size < 0 || at + 24 + size > bytes.Length) break;
                uint flags = U32(bytes, at + 8), id = U32(bytes, at + 12);
                if (type is "TES4" or "DIAL" or "QUST" or "VTYP" or "NPC_" or "FLST" or "INFO")
                {
                    byte[] data = bytes[(at + 24)..(at + 24 + size)];
                    if ((flags & 0x40000) != 0) data = Inflate(data);
                    var subs = Subrecords(data);
                    string Text(string t) => Zero(subs.FirstOrDefault(s => s.Type == t).Data);
                    uint Id(string t) { var d = subs.FirstOrDefault(s => s.Type == t).Data; return d is { Length: >= 4 } ? U32(d, 0) : 0; }
                    switch (type)
                    {
                        case "TES4":
                            p.IsLocalized = (flags & 0x80) != 0;
                            p.Masters.AddRange(subs.Where(s => s.Type == "MAST").Select(s => Zero(s.Data)));
                            break;
                        case "QUST": quests[id] = Text("EDID"); break;
                        case "DIAL": topics[id] = (Text("EDID"), Id("QNAM")); break;
                        case "VTYP": p.VoiceTypes[id] = (Text("EDID"), subs.Any(s => s.Type == "DNAM" && s.Data.Length > 0 && (s.Data[0] & 2) != 0)); break;
                        case "NPC_": if (Id("VTCK") is var v and not 0) p.NpcVoice[id] = v; break;
                        case "FLST": p.Lists[id] = subs.Where(s => s.Type == "LNAM" && s.Data.Length >= 4).Select(s => U32(s.Data, 0)).ToList(); break;
                        case "INFO": pending.Add((topic, id, subs)); break;
                    }
                }
                at += 24 + size;
            }
            foreach (var (t, info, subs) in pending)
            {
                var (topicName, questId) = topics.GetValueOrDefault(t);
                var conditions = subs.Where(s => s.Type == "CTDA" && s.Data.Length >= 16 && (s.Data.Length < 24 || U32(s.Data, 20) == 0)).Select(s => // yalnız konuşanın kendisi
                {
                    int op = s.Data[0] >> 5;
                    float value = BitConverter.ToSingle(s.Data, 4);
                    bool wanted = op switch { 0 => value != 0, 1 => value == 0, 2 or 3 => true, _ => false };
                    return ((int)BinaryPrimitives.ReadUInt16LittleEndian(s.Data.AsSpan(8)), U32(s.Data, 12), wanted, (s.Data[0] & 1) != 0);
                }).ToList();
                int number = 0;
                foreach (var (type, data) in subs)
                {
                    if (type == "TRDT") number = data.Length > 12 ? data[12] : number + 1;
                    else if (type == "NAM1")
                        p.Lines.Add(new DialogueLine
                        {
                            InfoId = info, Response = Math.Max(1, number), RawText = data, Conditions = conditions,
                            Topic = topicName ?? string.Empty, Quest = quests.GetValueOrDefault(questId, string.Empty), QuestId = questId
                        });
                }
            }
            return p;
        }

        private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
        private static string Zero(byte[]? d) => d == null ? string.Empty : Encoding.Latin1.GetString(d).TrimEnd('\0');

        private static byte[] Inflate(byte[] data)
        {
            using var z = new ZLibStream(new MemoryStream(data, 4, data.Length - 4), CompressionMode.Decompress);
            using var o = new MemoryStream();
            z.CopyTo(o);
            return o.ToArray();
        }

        private static List<(string Type, byte[] Data)> Subrecords(byte[] d)
        {
            var list = new List<(string, byte[])>();
            int at = 0, big = 0;
            while (at + 6 <= d.Length)
            {
                string t = Encoding.ASCII.GetString(d, at, 4);
                int n = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(at + 4));
                at += 6;
                if (t == "XXXX" && at + 4 <= d.Length) { big = (int)U32(d, at); at += n; continue; }
                if (big > 0) { n = big; big = 0; }
                if (at + n > d.Length) break;
                list.Add((t, d[at..(at + n)]));
                at += n;
            }
            return list;
        }
    }
}
