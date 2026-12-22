using FluentAssertions;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.HubShell;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// Feedback in three places instead of one status line: a toast for a finished action (with Undo where it applies),
    /// a banner on Home for something that needs attention, and the Settings page laid out the same on every desktop,
    /// in words that never promise a tray GNOME does not have.
    /// </summary>
    public sealed class HubFeedbackTests
    {
        private static readonly DesktopFeatures Windows = DesktopFeatures.Resolve(true, null);
        private static readonly DesktopFeatures Gnome = DesktopFeatures.Resolve(false, "GNOME");

        [Fact]
        public void A_toast_for_a_finished_action_goes_by_itself()
        {
            HubToast toast = HubToast.Done("Saved.");

            _ = toast.Message.Should().Be("Saved.");
            _ = toast.UndoLabel.Should().BeNull();
            _ = toast.StaysMs.Should().Be(HubToast.PlainMs);
        }

        [Fact]
        public void A_toast_with_Undo_stays_long_enough_to_use_it()
        {
            HubToast toast = HubToast.Undoable("Removed Chrono.");

            _ = toast.UndoLabel.Should().Be("Undo");
            _ = toast.StaysMs.Should().BeGreaterThan(HubToast.PlainMs);
        }

        [Fact]
        public void An_update_banner_names_the_version()
        {
            _ = HubBanner.UpdateReady("1.4.0").Should().Be("MosaicShell 1.4.0 is ready to install.");
        }

        [Fact]
        public void Closing_offers_two_real_choices_each_saying_what_happens()
        {
            IReadOnlyList<CloseChoice> choices = HubSettingsLayout.CloseChoices(Windows);

            _ = choices.Select(c => c.KeepsRunning).Should().Equal(true, false);
            _ = choices[0].Label.Should().Be("Keep running in the tray");
            _ = choices[0].Consequence.Should().Be("Closing hides this window. Open it again from the tray icon.");
            _ = choices[1].Label.Should().Be("Quit MosaicShell");
            _ = choices[1].Consequence.Should().Be("Closing this window stops every module.");
        }

        [Fact]
        public void On_GNOME_keeping_running_points_at_the_icon_in_the_top_bar()
        {
            CloseChoice keep = HubSettingsLayout.CloseChoices(Gnome)[0];

            _ = keep.Label.Should().Be("Keep running in the top bar");
            _ = keep.Consequence.Should().Be("Closing hides this window. Open it again from the MosaicShell icon in the top bar.");
        }

        [Fact]
        public void Without_a_tray_keeping_running_says_how_to_come_back()
        {
            CloseChoice keep = HubSettingsLayout.CloseChoices(DesktopFeatures.Resolve(false, "Hyprland"))[0];

            _ = keep.Label.Should().Be("Keep running in the background");
            _ = keep.Consequence.Should().Be(
                "Closing hides this window. A tray icon is not available on Hyprland yet, so open MosaicShell again from your apps to bring it back.");
        }

        [Fact]
        public void Starting_out_of_the_way_names_the_place_the_desktop_has()
        {
            _ = HubSettingsLayout.StartInTray(Windows).Should().Be(new StartInTrayText(
                "Start minimized to the tray", "At sign-in, this window stays closed. Open it from the tray icon."));
            _ = HubSettingsLayout.StartInTray(Gnome).Should().Be(new StartInTrayText(
                "Start minimized to the top bar", "At sign-in, this window stays closed. Open it from the MosaicShell icon in the top bar."));
            _ = HubSettingsLayout.StartInTray(DesktopFeatures.Resolve(false, "Hyprland")).Should().Be(new StartInTrayText(
                "Start in the background", "At sign-in, this window stays closed. Open MosaicShell from your apps to see it."));
        }

        [Fact]
        public void GNOMEs_tray_is_MosaicShells_icon_in_the_top_bar()
        {
            _ = Gnome.Has(DesktopFeature.Tray).Should().BeTrue();
            _ = Windows.Has(DesktopFeature.Tray).Should().BeTrue();
            _ = DesktopFeatures.Resolve(false, "KDE").Has(DesktopFeature.Tray).Should().BeTrue();
            _ = DesktopFeatures.Resolve(false, "Hyprland").MissingText(DesktopFeature.Tray)
                .Should().Be("A tray icon is not available on Hyprland yet.");
        }

        [Fact]
        public void On_Linux_the_update_hint_says_how_updating_works_there()
        {
            _ = HubSettingsLayout.UpdateHint(isWindows: false, AppPackageInfo.Unpackaged)
                .Should().Be("Checks GitHub for a newer release and opens the install instructions. Run the install command again to update.");
        }

        [Fact]
        public void The_Store_copy_says_the_Store_updates_it_and_never_mentions_GitHub()
        {
            string hint = HubSettingsLayout.UpdateHint(isWindows: true, new AppPackageInfo("Publisher.MosaicShell_abc123"));

            _ = hint.Should().Be("The Microsoft Store keeps this copy up to date. Check for updates opens its Store page.");
        }

        [Fact]
        public void Setup_and_the_portable_zip_check_GitHub_and_install()
        {
            _ = HubSettingsLayout.UpdateHint(isWindows: true, AppPackageInfo.Unpackaged)
                .Should().Be("Checks GitHub for a newer release and installs it.");
        }

        [Fact]
        public void Browser_media_says_whether_Grout_is_connected()
        {
            _ = HubSettingsLayout.BrowserMediaStatus(1).Should().Be("Grout is connected.");
            _ = HubSettingsLayout.BrowserMediaStatus(2).Should().Be("Grout is connected in 2 browsers.");
            _ = HubSettingsLayout.BrowserMediaStatus(0).Should().Be(
                "Grout is not connected. Install it in your browser, then open YouTube Music, YouTube, Spotify or SoundCloud.");
            _ = HubSettingsLayout.BrowserMediaStatus(null).Should().Be("This build does not read browser media.");
        }

        [Theory]
        [InlineData(2, GroutLight.Connected)]
        [InlineData(1, GroutLight.Connected)]
        [InlineData(0, GroutLight.Disconnected)]
        [InlineData(null, GroutLight.None)]
        public void Grouts_light_is_green_when_connected_and_red_when_not(int? connections, GroutLight light)
        {
            _ = HubSettingsLayout.GroutLightFor(connections).Should().Be(light);
        }

        [Fact]
        public void Grout_has_one_place_to_get_it()
        {
            _ = HubSettingsLayout.GroutStoreUrl.Should().StartWith("https://chromewebstore.google.com/detail/grout/");
            _ = HubSettingsLayout.OffersGroutInstall(0).Should().BeTrue();
            _ = HubSettingsLayout.OffersGroutInstall(1).Should().BeFalse();
            _ = HubSettingsLayout.OffersGroutInstall(null).Should().BeFalse();
        }

        [Fact]
        public void The_media_stack_counts_the_browsers_Grout_is_connected_in()
        {
            using CompositeMediaSessionService media = new(new FakeMediaSessionService(), new CountedSource(2), new CountedSource(1));

            _ = media.BrowserConnections.Should().Be(3);
        }

        private sealed class CountedSource(int connections) : IBrowserMediaSource, IBrowserConnectionStatus
        {
            public int BrowserConnections => connections;

            public BrowserPlayerSnapshot? Active => null;

            public event EventHandler? Changed { add { } remove { } }

            public Task SetLikedAsync(bool liked)
            {
                return Task.CompletedTask;
            }

            public Task SetDislikedAsync(bool disliked)
            {
                return Task.CompletedTask;
            }

            public Task ToggleShuffleAsync()
            {
                return Task.CompletedTask;
            }

            public Task ToggleRepeatAsync()
            {
                return Task.CompletedTask;
            }

            public void Dispose()
            {
            }
        }
    }
}
