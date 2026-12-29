using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;
using MosaicShell.Core.Styles;
using MosaicShell.Host.Capabilities;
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
        [InlineData(StyleIds.FluentSplit)]
        [InlineData(StyleIds.FluentTopSplit)]
        [InlineData(StyleIds.FluentTopSplitShort)]
        [InlineData(StyleIds.Meter)]
        [InlineData(StyleIds.MeterWide)]
        [InlineData(StyleIds.MeterSquare)]
        [InlineData(StyleIds.MeterCircle)]
        [InlineData(StyleIds.Gnome)]
        public void The_glass_of_a_card_with_its_own_window_fills_that_window(string layout)
        {
            NativeTranslucencyBackend before = NativeTranslucencyPlatform.Backend;
            try
            {
                NativeTranslucencyPlatform.Set(NativeTranslucencyBackend.KWinBlur);
                _ = TesseraFlyoutGlassBinder.ApplyForLiveFlyout(settingsWantBlur: true, nativeTranslucencyEligible: true);
                foreach (TesseraStackedPanelPlacement cut in TesseraStackedPlacementPolicy.EstimatePlacements(layout))
                {
                    using IDisposable role = TesseraStackedBuildContext.Begin(cut.Role);
                    Control card = TesseraStyleFactory.CreateLayoutPanel(layout, Flyout(layout));
                    Window window = Show(card);

                    // The system blurs the whole window, so a smaller pane shows as a card inside a card.
                    _ = card.Bounds.Width.Should().BeApproximately(cut.WidthDip, LayoutSlackDip, $"{layout} {cut.Role} width");
                    _ = card.Bounds.Height.Should().BeApproximately(cut.HeightDip, LayoutSlackDip, $"{layout} {cut.Role} height");
                    window.Close();
                }
            }
            finally
            {
                NativeTranslucencyPlatform.Set(before);
                TesseraGlass.UseNativeTranslucencyChrome = false;
                TesseraGlass.SuppressInnerSkiaGlass = false;
            }
        }

        [AvaloniaTheory]
        [InlineData(StyleIds.FluentSplit, false)]
        [InlineData(StyleIds.FluentTopSplit, false)]
        [InlineData(StyleIds.Meter, false)]
        [InlineData(StyleIds.Gnome, false)]
        [InlineData(StyleIds.FluentSplit, true)]
        public void Only_the_volume_card_of_plain_glass_glows_in_the_accent(string layout, bool frosted)
        {
            NativeTranslucencyBackend before = NativeTranslucencyPlatform.Backend;
            TesseraFlyoutMaterial material = TesseraPalette.Material;
            try
            {
                NativeTranslucencyPlatform.Set(NativeTranslucencyBackend.WindowsAcrylic);
                _ = TesseraFlyoutGlassBinder.ApplyForLiveFlyout(settingsWantBlur: true, nativeTranslucencyEligible: true);
                TesseraPalette.ApplyMaterial(TesseraFlyoutMaterialFactory.Create(
                    useAcrylic: true, nativeTranslucencyEligible: true, frostedChoice: frosted));
                foreach (TesseraStackedPanelRole part in TesseraNativeTranslucencyStackedPolicy.ResolveVolumeMediaPanels())
                {
                    using IDisposable role = TesseraStackedBuildContext.Begin(part);
                    Window window = Show(TesseraStyleFactory.CreateLayoutPanel(layout, Flyout(layout)));
                    Color glow = Color.FromArgb(
                        NativeTranslucencyAcrylicSpec.VolumeGlowBottomAlpha, TesseraPalette.Accent.R, TesseraPalette.Accent.G, TesseraPalette.Accent.B);

                    int glows = window.GetVisualDescendants().OfType<Border>()
                        .Count(b => b.Background is LinearGradientBrush fill && fill.GradientStops[^1].Color == glow);

                    _ = glows.Should().Be(part == TesseraStackedPanelRole.Volume && !frosted ? 1 : 0, $"{layout} {part}");
                    window.Close();
                }
            }
            finally
            {
                NativeTranslucencyPlatform.Set(before);
                TesseraPalette.ApplyMaterial(material);
                TesseraGlass.UseNativeTranslucencyChrome = false;
                TesseraGlass.SuppressInnerSkiaGlass = false;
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

        [AvaloniaFact]
        public void PlainText_writes_the_level_in_slashes_that_follow_it()
        {
            TesseraFlyoutViewModel vm = Flyout(StyleIds.PlainText);
            TesseraLiveHost flyout = (TesseraLiveHost)TesseraStyleFactory.Create(StyleIds.PlainText, vm, "", new FakeSystemAccent());
            Window window = Show(flyout);
            TesseraTextMeter level = window.GetVisualDescendants().OfType<TesseraTextMeter>().First();
            _ = level.Value.Should().BeApproximately(0.4, 0.01);

            vm.Services.Audio.MasterVolume = 0.75;
            flyout.ApplyLive(vm.Services, Request(StyleIds.PlainText));
            _ = level.Value.Should().BeApproximately(0.75, 0.01);

            Point middle = level.TranslatePoint(new Point(level.Bounds.Width / 2, level.Bounds.Height / 2), window)!.Value;
            window.MouseDown(middle, MouseButton.Left);
            window.MouseUp(middle, MouseButton.Left);
            _ = vm.Services.Audio.MasterVolume.Should().BeApproximately(0.5, 0.02);
            _ = level.Value.Should().BeApproximately(0.5, 0.02);
            window.Close();
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(0.01, 1)]
        [InlineData(0.5, 10)]
        [InlineData(0.99, 19)]
        [InlineData(1, 20)]
        public void Slashes_are_none_only_at_zero_and_all_only_when_full(double value, int slashes)
        {
            _ = TesseraTextMeter.Slashes(value, 20).Should().Be(slashes);
        }

        private static IEnumerable<string?> Texts(Window window)
        {
            return window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text);
        }
    }
}
