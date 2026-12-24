namespace MosaicShell.Core.Services.Mpris
{
    /// <summary>
    /// Where a mirrored track is, from two clocks that are each half right. The mirror's follows playback exactly but
    /// starts before the track (<see cref="MprisPolicy.TimelineSource"/>). The browser's own starts with the track but
    /// counts time spent paused once playback resumes. So the browser's gives the track's start on the mirror's clock,
    /// and the mirror's gives the position from there.
    /// </summary>
    public sealed class MprisTrackClock
    {
        /// <summary>A mirror reading this far from where playback could have taken it is a seek or a reloaded page.</summary>
        private const long JumpMicros = 2_000_000;

        /// <summary>A start that moves less than this is reading jitter.</summary>
        private const long CorrectionMicros = 1_000_000;

        /// <summary>After a new track or a jump, how long the two players may take to agree on it.</summary>
        private static readonly TimeSpan Settling = TimeSpan.FromSeconds(3);

        private MprisTimelineMatch? _track;
        private long _start;
        private long _lastMirror;
        private DateTimeOffset _lastRead;
        private DateTimeOffset _settledAt;

        /// <summary>Whether the last reading moved the track's start, so the position may rightly go backwards.</summary>
        public bool Corrected { get; private set; }

        /// <summary>Takes one reading of both clocks and returns the position in the track.</summary>
        public long Read(MprisTimelineMatch track, long mirrorMicros, long browserMicros, DateTimeOffset now)
        {
            long moved = mirrorMicros - _lastMirror;
            bool jumped = moved < -JumpMicros || moved > (now - _lastRead).TotalMicroseconds + JumpMicros;
            bool restarted = track != _track || jumped;
            if (restarted)
            {
                _settledAt = now + Settling;
            }

            // The browser's clock only ever errs ahead, which puts the start too early; a later start is always better.
            long seen = mirrorMicros - browserMicros;
            long start = restarted || now < _settledAt ? seen : Math.Max(_start, seen);
            Corrected = restarted || Math.Abs(start - _start) >= CorrectionMicros;
            _track = track;
            _start = start;
            _lastMirror = mirrorMicros;
            _lastRead = now;
            return Math.Clamp(mirrorMicros - start, 0, Math.Max(0, track.LengthMicros));
        }
    }
}
