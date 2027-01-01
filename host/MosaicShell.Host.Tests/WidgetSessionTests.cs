using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Tests
{
    /// <summary>Widgets come back where they were, at the size they had.</summary>
    public sealed class WidgetSessionTests : HeadlessHostTest
    {
        [AvaloniaFact]
        public void Every_widget_comes_back_at_its_own_place_and_size()
        {
            TileSessionState[] saved = [new("Chrono", 60, 70, 300, 300), new("Phono", 500, 200, 372, 128)];
            SessionStore.Save(saved);
            using HostServices services = HostServicesFakes.Create();
            AvaloniaTileSurfaceHost host = new(services, NullHostUiBridge.Instance);

            foreach (TileSessionState widget in saved)
            {
                _ = host.Show(widget.ModuleId, out string? error).Should().BeTrue(error);
            }

            HeadlessPump.For(100);
            host.PersistAll();
            AssertBack(saved);

            foreach (TileSessionState widget in saved)
            {
                host.Close(widget.ModuleId);
            }
        }

        [AvaloniaFact]
        public void Quitting_closes_the_widgets_and_keeps_them_for_the_next_start()
        {
            TileSessionState[] saved = [new("Chrono", 60, 70, 300, 300), new("Phono", 500, 200, 372, 128)];
            SessionStore.Save(saved);
            using HostServices services = HostServicesFakes.Create();
            AvaloniaTileSurfaceHost host = new(services, NullHostUiBridge.Instance);
            foreach (TileSessionState widget in saved)
            {
                _ = host.Show(widget.ModuleId, out string? error).Should().BeTrue(error);
            }

            HeadlessPump.For(100);
            host.SaveForNextStart();
            foreach (TileSessionState widget in saved)
            {
                host.Close(widget.ModuleId);
            }

            host.PersistAll();
            AssertBack(saved);
        }

        [AvaloniaTheory]
        [InlineData("Mixdeck", null)]
        [InlineData("Inlay", nameof(AlignPreset.UpperCenter))]
        [InlineData("Chrono", null)]
        public void A_closed_tile_opens_again_where_it_was(string moduleId, string? movedFrom)
        {
            using HostServices services = HostServicesFakes.Create();
            AvaloniaTileSurfaceHost host = new(services, NullHostUiBridge.Instance);
            _ = host.Show(moduleId, new TileSessionState(moduleId, 210, 160, 300, 200) { MovedFrom = movedFrom }, out _).Should().BeTrue();
            HeadlessPump.For(60);
            host.Close(moduleId);
            _ = SessionStore.Load().Should().BeEmpty();

            foreach (AvaloniaTileSurfaceHost next in new[] { host, new(services, NullHostUiBridge.Instance) })
            {
                _ = next.Show(moduleId, out string? error).Should().BeTrue(error);
                HeadlessPump.For(60);
                next.Close(moduleId);
                TileSessionState now = new TilePlaces().Find(moduleId)!;
                _ = (now.X, now.Y).Should().Be((210, 160));
            }
        }

        [AvaloniaFact]
        public void A_widget_the_user_closes_does_not_come_back()
        {
            using HostServices services = HostServicesFakes.Create();
            AvaloniaTileSurfaceHost host = new(services, NullHostUiBridge.Instance);
            _ = host.Show("Canvas", out _).Should().BeTrue();
            _ = host.Show("Chrono", out _).Should().BeTrue();

            host.Close("Canvas");
            host.SaveForNextStart();
            host.Close("Chrono");

            _ = SessionStore.Load().Select(s => s.ModuleId).Should().Equal("Chrono");
        }

        [AvaloniaFact]
        public void A_locked_widget_stays_locked_until_it_is_unlocked()
        {
            using HostServices services = HostServicesFakes.Create();
            AvaloniaTileSurfaceHost host = new(services, NullHostUiBridge.Instance);
            TileOverlayWindow window = Show(host, "Chrono");
            _ = ResizesAtItsEdge(window).Should().BeTrue();

            Click(window, "Lock in place");
            _ = SessionStore.Load().Single().IsLocked.Should().BeTrue("a crash must not lose it");
            AssertLocked(window, true);

            host.Refresh("Chrono");
            host.Close("Chrono");
            AvaloniaTileSurfaceHost next = new(services, NullHostUiBridge.Instance);
            window = Show(next, "Chrono");
            AssertLocked(window, true);

            Click(window, "Lock in place");
            AssertLocked(window, false);
            _ = new TilePlaces().Find("Chrono")!.IsLocked.Should().BeFalse();
            next.Close("Chrono");
        }

        [AvaloniaFact]
        public void Only_a_desktop_widget_can_be_locked()
        {
            TileOverlayWindow window = WidgetWindows.Open("Mixdeck");
            _ = Items(window).Select(i => i.Header).Should().Contain("Align").And.NotContain("Lock in place");
            window.Close();
        }

        private static TileOverlayWindow Show(AvaloniaTileSurfaceHost host, string moduleId)
        {
            TileOverlayWindow? opened = null;
            using IDisposable watch = Window.WindowOpenedEvent.AddClassHandler<TileOverlayWindow>((window, _) => opened = window);
            _ = host.Show(moduleId, out string? error).Should().BeTrue(error);
            HeadlessPump.For(100);
            return opened!;
        }

        private static IEnumerable<MenuItem> Items(TileOverlayWindow window)
        {
            return ((Control)window.Content!).ContextMenu!.Items.OfType<MenuItem>();
        }

        private static void Click(TileOverlayWindow window, string header)
        {
            Items(window).Single(i => Equals(i.Header, header)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }

        private static void AssertLocked(TileOverlayWindow window, bool locked)
        {
            _ = Items(window).Single(i => Equals(i.Header, "Lock in place")).IsChecked.Should().Be(locked);
            _ = Items(window).Single(i => Equals(i.Header, "Align")).IsEnabled.Should().Be(!locked);
            _ = ResizesAtItsEdge(window).Should().Be(!locked);
        }

        private static bool ResizesAtItsEdge(TileOverlayWindow window)
        {
            window.MouseMove(new Point(window.ClientSize.Width / 2, window.ClientSize.Height / 2));
            window.MouseMove(new Point(1, window.ClientSize.Height / 2));
            return window.Cursor is not null;
        }

        private static void AssertBack(TileSessionState[] saved)
        {
            IReadOnlyList<TileSessionState> now = SessionStore.Load();
            _ = now.Select(s => (s.ModuleId, s.X, s.Y)).Should().BeEquivalentTo(saved.Select(s => (s.ModuleId, s.X, s.Y)));
            _ = now.Should().Contain(saved.Single(s => s.ModuleId == "Phono"), "it was saved at a size its drawing keeps");
        }
    }
}
