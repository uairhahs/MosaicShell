using System.Buffers.Binary;

namespace MosaicShell.Core.Services
{
    /// <summary>
    /// The newest <see cref="AudioSpectrum.Size"/> samples of what is playing, mixed to mono. A recorder thread appends
    /// while the UI thread reads.
    /// </summary>
    public sealed class AudioSampleWindow(TimeProvider? clock = null)
    {
        /// <summary>A recorder that has sent nothing for this long is taken as silence: some send nothing while nothing plays.</summary>
        public static readonly TimeSpan SilentAfter = TimeSpan.FromMilliseconds(200);

        private readonly TimeProvider _clock = clock ?? TimeProvider.System;
        private readonly Lock _gate = new();
        private readonly float[] _ring = new float[AudioSpectrum.Size];
        private int _next;
        private DateTimeOffset _appendedAt = DateTimeOffset.MinValue;

        /// <summary>
        /// Appends whole frames of little-endian 32-bit float samples, interleaved by channel. A partial frame at the end
        /// is dropped. The mix is that of a stereo output however many channels there are: most sound leaves the others
        /// of a surround output empty, and counting them would make it quieter.
        /// </summary>
        public void Append(ReadOnlySpan<byte> frames, int channels, float gain = 1)
        {
            int frameBytes = channels * sizeof(float);
            float scale = gain / Math.Min(channels, 2);
            lock (_gate)
            {
                for (; frames.Length >= frameBytes; frames = frames[frameBytes..])
                {
                    float sum = 0;
                    for (int c = 0; c < channels; c++)
                    {
                        sum += BinaryPrimitives.ReadSingleLittleEndian(frames[(c * sizeof(float))..]);
                    }

                    _ring[_next] = sum * scale;
                    _next = (_next + 1) % _ring.Length;
                }

                _appendedAt = _clock.GetUtcNow();
            }
        }

        /// <summary>Copies the newest samples, oldest first; all zero once the recorder has gone quiet.</summary>
        public void CopyTo(Span<float> latest)
        {
            lock (_gate)
            {
                if (_clock.GetUtcNow() - _appendedAt > SilentAfter)
                {
                    latest.Clear();
                    return;
                }

                int start = _next + _ring.Length - latest.Length;
                for (int i = 0; i < latest.Length; i++)
                {
                    latest[i] = _ring[(start + i) % _ring.Length];
                }
            }
        }
    }
}
