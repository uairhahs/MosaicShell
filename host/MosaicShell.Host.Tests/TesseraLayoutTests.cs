using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;
using MosaicShell.Core.Styles;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tests
{
    /// <summary>What the flyout layouts draw, against the sizes their windows are cut to.</summary>
    public sealed class TesseraLayoutTests : HeadlessHostTest
    {
        /// <summary>The joined card\'s divider and the clip\'s rounding; both are inside the real window.</summary>
        private const double LayoutSlackDip = 1;

        private static FlyoutRequest Request(string layout)
        {
            return new(ModuleIds.Tessera, FlyoutKinds.Volume, layout, Payload: new Dictionary<string, string>
            {
                ["showMediaStrip"] = "1",
                ["mediaTitle"] = "Song",
                ["mediaArtist"] = "Artist",
            });
        }

        private static TesseraFlyoutViewModel Flyout(string layout)
        {
            HostServices services = HostServicesFakes.Create();
            services.Audio.MasterVolume = 0.4;
            ((FakeMediaSessionService)services.Media).Current = new("Song", "Artist", "x", true, null, 30, 180);
            return TesseraFlyoutViewModel.FromRequest(services, Request(layout));
        }

        private static Window Show(Control content)
        {
            Window window = new() { Width = 700, Height = 500, Content = new Panel { Children = { content } } };
            content.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            content.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
            window.Show();
            HeadlessPump.For(100);
            return window;
        }

        [AvaloniaTheory]
        [InlineData(StyleIds.Fluent)]
        [InlineData(StyleIds.FluentSplit)]
        [InlineData(StyleIds.FluentTop)]
        [InlineData(StyleIds.FluentTopShort)]
        [InlineData(StyleIds.FluentTopSplit)]
        [InlineData(StyleIds.FluentTopSplitShort)]
        [InlineData(StyleIds.Meter)]
        [InlineData(StyleIds.MeterWide)]
        [InlineData(StyleIds.MeterSquare)]
        [InlineData(StyleIds.MeterCircle)]
        [InlineData(StyleIds.Gnome)]
        [InlineData(StyleIds.Radial)]
        [InlineData(StyleIds.PlainText)]
        public void Each_card_fits_the_window_cut_for_it(string layout)
        {
            foreach (TesseraStackedPanelPlacement cut in TesseraStackedPlacementPolicy.EstimatePlacements(layout))
            {
                using IDisposable role = TesseraStackedBuildContext.Begin(cut.Role);
                Control card = TesseraStyleFactory.CreateLayoutPanel(layout, Flyout(layout));
                Window window = Show(card);

                _ = card.Bounds.Width.Should().BeInRange(1, cut.WidthDip + LayoutSlackDip, $"{layout} {cut.Role} width");
                _ = card.Bounds.Height.Should().BeInRange(1, cut.HeightDip + LayoutSlackDip, $"{layout} {cut.Role} height");
                window.Close();
            }
        }

        [AvaloniaTheory]
        [InlineData(StyleIds.CoreUI)]
        [InlineData(StyleIds.Radial)]
        [InlineData(StyleIds.PlainText)]
        public void A_redrawn_style_shows_the_level_and_follows_it(string layout)
        {
            TesseraFlyoutViewModel vm = Flyout(layout);
            TesseraLiveHost flyout = (TesseraLiveHost)TesseraStyleFactory.Create(layout, vm, "#5588CC", new FakeSystemAccent());
            Window window = Show(flyout);

            _ = Texts(window).Should().Contain("40%").And.Contain("Song").And.Contain("Artist");

            vm.Services.Audio.MasterVolume = 0.75;
            flyout.ApplyLive(vm.Services, Request(layout));

            _ = Texts(window).Should().Contain("75%");
            window.Close();
        }

        [AvaloniaFact]
        public void PlainText_names_what_its_play_button_does()
        {
            TesseraFlyoutViewModel vm = Flyout(StyleIds.PlainText);
            FakeMediaSessionService media = (FakeMediaSessionService)vm.Services.Media;
            TesseraLiveHost flyout = (TesseraLiveHost)TesseraStyleFactory.Create(StyleIds.PlainText, vm, "", new FakeSystemAccent());
            Window window = Show(flyout);

            _ = Texts(window).Should().Contain("Pause").And.NotContain("Play");

            media.Current = media.Current! with { IsPlaying = false };
            flyout.ApplyLive(vm.Services, Request(StyleIds.PlainText));

            _ = Texts(window).Should().Contain("Play").And.NotContain("Pause");
            window.Close();
        }

        private static IEnumerable<string?> Texts(Window window)
        {
            return window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text);
        }
    }
}
