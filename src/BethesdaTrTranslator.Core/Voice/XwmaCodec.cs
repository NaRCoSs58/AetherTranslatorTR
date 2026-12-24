using System.Runtime.InteropServices;
using System.Text;
using NAudio.MediaFoundation;

namespace BethesdaTrTranslator.Core.Voice
{
    /// <summary>
    /// Skyrim'in ses biçimi (FUZ içinde xWMA, 44,1 kHz tek kanal). Windows'un kendi WMA çözücü/kodlayıcısı kullanılır.
    /// </summary>
    public static class XwmaCodec
    {
        public const int Rate = 44100;
        private static readonly Guid EncoderId = new("70f598e9-f4ab-495a-99e2-a7c4d3d89abf"), DecoderId = new("2eeb4adf-4578-4d10-bca7-bb955f56320a");
        private static readonly Guid Audio = new("73647561-0000-0010-8000-00AA00389B71"), Pcm = new("00000001-0000-0010-8000-00AA00389B71"), Wma2 = new("00000161-0000-0010-8000-00AA00389B71");
        private static readonly byte[] PrivateData = { 0, 0x88, 0, 0, 0x1F, 0, 0, 0, 0, 0 };
        private static readonly object Gate = new();
        private static bool _started;

        /// <summary>Tek kanallı 44,1 kHz örnekleri xWMA dosyasına çevirir.</summary>
        public static byte[] Encode(short[] pcm)
        {
            Start();
            var mft = Create(EncoderId);
            try
            {
                var input = MediaFoundationApi.CreateMediaType();
                Describe(input, Pcm, 1, Rate, 2, Rate * 2, 16, null);
                IMFMediaType? output = null;
                mft.SetInputType(0, input, 0);
                for (int i = 0; output == null; i++)
                {
                    IMFMediaType t;
                    try { mft.GetOutputAvailableType(0, i, out t); } catch (COMException) { break; }
                    t.GetGUID(MediaFoundationAttributes.MF_MT_SUBTYPE, out Guid sub);
                    if (sub == Wma2 && Get(t, MediaFoundationAttributes.MF_MT_AUDIO_NUM_CHANNELS) == 1 && Get(t, MediaFoundationAttributes.MF_MT_AUDIO_SAMPLES_PER_SECOND) == Rate &&
                        Get(t, MediaFoundationAttributes.MF_MT_AUDIO_AVG_BYTES_PER_SECOND) is >= 3900 and <= 4100) output = t;
                }
                if (output == null) throw new InvalidDataException("Windows WMA kodlayıcısı oyunun ses biçimini desteklemiyor.");
                mft.SetOutputType(0, output, 0);
                int block = Get(output, MediaFoundationAttributes.MF_MT_AUDIO_BLOCK_ALIGNMENT), average = Get(output, MediaFoundationAttributes.MF_MT_AUDIO_AVG_BYTES_PER_SECOND);
                byte[] bytes = new byte[pcm.Length * 2];
                Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
                byte[] data = Run(mft, new[] { bytes }, 2, out _);
                if (data.Length == 0 || data.Length % block != 0) throw new InvalidDataException("Ses kodlanamadı.");
                Decode(data, block, average, out var table);
                return Container(data, block, average, table);
            }
            finally { Marshal.ReleaseComObject(mft); }
        }

        /// <summary>xWMA dosyasını örneklere çevirir (tek kanallı oyun konuşmaları).</summary>
        public static short[] Decode(byte[] xwma, out uint[] packetTable)
        {
            var (format, data) = Parse(xwma);
            byte[] pcm = Decode(data, BitConverter.ToUInt16(format, 12), BitConverter.ToInt32(format, 8), out packetTable, BitConverter.ToInt32(format, 4), BitConverter.ToUInt16(format, 2));
            var samples = new short[pcm.Length / 2];
            Buffer.BlockCopy(pcm, 0, samples, 0, samples.Length * 2);
            return samples;
        }

