using FluentAssertions;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Tests
{
    public class TesseraFlyoutDismissCoordinatorTests
    {
        [Fact]
        public void Session_clock_runs_only_for_an_open_session_with_a_timeout()
        {
            _ = TesseraFlyoutDismissCoordinator.ShouldArmSessionAutoDismiss(2500, sessionOpen: true).Should().BeTrue();
            _ = TesseraFlyoutDismissCoordinator.ShouldArmSessionAutoDismiss(0, sessionOpen: true).Should().BeFalse();
            _ = TesseraFlyoutDismissCoordinator.ShouldArmSessionAutoDismiss(2500, sessionOpen: false).Should().BeFalse();
        }
    }
}
