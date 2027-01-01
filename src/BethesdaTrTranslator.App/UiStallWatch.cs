using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Pencere 1 saniyeden uzun cevap vermezse süreyi ve o anki adımı dosyaya yazar.
    /// </summary>
    internal sealed class UiStallWatch : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly string _logPath;
        private readonly Func<string> _step;
        private readonly int _thresholdMs;
        private readonly Timer _timer;
        private int _pending;

        public UiStallWatch(Dispatcher dispatcher, string logPath, Func<string> step, int thresholdMs = 1000)
        {
            _dispatcher = dispatcher;
            _logPath = logPath;
            _step = step;
            _thresholdMs = thresholdMs;
            _timer = new Timer(_ => Probe(), null, 0, 200);
        }

        private void Probe()
        {
            if (Interlocked.Exchange(ref _pending, 1) == 1) return;
            var watch = Stopwatch.StartNew();
            string before = _step();
            int gen2 = GC.CollectionCount(2);
            // Input önceliği: fare/klavye ne kadar bekliyorsa o ölçülür.
            _dispatcher.InvokeAsync(() =>
            {
                Volatile.Write(ref _pending, 0);
                long ms = watch.ElapsedMilliseconds;
                if (ms < _thresholdMs) return;
                try
                {
                    File.AppendAllText(_logPath,
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {ms} ms  adım={before} -> {_step()}  gc2=+{GC.CollectionCount(2) - gen2}{Environment.NewLine}");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }, DispatcherPriority.Input);
        }

        public void Dispose() => _timer.Dispose();
    }
}
