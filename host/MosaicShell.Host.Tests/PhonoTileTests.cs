using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Phono;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>The Phono widget on screen: its size, its corners, and buttons that show only where they can be used.</summary>
    public sealed class PhonoTileTests : HeadlessHostTest
    {
        private static readonly MediaSessionInfo Track = new(
            "Evening Light", "Sample Artist", "app", IsPlaying: true, PositionSeconds: 60, DurationSeconds: 240, LikeRating: 0, Capabilities: BrowserMediaCapabilities.Rating | BrowserMediaCapabilities.Dislike);

        private readonly FakeMediaSessionService _media = new() { Current = Track };

        private static void Save(string style, Action<PhonoSettings>? change = null)
        {
            PhonoSettings settings = ModuleSettingsStore.Load(ModuleIds.Phono, () => new PhonoSettings());
            PhonoLook.Choose(settings, style);
            change?.Invoke(settings);
            ModuleSettingsStore.Save(ModuleIds.Phono, settings);
        }

        private TileOverlayWindow Open()
        {
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Phono, new PhonoTileView(_media, new FakeSystemAccent(), () => true));
            HeadlessPump.For(50);
            return window;
        }

        private static Button Named(TileOverlayWindow window, string name)
        {
            return window.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == name);
        }

        private static void Click(TileOverlayWindow window, Button button)
        {
            Point at = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseMove(at);
            HeadlessPump.For(20);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            HeadlessPump.For(20);
        }

        private static bool Says(TileOverlayWindow window, string text)
        {
            return window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text && t.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void The_window_takes_each_looks_size_and_corners_as_soon_as_it_is_saved()
        {
            Save("Compact");
            TileOverlayWindow window = Open();
            PhonoTileView view = window.GetVisualDescendants().OfType<PhonoTileView>().Single();
            (string Style, bool Round, int Scale, Size Size, double Corner)[] looks =
            [
                ("Compact", false, 100, new(372, 128), 16),
                ("Square", false, 100, new(256, 256), 20),
                ("Square", true, 100, new(256, 312), 20),
                ("Square", false, 200, new(512, 512), 40),
            ];
            foreach ((string style, bool round, int scale, Size size, double corner) in looks)
            {
                Save(style, s => (s.RoundCover, s.Scale) = (round, scale));

                _ = HeadlessPump.Until(() => window.ClientSize == size && Math.Abs(view.Corner - corner) < 0.1)
                    .Should().BeTrue($"{style} {round} {scale}: {window.ClientSize}, {view.Corner}");
            }

            window.Close();
        }

        [AvaloniaTheory]
        [InlineData("Compact", false)]
        [InlineData("Square", false)]
        [InlineData("Square", true)]
        public void A_click_on_the_cover_or_the_names_opens_the_playing_app_and_a_drag_does_not(string style, bool round)
        {
            Save(style, s => s.RoundCover = round);
            TileOverlayWindow window = Open();
            Point cover = style == "Compact" ? new(60, 60) : round ? new(128, 60) : new(128, 40);
            Point title = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == Track.Title).TranslatePoint(new Point(20, 8), window)!.Value;
            foreach ((Point at, int calls) in new[] { (cover, 1), (title, 2) })
            {
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                HeadlessPump.For(20);

                _ = _media.OpenAppCalls.Should().Be(calls, $"{at}");
            }

            window.MouseDown(cover, MouseButton.Left);
            window.MouseMove(cover + new Point(12, 0));
            window.MouseUp(cover + new Point(12, 0), MouseButton.Left);
            HeadlessPump.For(20);

            _ = _media.OpenAppCalls.Should().Be(2, "that was a drag");
            window.Close();
        }

        [AvaloniaTheory]
        [InlineData("Compact", false)]
        [InlineData("Square", false)]
        [InlineData("Square", true)]
        public void The_buttons_reach_the_player(string style, bool round)
        {
            Save(style, s => s.RoundCover = round);
            TileOverlayWindow window = Open();

            Click(window, Named(window, "Pause"));
            _ = _media.Current!.IsPlaying.Should().BeFalse();
            _ = Named(window, "Play").IsEffectivelyVisible.Should().BeTrue();

            Click(window, Named(window, "Like"));
            _ = _media.LikeAsked.Should().BeTrue();
            Click(window, Named(window, "Remove like"));
            _ = _media.LikeAsked.Should().BeFalse();

            Click(window, Named(window, "Like"));
            Click(window, Named(window, "Dislike"));
            _ = _media.DislikeAsked.Should().BeTrue();
            _ = Named(window, "Like").IsVisible.Should().BeTrue("a track is not both");
            Click(window, Named(window, "Remove dislike"));
            _ = _media.DislikeAsked.Should().BeFalse();
            window.Close();
        }

        [AvaloniaTheory]
        [InlineData(false)]
        [InlineData(true)]
        public void Square_keeps_its_buttons_away_until_it_is_pointed_at(bool round)
        {
            Save("Square", s => s.RoundCover = round);
            TileOverlayWindow window = Open();
            Control over = Named(window, "Pause").GetVisualAncestors().OfType<Panel>().Last(p => p.Opacity == 0);

            // A corner, where the round cover leaves the card empty.
            window.MouseMove(new Point(24, 24));
            HeadlessPump.For(20);
            _ = over.Opacity.Should().Be(1);

            window.MouseMove(new Point(-50, -50));
            HeadlessPump.For(20);
            _ = over.Opacity.Should().Be(0);

            _ = Named(window, "Pause").Focus(NavigationMethod.Tab);
            HeadlessPump.For(20);
            _ = over.Opacity.Should().Be(1, "the keyboard needs them too");
            window.Close();
        }

        [AvaloniaFact]
        public void The_heart_and_the_thumb_show_only_where_the_player_has_them()
        {
            Save("Compact");
            TileOverlayWindow window = Open();
            foreach (BrowserMediaCapabilities can in new[] { BrowserMediaCapabilities.Rating | BrowserMediaCapabilities.Dislike, BrowserMediaCapabilities.Rating, BrowserMediaCapabilities.None })
            {
                _media.Current = Track with { Capabilities = can };
                HeadlessPump.For(20);

                _ = Named(window, "Like").IsVisible.Should().Be(can.HasFlag(BrowserMediaCapabilities.Rating));
                _ = Named(window, "Dislike").IsVisible.Should().Be(can.HasFlag(BrowserMediaCapabilities.Dislike));
            }

            window.Close();
        }

        [AvaloniaTheory]
        [InlineData("Compact", false)]
        [InlineData("Square", false)]
        [InlineData("Square", true)]
        public void It_says_when_nothing_plays_and_comes_back_with_the_next_track(string style, bool round)
        {
            _media.Current = null;
            Save(style, s => s.RoundCover = round);
            TileOverlayWindow window = Open();
            _ = Says(window, "Nothing playing").Should().BeTrue();

            _media.Current = Track;
            HeadlessPump.For(20);

            _ = Says(window, "Nothing playing").Should().BeFalse();
            _ = Says(window, "Evening Light").Should().BeTrue();
            window.Close();
        }

        [AvaloniaFact]
        public void Artist_and_progress_can_be_left_out()
        {
            Save("Compact", s => (s.ShowArtist, s.ShowProgress) = (false, false));
            TileOverlayWindow window = Open();

            _ = Says(window, "Sample Artist").Should().BeFalse();
            _ = window.GetVisualDescendants().OfType<PhonoProgress>().Single().IsVisible.Should().BeFalse();
            window.Close();
        }

        [AvaloniaFact]
        public void A_stream_without_an_end_has_no_progress()
        {
            _media.Current = Track with { DurationSeconds = 0 };
            Save("Compact");
            TileOverlayWindow window = Open();

            _ = window.GetVisualDescendants().OfType<PhonoProgress>().Single().IsVisible.Should().BeFalse();
            window.Close();
        }

        [AvaloniaFact]
        public void A_picture_that_cannot_be_read_leaves_the_widget_working()
        {
            _media.Current = Track with { ThumbnailPng = [.. Enumerable.Repeat((byte)7, 200)] };
            Save("Compact", s => s.CoverColors = true);
            TileOverlayWindow window = Open();

            _ = Says(window, "Evening Light").Should().BeTrue();
            window.Close();
        }
    }
}
