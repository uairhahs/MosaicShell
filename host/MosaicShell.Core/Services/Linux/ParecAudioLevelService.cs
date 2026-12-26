using System.Diagnostics;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>A recorder's raw output, chunk by chunk; a seam so tests never touch real audio.</summary>
    public interface IAudioCapture
    {
        /// <summary>Runs the recorder with these arguments and yields its standard output until it exits or is cancelled.</summary>
        IAsyncEnumerable<byte[]> ReadAsync(IReadOnlyList<string> args, CancellationToken cancellationToken);
    }

    /// <summary>
    /// The Pulse tile's levels on Linux: parec records the default output's monitor (PulseAudio, or PipeWire's PulseAudio
    /// layer) as 32-bit float, the loopback Windows captures. parec runs only between Start and Stop.
    /// </summary>
    /// <remarks>Without parec or a server the sound stays silent and nothing throws.</remarks>
    public sealed class ParecAudioLevelService : IAudioLevelService
    {
        /// <summary>The default output's monitor, as interleaved float32 stereo at 48 kHz with about 25 ms per chunk.</summary>
        public static readonly IReadOnlyList<string> Args =
            ["--device=@DEFAULT_MONITOR@", "--format=float32le", "--rate=48000", "--channels=2", "--latency-msec=25", "--raw"];

        private const int Channels = 2;
        private const int FrameBytes = Channels * sizeof(float);

        private readonly IAudioCapture _capture;
        private readonly ProcessPactl? _ownedCapture;
        private readonly Lock _gate = new();
        private readonly AudioSampleWindow _window = new();
        private CancellationTokenSource? _run;

        public ParecAudioLevelService(IAudioCapture? capture = null)
        {
            _ownedCapture = capture is null ? ProcessPactl.Parec() : null;
            _capture = capture ?? _ownedCapture!;
        }

        public int SampleRate => 48000;

        public void CopyLatest(Span<float> mono)
        {
            _window.CopyTo(mono);
        }

        public void Start()
        {
            CancellationTokenSource run;
            lock (_gate)
            {
                if (_run is not null)
                {
                    return;
                }

                run = new CancellationTokenSource();
                _run = run;
            }

            _ = Task.Run(() => RunAsync(run.Token));
        }

        public void Stop()
        {
            CancellationTokenSource? run;
            lock (_gate)
            {
                run = _run;
                _run = null;
            }

            run?.Cancel();
            run?.Dispose();
        }

        public void Dispose()
        {
            Stop();
            _ownedCapture?.Dispose();
        }

        private async Task RunAsync(CancellationToken ct)
        {
            byte[] carry = [];
            try
            {
                await foreach (byte[] chunk in _capture.ReadAsync(Args, ct).ConfigureAwait(false))
                {
                    // A frame can straddle two reads; keep its first bytes for the next one.
                    byte[] data = carry.Length == 0 ? chunk : [.. carry, .. chunk];
                    int whole = data.Length / FrameBytes * FrameBytes;
                    carry = data[whole..];
                    if (whole > 0)
                    {
                        _window.Append(data.AsSpan(0, whole), Channels);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped.
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ParecLevels] {ex.Message}");
            }
        }
    }
}
