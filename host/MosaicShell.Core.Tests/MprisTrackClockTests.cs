using FluentAssertions;
using MosaicShell.Core.Services.Mpris;

namespace MosaicShell.Core.Tests
{
    /// <summary>Clock behaviour measured on YouTube Music in a Chromium browser on Plasma. Readings are in seconds.</summary>
    public class MprisTrackClockTests
    {
        private static readonly MprisTimelineMatch Song = new("Song", "browser", 165_000_000);

        private readonly MprisTrackClock _clock = new();

        private double Read(double at, double mirror, double browser, MprisTimelineMatch? track = null)
        {
            return _clock.Read(track ?? Song, (long)(mirror * 1e6), (long)(browser * 1e6), DateTimeOffset.UnixEpoch.AddSeconds(at)) / 1e6;
        }

        [Fact]
        public void Time_spent_paused_is_not_counted_after_resuming()
        {
            _ = Read(0, 299, 15).Should().Be(15);
            _ = Read(5, 304, 20).Should().Be(20);
            _ = Read(25, 304, 20).Should().Be(20);

            _ = Read(26, 305, 41).Should().Be(21);
            _ = Read(36, 315, 51).Should().Be(31);
        }

        [Fact]
        public void A_seek_moves_both_clocks()
        {
            _ = Read(0, 299, 15);

            _ = Read(10, 384, 100).Should().Be(100);
        }

        [Fact]
        public void A_browser_player_that_reports_a_seek_late_is_still_followed()
        {
            _ = Read(0, 299, 15);
            _ = Read(10, 384, 25);

            _ = Read(10.5, 384.5, 100.5).Should().Be(100.5);
            _ = Read(20, 394, 110).Should().Be(110);
        }

        [Fact]
        public void A_page_that_starts_its_clock_again_is_measured_again()
        {
            _ = Read(0, 299, 15);

            _ = Read(10, 1, 1).Should().Be(1);
        }

        [Fact]
        public void A_track_repeating_on_the_same_clock_starts_from_zero()
        {
            _ = Read(0, 299, 15);
            _ = Read(149, 448, 164);

            _ = Read(151, 450, 1).Should().Be(1);
            _ = _clock.Corrected.Should().BeTrue();
        }

        [Fact]
        public void The_next_track_on_the_same_clock_gets_its_own_start()
        {
            _ = Read(0, 299, 15);

            _ = Read(1, 300, 0.5, new MprisTimelineMatch("Next", "browser", 90_000_000)).Should().Be(0.5);
        }

        [Fact]
        public void The_position_never_passes_the_end()
        {
            _ = Read(0, 299, 164);

            _ = Read(4, 303, 165).Should().Be(165);
        }
    }
}
