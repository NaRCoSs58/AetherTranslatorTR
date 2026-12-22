using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Bitiş sesleri sırası. Sesler aynı yükseklikte duyulsun diye eşitlenir (New Vegas ve Oblivion parçaları diğerlerinin
    /// onda biri kadar kısıktı, çalmıyor sanılıyordu) ve baştaki sessizlik atlanır.
    /// </summary>
    internal sealed class CompletionSoundQueue
    {
        private const double Seconds = 5.0, FadeSeconds = 1.2, TargetLevel = 0.16;
        private readonly Func<string?, double, Task> _play;
        private readonly TimeSpan _gather;
        private readonly Queue<(string Path, double Volume)> _waiting = new();
        private bool _running;

        /// <param name="play">Dosya yolu; ortak bitiş sesi için null.</param>
        public CompletionSoundQueue(Func<string?, double, Task> play, TimeSpan? gather = null)
        {
            _play = play;
            _gather = gather ?? TimeSpan.FromMilliseconds(1200);
        }

        public void Enqueue(string path, double volume)
        {
            lock (_waiting)
            {
                _waiting.Enqueue((path, volume));
                if (_running) return;
                _running = true;
            }
            _ = Task.Run(RunAsync);
        }

        private async Task RunAsync()
        {
            await Task.Delay(_gather); // aynı anda bitenler birlikte görülsün
            while (true)
            {
                string? path;
                double volume;
                lock (_waiting)
                {
                    if (_waiting.Count == 0) { _running = false; return; }
                    (path, volume) = _waiting.Dequeue();
                    if (_waiting.Count >= 2) { _waiting.Clear(); path = null; }
                }
                try { await _play(path, volume); }
                catch (Exception) { } // ses aygıtı yoksa bildirim yine görünür
            }
        }

        public static async Task Play(string? path, double volume)
        {
            float[] samples;
            WaveFormat format;
            try
            {
                if (path == null) (samples, format) = Together();
                else if (File.Exists(path)) (samples, format) = Load(path);
                else { SystemSounds.Asterisk.Play(); await Task.Delay(1500); return; } // ses dosyası yoksa Windows bildirim sesi
            }
            catch (Exception ex) when (ex is COMException or IOException or InvalidOperationException or ArgumentException)
            {
                SystemSounds.Asterisk.Play();
                await Task.Delay(1500);
                return;
            }
            Level(samples, format, Math.Clamp(volume, 0.1, 1.0));
            var bytes = new byte[samples.Length * 4];
            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
            using var stream = new RawSourceWaveStream(bytes, 0, bytes.Length, format);
            using var output = new WasapiOut(AudioClientShareMode.Shared, 200);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            output.PlaybackStopped += (_, _) => done.TrySetResult();
            output.Init(stream);
            output.Play();
            await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(Seconds + 3)));
        }

        internal static (float[] Samples, WaveFormat Format) Load(string path)
        {
            using var reader = new MediaFoundationReader(path);
            var source = reader.ToSampleProvider();
            var format = source.WaveFormat;
            int perSecond = format.SampleRate * format.Channels;
            var buffer = new float[(int)(perSecond * (Seconds + 3))];
            int count = 0, read;
            while (count < buffer.Length && (read = source.Read(buffer, count, Math.Min(perSecond, buffer.Length - count))) > 0) count += read;
            int start = 0;
            while (start < count && Math.Abs(buffer[start]) < 0.004f) start++;
            start -= start % format.Channels;
            if (start >= count) start = 0;
            int length = Math.Min(count - start, (int)(Seconds * format.SampleRate) * format.Channels);
            return (buffer[start..(start + length)], WaveFormat.CreateIeeeFloatWaveFormat(format.SampleRate, format.Channels));
        }

        /// <summary>Ortalama yüksekliği eşitler, tepeyi kırpmaz, sonu kısar.</summary>
        internal static void Level(float[] samples, WaveFormat format, double volume)
        {
            double sum = 0, peak = 0.0001;
            foreach (float v in samples) { sum += v * v; peak = Math.Max(peak, Math.Abs(v)); }
            double rms = Math.Sqrt(sum / Math.Max(1, samples.Length));
            double gain = rms < 0.0005 ? 1 : Math.Min(TargetLevel / rms, 0.95 / peak);
            int fade = Math.Min(samples.Length, (int)(FadeSeconds * format.SampleRate) * format.Channels);
            for (int i = 0; i < samples.Length; i++)
                samples[i] *= (float)(gain * volume * Math.Min(1.0, (samples.Length - i) / (double)Math.Max(1, fade)));
        }

        /// <summary>Üç iş birden bitince: programın kendi ürettiği, giderek açılan korno benzeri akor.</summary>
        internal static (float[] Samples, WaveFormat Format) Together()
        {
            const int rate = 44100;
            var samples = new float[(int)(rate * 4.2)];
            var notes = new[] { (Hz: 146.83, At: 0.0), (Hz: 220.0, At: 0.35), (Hz: 293.66, At: 0.7), (Hz: 369.99, At: 1.05), (Hz: 73.42, At: 1.05) };
            foreach (var (hz, at) in notes)
                for (int i = (int)(at * rate); i < samples.Length; i++)
                {
                    double t = i / (double)rate - at, attack = Math.Min(1, t / 0.12), body = attack * Math.Exp(-t * 0.55), tone = 0;
                    for (int h = 1; h <= 6; h++) tone += Math.Sin(2 * Math.PI * hz * h * t + 0.02 * Math.Sin(2 * Math.PI * 5 * t)) / (h * (1 + (h - 1) * (1 - 0.6 * attack)));
                    samples[i] += (float)(tone * body * 0.12);
                }
            return (samples, WaveFormat.CreateIeeeFloatWaveFormat(rate, 1));
        }
    }
}
