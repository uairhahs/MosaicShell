using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public sealed class SmtcAppWindowPolicyTests
    {
        private static readonly AppWindow Editor = new(1, "notes", null, "Code");
        private static readonly AppWindow Browser = new(2, "News - Microsoft Edge", null, "msedge");
        private static readonly AppWindow BrowserPlaying = new(3, "Midnight City - YouTube - Microsoft Edge", null, "msedge");
        private static readonly AppWindow WebApp = new(4, "YouTube Music", "MSEdge._crx_abc", "msedge");
        private static readonly AppWindow Spotify = new(5, "Spotify Premium", null, "Spotify");
        private static readonly AppWindow[] All = [Editor, Browser, BrowserPlaying, WebApp, Spotify];

        [Theory]
        [InlineData("Spotify.exe", 5)]
        [InlineData("MSEdge._crx_abc", 4)]
        public void The_window_is_found_by_program_name_or_taskbar_identity(string appId, int handle)
        {
            _ = SmtcAppWindowPolicy.Pick(All, appId, "Midnight City")!.Handle.Should().Be(handle);
        }

        [Fact]
        public void Among_a_browsers_windows_the_one_showing_the_track_wins_else_the_topmost()
        {
            _ = SmtcAppWindowPolicy.Pick(All, "MSEdge", "Midnight City").Should().Be(BrowserPlaying);
            _ = SmtcAppWindowPolicy.Pick(All, "MSEdge", "Another track").Should().Be(Browser);
        }

        [Theory]
        [InlineData("foobar2000.exe")]
        [InlineData("")]
        [InlineData(null)]
        public void No_match_opens_nothing(string? appId)
        {
            _ = SmtcAppWindowPolicy.Pick(All, appId, "Midnight City").Should().BeNull();
        }
    }
}
