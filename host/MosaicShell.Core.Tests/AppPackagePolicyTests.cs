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
        public void Only_the_packaged_copy_needs_the_paired_connection_to_Grout()
        {
            // Windows keeps a package's registry writes to itself, so no browser would find the Store copy's registration.
            _ = AppPackagePolicy.GroutRouteFor(AppPackageInfo.Unpackaged).Should().Be(GroutRoute.NativeMessaging);
            _ = AppPackagePolicy.GroutRouteFor(Packaged).Should().Be(GroutRoute.PairedConnection);
        }

        [Fact]
        public void The_unpackaged_copy_keeps_its_data_in_local_app_data()
        {
            string local = Path.Combine("C:", "Local");

            _ = AppPackagePolicy.DataRootFor(AppPackageInfo.Unpackaged, local).Should().Be(Path.Combine(local, "MosaicShell"));
        }

        [Fact]
        public void The_packaged_copy_names_the_folder_its_data_is_really_in()
        {
            // Windows redirects a package's new files under AppData here. Naming the folder outright lets File Explorer
            // open it, and keeps the Store copy from mixing its files with a Setup copy's.
            string local = Path.Combine("C:", "Local");

            _ = AppPackagePolicy.DataRootFor(Packaged, local).Should().Be(
                Path.Combine(local, "Packages", "Publisher.MosaicShell_abc123", "LocalCache", "Local", "MosaicShell"));
        }
    }
}
