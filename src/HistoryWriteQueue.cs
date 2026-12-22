using System;
using System.Threading.Tasks;

namespace Clipman
{
    internal sealed class HistoryWriteQueue
    {
        private readonly object sync = new object();
        private Task tail = Task.FromResult(false);

        public Task<T> Enqueue<T>(Func<T> write)
        {
            lock (sync)
            {
                // A failed write still releases the next queued operation.
                var work = tail.ContinueWith(_ => write(), TaskScheduler.Default);
                tail = work;
                return work;
            }
        }

        public Task Drain()
        {
            lock (sync)
            {
                return tail.ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }
}
