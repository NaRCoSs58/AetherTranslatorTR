using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BethesdaTrTranslator.Core.Automation
{
    /// <summary>
    /// Oyun çevirileri sırayla çalışır: ilk giren hemen başlar, ötekiler geliş sırasıyla bekler.
    /// Sırasını bırakan iş (bitti, hata verdi ya da durduruldu) sıradakini kendiliğinden başlatır.
    /// </summary>
    public sealed class GameTurnQueue
    {
        private readonly object _lock = new();
        private readonly LinkedList<TaskCompletionSource<bool>> _waiting = new();
        private bool _busy;

        /// <summary>Şu an çalışan bir iş var mı; yeni gelen beklemek zorunda mı.</summary>
        public bool IsBusy { get { lock (_lock) return _busy; } }

        /// <summary>Sıra gelince biter. Dönen değer kapatılınca sıra sonrakine geçer; iki kez kapatmak zararsızdır.</summary>
        public async Task<IDisposable> EnterAsync(CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            LinkedListNode<TaskCompletionSource<bool>> node;
            lock (_lock)
            {
                if (!_busy) { _busy = true; return new Turn(this); }
                node = _waiting.AddLast(new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
            }
            using (cancellation.Register(() =>
            {
                bool removed;
                lock (_lock)
                {
                    removed = node.List != null;
                    if (removed) _waiting.Remove(node);
                }
                if (removed) node.Value.TrySetCanceled(cancellation);
            }))
                await node.Value.Task;
            return new Turn(this);
        }

        private void Next()
        {
            TaskCompletionSource<bool>? next = null;
            lock (_lock)
            {
                if (_waiting.First is { } first) { next = first.Value; _waiting.RemoveFirst(); }
                else _busy = false;
            }
            next?.TrySetResult(true);
        }

        private sealed class Turn : IDisposable
        {
            private GameTurnQueue? _queue;
            public Turn(GameTurnQueue queue) => _queue = queue;
            public void Dispose() => Interlocked.Exchange(ref _queue, null)?.Next();
        }
    }
}
