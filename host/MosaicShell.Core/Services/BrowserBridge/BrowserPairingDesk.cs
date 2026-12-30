namespace MosaicShell.Core.Services.BrowserBridge
{
    public enum BrowserPairingStep
    {
        /// <summary>Not pairing; a browser that asks is told so.</summary>
        Closed = 0,

        /// <summary>The person chose Pair Grout; the first browser to start gets the attempt.</summary>
        Waiting = 1,

        /// <summary>The code is on show.</summary>
        Compare = 2,

        /// <summary>The person agreed here, and has not yet in the browser.</summary>
        Confirmed = 3,

        /// <summary>The last attempt ended without a pairing.</summary>
        Stopped = 4,
    }

    /// <summary>
    /// Where a person opens pairing, compares the code and agrees. One attempt at a time, five minutes at most
    /// (Grout's docs/pairing.md). Safe from any thread.
    /// </summary>
    public sealed class BrowserPairingDesk(TimeProvider clock) : IDisposable
    {
        public static readonly TimeSpan OpenFor = TimeSpan.FromMinutes(5);

        private readonly Lock _gate = new();
        private Attempt? _current;
        private ITimer? _limit;

        public BrowserPairingStep Step { get; private set; }

        public string? Code { get; private set; }

        public event EventHandler? Changed;

        /// <summary>One browser's go at pairing. <see cref="Ended"/> fires when it is cancelled or out of time.</summary>
        public sealed class Attempt
        {
            internal CancellationTokenSource Source { get; } = new();

            internal TaskCompletionSource Agreed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public CancellationToken Ended => Source.Token;

            /// <summary>Completes when the person chooses Codes match here.</summary>
            public Task AgreedHere => Agreed.Task;
        }

        public void Open()
        {
            lock (_gate)
            {
                End(BrowserPairingStep.Waiting);
                _limit = clock.CreateTimer(_ => Expire(), null, OpenFor, Timeout.InfiniteTimeSpan);
            }

            Raise();
        }

        /// <summary>Takes the open attempt, or null when pairing is not open or another browser has it.</summary>
        public Attempt? TryBegin()
        {
            lock (_gate)
            {
                return Step == BrowserPairingStep.Waiting && _current is null ? _current = new Attempt() : null;
            }
        }

        public bool IsOpen
        {
            get
            {
                lock (_gate)
                {
                    return Step == BrowserPairingStep.Waiting && _current is null;
                }
            }
        }

        public void Show(Attempt attempt, string code)
        {
            lock (_gate)
            {
                if (_current != attempt)
                {
                    return;
                }

                (Step, Code) = (BrowserPairingStep.Compare, code);
            }

            Raise();
        }

        public void Confirm()
        {
            lock (_gate)
            {
                if (Step != BrowserPairingStep.Compare)
                {
                    return;
                }

                Step = BrowserPairingStep.Confirmed;
                _ = _current!.Agreed.TrySetResult();
            }

            Raise();
        }

        public void Cancel()
        {
            lock (_gate)
            {
                End(BrowserPairingStep.Closed);
            }

            Raise();
        }

        /// <summary>The attempt is over, with a pairing or without. Does nothing when it was cancelled meanwhile.</summary>
        public void Finish(Attempt attempt, bool paired)
        {
            lock (_gate)
            {
                if (_current != attempt)
                {
                    return;
                }

                End(paired ? BrowserPairingStep.Closed : BrowserPairingStep.Stopped);
            }

            Raise();
        }

        public void Dispose()
        {
            lock (_gate)
            {
                End(BrowserPairingStep.Closed);
            }
        }

        private void Expire()
        {
            lock (_gate)
            {
                if (Step is BrowserPairingStep.Closed or BrowserPairingStep.Stopped)
                {
                    return;
                }

                End(BrowserPairingStep.Stopped);
            }

            Raise();
        }

        private void End(BrowserPairingStep step)
        {
            _limit?.Dispose();
            _limit = null;
            // Cancelled off this thread, since what waits on it may call back here.
            _ = _current?.Source.CancelAsync();
            _current = null;
            (Step, Code) = (step, null);
        }

        private void Raise()
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