        /// <summary>FUZ = "FUZE", sürüm, dudak boyu, dudak hareketi, xWMA.</summary>
        public static byte[] Fuz(byte[] lip, byte[] xwma)
        {
            var o = new MemoryStream();
            using var w = new BinaryWriter(o);
            w.Write(Encoding.ASCII.GetBytes("FUZE")); w.Write(1); w.Write(lip.Length); w.Write(lip); w.Write(xwma);
            return o.ToArray();
        }

        public static (byte[] Lip, byte[] Xwma) SplitFuz(byte[] fuz)
        {
            if (fuz.Length < 12 || Encoding.ASCII.GetString(fuz, 0, 4) != "FUZE") throw new InvalidDataException("FUZ değil");
            int lip = BitConverter.ToInt32(fuz, 8);
            if (lip < 0 || 12 + lip > fuz.Length) throw new InvalidDataException("FUZ bozuk");
            return (fuz[12..(12 + lip)], fuz[(12 + lip)..]);
        }

        public static double Seconds(byte[] xwma)
        {
            var (format, data) = Parse(xwma);
            return data.Length / (double)BitConverter.ToInt32(format, 8);
        }

        private static (byte[] Format, byte[] Data) Parse(byte[] x)
        {
            if (x.Length < 20 || Encoding.ASCII.GetString(x, 0, 4) != "RIFF" || Encoding.ASCII.GetString(x, 8, 4) != "XWMA") throw new InvalidDataException("xWMA değil");
            byte[]? format = null, data = null;
            for (int at = 12; at + 8 <= x.Length;)
            {
                string id = Encoding.ASCII.GetString(x, at, 4);
                int n = Math.Min(BitConverter.ToInt32(x, at + 4), x.Length - at - 8);
                if (n < 0) break;
                if (id == "fmt ") format = x[(at + 8)..(at + 8 + n)];
                if (id == "data") data = x[(at + 8)..(at + 8 + n)];
                at += 8 + n + (n & 1);
            }
            if (format is not { Length: >= 16 } || data == null) throw new InvalidDataException("xWMA bozuk");
            return (format, data);
        }

        private static byte[] Container(byte[] data, int block, int average, uint[] table)
        {
            var o = new MemoryStream();
            using var w = new BinaryWriter(o);
            void Tag(string s) => w.Write(Encoding.ASCII.GetBytes(s));
            Tag("RIFF"); w.Write(4 + 8 + 18 + 8 + table.Length * 4 + 8 + data.Length); Tag("XWMA");
            Tag("fmt "); w.Write(18); w.Write((ushort)0x161); w.Write((ushort)1); w.Write(Rate); w.Write(average); w.Write((ushort)block); w.Write((ushort)16); w.Write((ushort)0);
            Tag("dpds"); w.Write(table.Length * 4); foreach (uint t in table) w.Write(t);
            Tag("data"); w.Write(data.Length); w.Write(data);
            return o.ToArray();
        }

        // Paket tablosu (dpds): her paketten sonra çözülmüş toplam bayt. Motor süreyi ve konumu buradan okur.
        private static byte[] Decode(byte[] data, int block, int average, out uint[] table, int rate = Rate, int channels = 1)
        {
            Start();
            var mft = Create(DecoderId);
            try
            {
                var input = MediaFoundationApi.CreateMediaType();
                Describe(input, Wma2, channels, rate, block, average, 16, PrivateData);
                var output = MediaFoundationApi.CreateMediaType();
                Describe(output, Pcm, channels, rate, channels * 2, rate * channels * 2, 16, null);
                mft.SetInputType(0, input, 0);
                mft.SetOutputType(0, output, 0);
                byte[] pcm = Run(mft, Enumerable.Range(0, data.Length / block).Select(i => data[(i * block)..((i + 1) * block)]).ToArray(), 0, out table);
                // Çözücü bir kare (2048 örnek) geriden verir; oyunun kendi tablolarında bu gecikme yoktur.
                for (int i = 0; i < table.Length; i++) table[i] = (uint)Math.Min(pcm.Length, table[i] + 2048 * 2 * channels);
                return pcm;
            }
            finally { Marshal.ReleaseComObject(mft); }
        }

