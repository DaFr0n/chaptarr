using System;
using System.Threading;

namespace NzbDrone.Core.Books.Calibre
{
    // An import reads a Calibre id, writes to Calibre, and saves the id. A root folder must not switch
    // to another library in between, or the id would name one of that library's books.
    public class CalibreLibraryLock
    {
        public static readonly CalibreLibraryLock Shared = new CalibreLibraryLock();

        private readonly object _sync = new object();
        private readonly ThreadLocal<int> _depth = new ThreadLocal<int>();
        private int _imports;
        private bool _changing;

        // Imports run alongside each other, and wait only for a library change.
        public IDisposable BeginImport()
        {
            // An import can start another on its own thread; waiting there would block both.
            if (_depth.Value == 0)
            {
                lock (_sync)
                {
                    while (_changing)
                    {
                        Monitor.Wait(_sync);
                    }

                    _imports++;
                }
            }

            _depth.Value++;
            return new Release(() =>
            {
                if (--_depth.Value > 0)
                {
                    return;
                }

                lock (_sync)
                {
                    _imports--;
                    Monitor.PulseAll(_sync);
                }
            });
        }

        // Holds back new imports while the current ones finish. Returns null when they take too long.
        public IDisposable TryBeginLibraryChange(TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            lock (_sync)
            {
                if (_changing)
                {
                    return null;
                }

                _changing = true;
                while (_imports > 0)
                {
                    var remaining = deadline - DateTime.UtcNow;
                    if (remaining <= TimeSpan.Zero)
                    {
                        EndLibraryChange();
                        return null;
                    }

                    Monitor.Wait(_sync, remaining);
                }

                return new Release(EndLibraryChange);
            }
        }

        private void EndLibraryChange()
        {
            lock (_sync)
            {
                _changing = false;
                Monitor.PulseAll(_sync);
            }
        }

        private sealed class Release : IDisposable
        {
            private Action _release;

            public Release(Action release) => _release = release;

            public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
        }
    }
}
