using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Services;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tests
{
    /// <summary>Clicking the cover or the song text of a media flyout opens the playing app.</summary>
    public sealed class OpenAppFromFlyoutTests : HeadlessHostTest
    {
        private static (Window Window, FakeMediaSessionService Media) Panel(TesseraMediaMode mode)
        {
            HostServices services = HostServicesFakes.Create();
            FlyoutRequest request = new(ModuleIds.Tessera, FlyoutKinds.Media, "Fluent", Payload: new Dictionary<string, string>
            {
                ["mediaTitle"] = "Song",
                ["mediaArtist"] = "Artist",
                ["showMediaStrip"] = "1",
            });
            TesseraLiveAmbient.Current = new TesseraLiveBindings();
            Control panel = TesseraMediaPanel.Create(TesseraFlyoutViewModel.FromRequest(services, request), mode);
            TesseraLiveAmbient.Current = null;
            Window window = new() { Width = 700, Height = 400, Content = panel };
            window.Show();
            HeadlessPump.For(100);
            return (window, (FakeMediaSessionService)services.Media);
        }

        private static void Click(Window window, Visual target)
        {
            Point at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);

            // Past the double-click time, so the next click is a click of its own.
            HeadlessPump.For(600);
        }

        [AvaloniaTheory]
        [InlineData(TesseraMediaMode.FluentSide)]
        [InlineData(TesseraMediaMode.Windows11Below)]
        [InlineData(TesseraMediaMode.ModernCard)]
        [InlineData(TesseraMediaMode.SimpleRow)]
        [InlineData(TesseraMediaMode.GnomePill)]
        [InlineData(TesseraMediaMode.MeterCard)]
        [InlineData(TesseraMediaMode.CoreUiBlock)]
        public void The_cover_the_title_and_the_artist_each_open_the_app(TesseraMediaMode mode)
        {
            (Window window, FakeMediaSessionService media) = Panel(mode);
            Visual[] all = [.. window.GetVisualDescendants()];

            Click(window, all.OfType<Border>().First(b => b.Name == "TesseraMediaArt"));
            _ = media.OpenAppCalls.Should().Be(1, "the cover opens the app");
            Click(window, all.OfType<TextBlock>().First(t => t.Text == "Song" && t.IsVisible));
            _ = media.OpenAppCalls.Should().Be(2, "the title opens the app");
            Click(window, all.OfType<TextBlock>().First(t => t.Text == "Artist"));
            _ = media.OpenAppCalls.Should().Be(3, "the artist opens the app");
            window.Close();
        }

        [AvaloniaFact]
        public void Opening_the_app_sends_the_flyout_off()
        {
            HostServices services = HostServicesFakes.Create();
            AvaloniaFlyoutPresenter presenter = new(services);
            presenter.Show(new FlyoutRequest(ModuleIds.Tessera, FlyoutKinds.Media, "Fluent", Ani: 0, AutoDismissMs: 60_000));
            _ = HeadlessPump.Until(() => presenter.IsVisible(ModuleIds.Tessera)).Should().BeTrue();

            presenter.TesseraSessionWindows()[0].RequestDismiss();

            _ = HeadlessPump.Until(() => !presenter.IsVisible(ModuleIds.Tessera)).Should().BeTrue();
        }
    }
}
