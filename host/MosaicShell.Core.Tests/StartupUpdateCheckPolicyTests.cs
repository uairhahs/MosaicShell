using FluentAssertions;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Update;

namespace MosaicShell.Core.Tests
{
    public sealed class StartupUpdateCheckPolicyTests
    {
        private const string Release = "2026.12.5-b33";

        [Theory]
        [InlineData(true, UpdateRoute.InstallScript, Release, true)]
        [InlineData(true, UpdateRoute.GitHubSetup, Release, true)]
        [InlineData(false, UpdateRoute.GitHubSetup, Release, false)]
        [InlineData(true, UpdateRoute.Store, Release, false)]
        [InlineData(true, UpdateRoute.InstallScript, HostBuildVersionPolicy.LocalDevLabel, false)]
        public void It_runs_for_a_release_outside_the_Store_while_the_switch_is_on(bool enabled, UpdateRoute route, string version, bool runs)
        {
            _ = StartupUpdateCheckPolicy.Runs(enabled, route, version).Should().Be(runs);
        }
    }
}
