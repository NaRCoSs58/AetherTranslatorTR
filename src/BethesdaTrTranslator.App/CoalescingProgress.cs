using System;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Progress&lt;T&gt; her raporu UI kuyruğuna ekler; binlerce rapor "Yanıt vermiyor"a yol açar.
    /// Bu sınıf kuyrukta en fazla bir bekleyen çağrı tutar ve yalnızca en son raporu iletir.
    /// <paramref name="mustDeliver"/> true dönen raporlar (ör. faz değişimi/bitiş) atlanmadan ayrıca iletilir.
    /// </summary>
    internal sealed class CoalescingProgress<T> : IProgress<T> where T : class
    {
        private readonly Dispatcher _dispatcher;
        private readonly Action<T> _handler;
        private readonly Func<T, T?, bool> _mustDeliver;
        private readonly object _gate = new();
        private T? _latest;
        private T? _lastReported;
        private bool _pending;

        public CoalescingProgress(Dispatcher dispatcher, Action<T> handler, Func<T, T?, bool> mustDeliver)
        {
            _dispatcher = dispatcher;
            _handler = handler;
            _mustDeliver = mustDeliver;
        }

        public void Report(T value)
        {
            bool important;
            lock (_gate)
            {
                important = _mustDeliver(value, _lastReported);
                _lastReported = value;
                if (important)
                    _latest = null; // bekleyen eski rapor yenisinin üstüne yazmasın
                else
                {
                    _latest = value;
                    if (_pending) return;
                    _pending = true;
                }
            }

            if (important)
            {
                _dispatcher.BeginInvoke(() => _handler(value), DispatcherPriority.Background); // Normal > Input: fazla rapor tıklamaları bekletiyordu
                return;
            }

            _dispatcher.BeginInvoke(() =>
            {
                T? v;
                lock (_gate) { v = _latest; _latest = null; _pending = false; }
                if (v != null) _handler(v);
            }, DispatcherPriority.Background);
        }
    }
}
