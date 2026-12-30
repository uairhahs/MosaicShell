using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Tests
{
    /// <summary>The dismiss button of an overlay, under its window or inside one that covers the screen.</summary>
    public sealed class OverlayDismissTests : HeadlessHostTest
    {
        private readonly List<string> _closed = [];
        private readonly List<Window> _open = [];

        private AvaloniaTileSurfaceHost Show(string moduleId)
        {
            AvaloniaTileSurfaceHost host = new(HostServicesFakes.Create(), NullHostUiBridge.Instance, _closed.Add);
            using IDisposable watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
            {
                _open.Add(window);
                window.Closed += (_, _) => _open.Remove(window);
            });
            _ = host.Show(moduleId, out string? error).Should().BeTrue(error);
            HeadlessPump.For(400);
            return host;
        }

        private DismissPill Pill()
        {
            return _open.SelectMany(w => w.GetVisualDescendants()).OfType<DismissPill>().Single();
        }

        private static void Click(PillButton pill)
        {
            Window window = (Window)TopLevel.GetTopLevel(pill)!;
            Point at = pill.TranslatePoint(new Point(pill.Bounds.Width / 2, pill.Bounds.Height / 2), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
        }

        [AvaloniaTheory]
        [InlineData(ModuleIds.Mixdeck)]
        [InlineData(ModuleIds.Chord)]
        [InlineData(ModuleIds.Inlay)]
        [InlineData(ModuleIds.Substrate)]
        public void A_click_on_it_closes_the_overlay_and_takes_the_button_along(string moduleId)
        {
            _ = Show(moduleId);
            _ = AutomationProperties.GetName(Pill()).Should().Be("Dismiss (Esc)", "it has the focus");

            Click(Pill());
            _ = HeadlessPump.Until(() => _closed.Count == 1).Should().BeTrue();
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
        }

        [AvaloniaFact]
        public void It_stays_under_an_overlay_that_moves()
        {
            AvaloniaTileSurfaceHost host = Show(ModuleIds.Mixdeck);
            TileOverlayWindow overlay = _open.OfType<TileOverlayWindow>().Single();
            PillLink link = _open.OfType<PillLink>().Single(l => l.Content is DismissPill);

            overlay.Position = new PixelPoint(200, 120);
            HeadlessPump.For(40);
            _ = link.Position.Y.Should().BeGreaterThanOrEqualTo(120 + (int)overlay.ClientSize.Height);
            _ = link.Position.X.Should().BeInRange(200, 200 + (int)overlay.ClientSize.Width);

            host.Close(ModuleIds.Mixdeck);
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
        }

        [AvaloniaFact]
        public void A_tile_over_the_screen_has_it_inside()
        {
            MixdeckSettings settings = ModuleSettingsStore.Load(ModuleIds.Mixdeck, () => new MixdeckSettings());
            MixdeckLook.Choose(settings, MixdeckLook.FullScreen);
            ModuleSettingsStore.Save(ModuleIds.Mixdeck, settings);

            _ = Show(ModuleIds.Mixdeck);
            _ = _open.Should().ContainSingle().Which.Should().BeOfType<ScreenTileWindow>();
            Click(Pill());
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
        }

        [AvaloniaTheory]
        [InlineData(ModuleIds.Mixdeck)]
        [InlineData(ModuleIds.Chord)]
        [InlineData(ModuleIds.Inlay)]
        public void Using_another_window_closes_it(string moduleId)
        {
            _ = Show(moduleId);
            UseAnother();
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
            _ = _closed.Should().Equal(moduleId);
        }

        [AvaloniaFact]
        public void Pinned_it_stays_and_without_the_pin_it_goes()
        {
            _ = Show(ModuleIds.Mixdeck);
            PinPill pin = _open.SelectMany(w => w.GetVisualDescendants()).OfType<PinPill>().Single();
            PixelPoint at = pin.PointToScreen(default);
            _ = at.X.Should().BeGreaterThan(Pill().PointToScreen(default).X, "the pin has the corner");
            Click(pin);
            HeadlessPump.For(60);
            _ = pin.PointToScreen(default).Should().Be(at, "it stays under the pointer");
            _ = TopLevel.GetTopLevel(Pill()).Should().BeOfType<PillLink>().Which.IsVisible.Should().BeFalse("a pinned overlay is there to stay");
            _ = AutomationProperties.GetName(pin).Should().StartWith("Pinned");

            UseAnother();
            HeadlessPump.For(500);
            _ = _closed.Should().BeEmpty();

            ModuleOverlaySettings.TogglePin(ModuleIds.Mixdeck);
            ((Window)TopLevel.GetTopLevel(pin)!).MouseMove(new Point(-50, -50));
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
        }

        [AvaloniaFact]
        public void It_keeps_its_place_and_width_when_the_overlay_loses_the_focus()
        {
            _ = Show(ModuleIds.Mixdeck);
            PillLink link = _open.OfType<PillLink>().Single(l => l.Content is DismissPill);
            (PixelPoint, double) before = (link.Position, link.ClientSize.Width);

            UseAnother();
            HeadlessPump.For(40);
            _ = AutomationProperties.GetName(Pill()).Should().Be("Dismiss");
            _ = (link.Position, link.ClientSize.Width).Should().Be(before);
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
        }

        [AvaloniaFact]
        public void It_is_out_of_the_way_while_the_pointer_is_on_the_overlay()
        {
            AvaloniaTileSurfaceHost host = Show(ModuleIds.Mixdeck);
            TileOverlayWindow overlay = _open.OfType<TileOverlayWindow>().Single();
            PillLink link = _open.OfType<PillLink>().Single(l => l.Content is DismissPill);
            _ = link.Opacity.Should().Be(1);

            overlay.MouseMove(new Point(40, 40));
            _ = HeadlessPump.Until(() => link.Opacity == 0).Should().BeTrue();
            overlay.MouseMove(new Point(-40, -40));
            _ = HeadlessPump.Until(() => link.Opacity == 1).Should().BeTrue();
            host.Close(ModuleIds.Mixdeck);
        }

        [AvaloniaFact]
        public void One_that_closed_itself_is_not_saved_as_open()
        {
            ModuleOverlaySettings.TogglePin(ModuleIds.Mixdeck);
            _ = Show(ModuleIds.Mixdeck);
            _open.OfType<TileOverlayWindow>().Single().Close();
            _ = HeadlessPump.Until(() => _open.Count == 0).Should().BeTrue();
            _ = SessionStore.Load().Should().BeEmpty();
        }

        [AvaloniaTheory]
        [InlineData(false)]
        [InlineData(true)]
        public void Only_a_pinned_one_is_there_again_at_the_next_start(bool pinned)
        {
            if (pinned)
            {
                ModuleOverlaySettings.TogglePin(ModuleIds.Mixdeck);
            }

            AvaloniaTileSurfaceHost host = Show(ModuleIds.Mixdeck);
            _ = SessionStore.Load().Should().HaveCount(pinned ? 1 : 0);
            host.Close(ModuleIds.Mixdeck);
        }

        /// <summary>Takes the focus from the overlay, as another app does; the headless platform never tells a window that.</summary>
        private void UseAnother()
        {
            _ = typeof(WindowBase).GetMethod("HandleDeactivated", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(_open.OfType<TileOverlayWindow>().Single(), null);
        }

        [AvaloniaFact]
        public void A_widget_on_the_desktop_has_none()
        {
            _ = Show(ModuleIds.Canvas);
            _ = _open.Should().ContainSingle();
        }
    }
}