        private static byte[] Run(IMFTransform mft, IReadOnlyList<byte[]> packets, int sampleSize, out uint[] table)
        {
            var o = new MemoryStream();
            table = new uint[packets.Count];
            mft.ProcessMessage(MFT_MESSAGE_TYPE.MFT_MESSAGE_NOTIFY_BEGIN_STREAMING, IntPtr.Zero);
            long time = 0;
            for (int i = 0; i < packets.Count; i++)
            {
                IMFSample sample = Sample(packets[i].Length, packets[i]);
                if (sampleSize > 0)
                {
                    long length = packets[i].Length / sampleSize * 10000000L / Rate;
                    sample.SetSampleTime(time); sample.SetSampleDuration(length); time += length;
                }
                mft.ProcessInput(0, sample, 0);
                Drain(mft, o);
                table[i] = (uint)o.Length;
            }
            mft.ProcessMessage(MFT_MESSAGE_TYPE.MFT_MESSAGE_NOTIFY_END_OF_STREAM, IntPtr.Zero);
            mft.ProcessMessage(MFT_MESSAGE_TYPE.MFT_MESSAGE_COMMAND_DRAIN, IntPtr.Zero);
            Drain(mft, o);
            if (table.Length > 0) table[^1] = (uint)o.Length;
            return o.ToArray();
        }

        private static void Drain(IMFTransform mft, MemoryStream o)
        {
            while (true)
            {
                mft.GetOutputStreamInfo(0, out var info);
                var buffers = new[] { new MFT_OUTPUT_DATA_BUFFER { dwStreamID = 0, pSample = Sample(Math.Max(info.cbSize, 1 << 18), null) } };
                int hr = mft.ProcessOutput(0, 1, buffers, out _);
                if (hr == unchecked((int)0xC00D6D72)) return; // girdi bekliyor
                Check(hr);
                buffers[0].pSample.ConvertToContiguousBuffer(out var buffer);
                buffer.Lock(out IntPtr p, out _, out int n);
                var bytes = new byte[n];
                Marshal.Copy(p, bytes, 0, n);
                buffer.Unlock();
                if (n == 0) return;
                o.Write(bytes);
            }
        }

        private static IMFSample Sample(int size, byte[]? content)
        {
            IMFSample sample = MediaFoundationApi.CreateSample();
            IMFMediaBuffer buffer = MediaFoundationApi.CreateMemoryBuffer(size);
            if (content != null)
            {
                buffer.Lock(out IntPtr p, out _, out _);
                Marshal.Copy(content, 0, p, content.Length);
                buffer.Unlock();
                buffer.SetCurrentLength(content.Length);
            }
            sample.AddBuffer(buffer);
            return sample;
        }

        private static void Describe(IMFMediaType t, Guid subtype, int channels, int rate, int block, int average, int bits, byte[]? extra)
        {
            t.SetGUID(MediaFoundationAttributes.MF_MT_MAJOR_TYPE, Audio);
            t.SetGUID(MediaFoundationAttributes.MF_MT_SUBTYPE, subtype);
            t.SetUINT32(MediaFoundationAttributes.MF_MT_AUDIO_NUM_CHANNELS, channels);
            t.SetUINT32(MediaFoundationAttributes.MF_MT_AUDIO_SAMPLES_PER_SECOND, rate);
            t.SetUINT32(MediaFoundationAttributes.MF_MT_AUDIO_BLOCK_ALIGNMENT, block);
            t.SetUINT32(MediaFoundationAttributes.MF_MT_AUDIO_AVG_BYTES_PER_SECOND, average);
            t.SetUINT32(MediaFoundationAttributes.MF_MT_AUDIO_BITS_PER_SAMPLE, bits);
            if (extra != null) t.SetBlob(MediaFoundationAttributes.MF_MT_USER_DATA, extra, extra.Length);
        }

        private static int Get(IMFMediaType t, Guid key) { t.GetUINT32(key, out int v); return v; }
        private static IMFTransform Create(Guid id) => (IMFTransform)Activator.CreateInstance(Type.GetTypeFromCLSID(id, true)!)!;
        private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);

        private static void Start()
        {
            lock (Gate) { if (!_started) { MediaFoundationApi.Startup(); _started = true; } }
        }
    }
}
