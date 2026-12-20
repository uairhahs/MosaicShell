namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Holds the current default audio endpoint and re-resolves it when it goes missing, goes stale or is marked stale.
    /// Binding once at construction breaks at log-on, when the shell starts before the default device exists or while
    /// Windows is still settling it, and again whenever the default device changes later.
    /// <para>
    /// Windows raises device changes on its audio callback thread, and releasing an endpoint waits for that thread. So
    /// <see cref="MarkStale"/> never takes the lock, and a replaced endpoint is released only after the lock is let go.
    /// Either one waiting on the other deadlocked the Host on a default-device switch.
    /// </para>
    /// </summary>
    public sealed class DefaultEndpointBinding<T>(Func<T?> resolve, Action<T>? onBound = null, Action<T>? onUnbound = null)
        : IDisposable where T : class
    {
        private readonly Func<T?> _resolve = resolve;
        private readonly Action<T>? _onBound = onBound;
        private readonly Action<T>? _onUnbound = onUnbound;
        private readonly Lock _gate = new();
        private T? _current;
        private int _markedGeneration;
        private int _boundGeneration = -1; // the marked generation _current was resolved at; -1 = must resolve
        private bool _disposed;

        /// <summary>Forces the next use to resolve the default endpoint again. Never waits, from any thread.</summary>
        public void MarkStale()
        {
            _ = Interlocked.Increment(ref _markedGeneration);
        }

        /// <summary>
        /// Runs <paramref name="operation"/> against the current endpoint. A failure rebinds and retries once; if there is
        /// still no usable endpoint the <paramref name="fallback"/> is returned rather than throwing.
        /// </summary>
        public TResult Run<TResult>(Func<T, TResult> operation, TResult fallback)
        {
            List<T> retired = [];
            try
            {
                lock (_gate)
                {
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        T? endpoint = Bind(retired);
                        if (endpoint is null)
                        {
                            return fallback;
                        }

                        try
                        {
                            return operation(endpoint);
                        }
                        catch (Exception)
                        {
                            _boundGeneration = -1;
                        }
                    }

                    return fallback;
                }
            }
            finally
            {
                Release(retired);
            }
        }

        private T? Bind(List<T> retired)
        {
            if (_disposed)
            {
                return null;
            }

            int generation = Volatile.Read(ref _markedGeneration);
            if (_current is not null && _boundGeneration == generation)
            {
                return _current;
            }

            T? next = null;
            try
            {
                next = _resolve();
            }
            catch (Exception)
            {
                // No usable default endpoint yet; the next use tries again.
            }

            Detach(retired);
            _current = next;
            // A change marked while resolving leaves the generation behind, so the next use resolves again.
            _boundGeneration = next is null ? -1 : generation;
            if (next is not null)
            {
                _onBound?.Invoke(next);
            }

            return next;
        }

        private void Detach(List<T> retired)
        {
            if (_current is null)
            {
                return;
            }

            retired.Add(_current);
            _current = null;
        }

        private void Release(List<T> retired)
        {
            foreach (T old in retired)
            {
                try
                {
                    _onUnbound?.Invoke(old);
                }
                catch (Exception)
                {
                    // The old endpoint may already be gone.
                }
            }
        }

        public void Dispose()
        {
            List<T> retired = [];
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                Detach(retired);
            }

            Release(retired);
        }
    }
}
