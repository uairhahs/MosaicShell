using FluentAssertions;
using MosaicShell.Core.HostPlatform;

namespace MosaicShell.Core.Tests
{
    public class AppPackagePolicyTests
    {
        private static readonly AppPackageInfo Packaged = new("Publisher.MosaicShell_abc123");

        [Fact]
        public void No_family_name_means_unpackaged()
        {
            _ = AppPackageInfo.Unpackaged.IsPackaged.Should().BeFalse();
            _ = new AppPackageInfo("").IsPackaged.Should().BeFalse();
            _ = Packaged.IsPackaged.Should().BeTrue();
        }

        [Fact]
        public void The_test_run_itself_is_not_packaged()
        {
            _ = AppPackageInfo.Current.IsPackaged.Should().BeFalse();
        }

        [Fact]
        public void Only_the_unpackaged_Windows_copy_updates_itself_with_Setup()
        {
            // Running Setup from the Store copy would install a second MosaicShell beside the package.
            _ = AppPackagePolicy.UpdateRouteFor(isWindows: true, AppPackageInfo.Unpackaged).Should().Be(UpdateRoute.GitHubSetup);
            _ = AppPackagePolicy.UpdateRouteFor(isWindows: true, Packaged).Should().Be(UpdateRoute.Store);
        }

        [Fact]
        public void Linux_is_never_offered_the_Windows_Setup()
        {
            _ = AppPackagePolicy.UpdateRouteFor(isWindows: false, AppPackageInfo.Unpackaged)
                .Should().Be(UpdateRoute.InstallScript);
        }

        [Fact]
        public void The_store_route_opens_the_listing_in_the_Store_app()
        {
            _ = AppPackagePolicy.StoreProductPage.Should().Be("ms-windows-store://pdp/?ProductId=9NBL4SQGW03M");
        }

        [Fact]
        public void Only_the_packaged_copy_starts_at_sign_in_through_the_startup_task()
        {
            // A Startup-folder shortcut to the package would name its versioned folder, gone after the first update.
            _ = AppPackagePolicy.AutostartRouteFor(AppPackageInfo.Unpackaged).Should().Be(AutostartRoute.StartupShortcut);
            _ = AppPackagePolicy.AutostartRouteFor(Packaged).Should().Be(AutostartRoute.StartupTask);
        }

        [Fact]
        public void Unpackaged_browsers_start_the_relay_beside_the_Host()
        {
            string path = AppPackagePolicy.RelayPathFor(
                AppPackageInfo.Unpackaged, Path.Combine("C:", "Apps", "MosaicShell", "Host"), Path.Combine("C:", "Local"));

            _ = path.Should().Be(Path.Combine("C:", "Apps", "MosaicShell", "Host", "MosaicShell.BrowserRelay.exe"));
        }

        [Fact]
        public void Packaged_browsers_start_the_relay_through_its_execution_alias()
        {
            // The package folder's name carries the version, so a path into it breaks on every Store update; the alias
            // the manifest declares stays put.
            string path = AppPackagePolicy.RelayPathFor(
                Packaged, Path.Combine("C:", "Program Files", "WindowsApps", "Pkg_1.0.0.0_x64__abc", "Host"),
                Path.Combine("C:", "Local"));

            _ = path.Should().Be(Path.Combine("C:", "Local", "Microsoft", "WindowsApps", "MosaicShell.BrowserRelay.exe"));
        }
    }
}
