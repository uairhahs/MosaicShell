using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public class TesseraMediaFlyoutPolicyTests
    {
        [Fact]
        public void Timeline_poll_owned_by_host_services_not_tessera_module()
        {
            _ = MediaSessionChangePolicy.MustPollTimelineIndependentlyOfFlyout.Should().BeTrue();
            _ = MediaSessionChangePolicy.TimelinePollMs.Should().BePositive();
        }
    }
}
