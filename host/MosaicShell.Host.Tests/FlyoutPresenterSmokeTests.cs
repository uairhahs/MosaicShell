using Avalonia;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;
using MosaicShell.Host.Capabilities;

namespace MosaicShell.Host.Tests
{
    /// <summary>
    /// Each presenter entry point runs end to end under Avalonia headless, with no
    /// desktop session, and leaves the presenter in the state its contract says. These are the
    /// scaffold the scenario driver builds on, not behavior specs.
    /// </summary>
    public sealed class FlyoutPresenterSmokeTests : HeadlessHostTest
    {
        private static FlyoutRequest Volume(string style = "Fluent", IReadOnlyDictionary<string, string>? payload = null)
        {
            return new FlyoutRequest(ModuleIds.Tessera, "vol", style, Payload: payload, Ani: 0);
        }

        private static AvaloniaFlyoutPresenter NewPresenter()
        {
            return new AvaloniaFlyoutPresenter(HostServicesFakes.Create());
        }

        private static void ShowAndWait(AvaloniaFlyoutPresenter presenter)
        {
            presenter.Show(Volume());
            bool shown = HeadlessPump.Until(() => presenter.IsVisible(ModuleIds.Tessera));
            _ = shown.Should().BeTrue($"Show must make the flyout visible; snapshot: {presenter.GetSessionSnapshot(ModuleIds.Tessera)}");
        }

        [AvaloniaFact]
        public void Show_makes_the_flyout_visible()
        {
            AvaloniaFlyoutPresenter presenter = NewPresenter();

            ShowAndWait(presenter);

            presenter.Hide(ModuleIds.Tessera);
        }

        [AvaloniaFact]
        public void Update_on_a_visible_flyout_keeps_it_visible()
        {
            AvaloniaFlyoutPresenter presenter = NewPresenter();
            ShowAndWait(presenter);

            presenter.Update(Volume());
            HeadlessPump.For();

            _ = presenter.IsVisible(ModuleIds.Tessera).Should().BeTrue();
            presenter.Hide(ModuleIds.Tessera);
        }

        [AvaloniaFact]
        public void SoftRefresh_on_a_visible_flyout_keeps_it_visible()
        {
            AvaloniaFlyoutPresenter presenter = NewPresenter();
            ShowAndWait(presenter);

            presenter.SoftRefresh(Volume());
            HeadlessPump.For();

            _ = presenter.IsVisible(ModuleIds.Tessera).Should().BeTrue();
            presenter.Hide(ModuleIds.Tessera);
        }

        [AvaloniaTheory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        public void Show_on_a_visible_flyout_moves_it_to_the_new_distance_from_the_edge(int ani, bool duringEntrance)
        {
            AvaloniaFlyoutPresenter presenter = NewPresenter();
            FlyoutRequest near = Volume() with { Anchor = "TL", XPad = 20, YPad = 20, Ani = ani, AutoDismissMs = 20000 };
            presenter.Show(near);
            _ = HeadlessPump.Until(() => presenter.TesseraSessionWindows() is [{ } w]
                && (duringEntrance ? w.IsEntranceMotionInFlight : w.Phase == TesseraFlyoutPhase.Shown)).Should().BeTrue();
            FlyoutWindow window = presenter.TesseraSessionWindows()[0];

            presenter.Show(near with { XPad = 120, YPad = 70 });

            _ = HeadlessPump.Until(() => window.Phase == TesseraFlyoutPhase.Shown && window.Position == new PixelPoint(120, 70))
                .Should().BeTrue($"the open flyout moves; it is at {window.Position}");
            presenter.Hide(ModuleIds.Tessera);
        }

        [AvaloniaFact]
        public void The_periodic_refresh_moves_an_open_flyout_but_keeps_its_monitor()
        {
            AvaloniaFlyoutPresenter presenter = NewPresenter();
            FlyoutRequest near = Volume() with { Anchor = "TL", XPad = 20, YPad = 20, AutoDismissMs = 20000 };
            presenter.Show(near);
            _ = HeadlessPump.Until(() => presenter.TesseraSessionWindows() is [{ Phase: TesseraFlyoutPhase.Shown }]).Should().BeTrue();
            FlyoutWindow window = presenter.TesseraSessionWindows()[0];
            FlyoutRequest far = near with { XPad = 120, YPad = 70 };

            presenter.SoftRefresh(far with { MonitorIndex = 2 });

            _ = HeadlessPump.Until(() => window.Position == new PixelPoint(120, 70))
                .Should().BeTrue($"the refresh carries the new distance; it is at {window.Position}");
            _ = window.FlyoutRequest.MonitorIndex.Should().Be(1, "a preview stays on the Hub's monitor");
            presenter.Hide(ModuleIds.Tessera);
        }

        [AvaloniaFact]
        public void Hide_hides_the_flyout()
        {
            AvaloniaFlyoutPresenter presenter = NewPresenter();
            ShowAndWait(presenter);

            presenter.Hide(ModuleIds.Tessera);

            _ = HeadlessPump.Until(() => !presenter.IsVisible(ModuleIds.Tessera)).Should().BeTrue();
        }

        [AvaloniaFact]
        public void Nothing_is_visible_before_the_first_show()
        {
            _ = NewPresenter().IsVisible(ModuleIds.Tessera).Should().BeFalse();
        }
    }
}
