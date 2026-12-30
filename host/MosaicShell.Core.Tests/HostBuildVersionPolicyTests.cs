using FluentAssertions;
using MosaicShell.Core.Update;

namespace MosaicShell.Core.Tests
{
    public class HostBuildVersionPolicyTests
    {
        [Theory]
        [InlineData("1.2.3")] // semver-style, not used
        [InlineData("0.1.0-native")]
        [InlineData("dev-060eea4")]
        [InlineData("")]
        public void TryParse_rejects_non_release_labels(string raw)
        {
            _ = HostBuildVersionPolicy.TryParse(raw, out _).Should().BeFalse();
        }

        [Fact]
        public void Compare_orders_by_date_then_build_number()
        {
            _ = HostBuildVersionPolicy.Compare("2026.8.21-b13", "2026.8.21-b14").Should().BeNegative();
            _ = HostBuildVersionPolicy.Compare("2026.8.22-b1", "2026.8.21-b99").Should().BePositive();
            _ = HostBuildVersionPolicy.Compare("2026.8.21-b13", "2026.8.21-b13").Should().Be(0);
        }

        [Fact]
        public void Local_dev_is_older_than_any_release_tag()
        {
            _ = HostBuildVersionPolicy.IsLocalDev("0.0.0-dev").Should().BeTrue();
            _ = HostBuildVersionPolicy.Compare("2026.8.21-b1", HostBuildVersionPolicy.LocalDevLabel).Should().BePositive();
            _ = HostBuildVersionPolicy.IsNewer("2026.8.21-b1", HostBuildVersionPolicy.LocalDevLabel).Should().BeTrue();
        }

        [Fact]
        public void A_stamped_dev_build_is_a_local_build_that_every_release_replaces()
        {
            const string dev = "0.0.0-dev.202612301041.g2ef1a343";

            _ = HostBuildVersionPolicy.IsLocalDev(dev).Should().BeTrue();
            _ = HostBuildVersionPolicy.IsLocalDev(dev + "+2ef1a343").Should().BeTrue();
            _ = HostBuildVersionPolicy.IsNewer("2026.8.21-b1", dev).Should().BeTrue();
            _ = HostBuildVersionPolicy.IsNewer(dev, "2026.8.21-b1").Should().BeFalse();
            _ = HostBuildVersionPolicy.IsNewer("0.0.0-dev.202612301042.g0000000", dev).Should().BeTrue();
            _ = HostBuildVersionPolicy.IsLocalDev("2026.12.30-b43").Should().BeFalse();
        }
    }
}
