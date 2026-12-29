using System.Runtime.InteropServices;

namespace MosaicShell.Core.HostPlatform
{
    /// <summary>
    /// Whether this process runs from an MSIX package (the Microsoft Store copy). Every packaged difference reads this one
    /// contract instead of probing in place. Off Windows nothing is ever packaged.
    /// </summary>
    public sealed record AppPackageInfo(string? FamilyName)
    {
        public static AppPackageInfo Unpackaged { get; } = new((string?)null);

        /// <summary>This process, read once.</summary>
        public static AppPackageInfo Current => LazyCurrent.Value;

        private static readonly Lazy<AppPackageInfo> LazyCurrent = new(Read);

        public bool IsPackaged => !string.IsNullOrEmpty(FamilyName);

        private static AppPackageInfo Read()
        {
            if (!OperatingSystem.IsWindows())
            {
                return Unpackaged;
            }

            int length = 0;
            // APPMODEL_ERROR_NO_PACKAGE (15700) for an unpackaged process; ERROR_INSUFFICIENT_BUFFER (122) with the size.
            if (GetCurrentPackageFamilyName(ref length, null) != 122 || length <= 0)
            {
                return Unpackaged;
            }

            char[] buffer = new char[length];
            return GetCurrentPackageFamilyName(ref length, buffer) == 0
                ? new AppPackageInfo(new string(buffer, 0, Math.Max(0, length - 1)))
                : Unpackaged;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFamilyName(ref int packageFamilyNameLength, char[]? packageFamilyName);
    }

    public enum UpdateRoute
    {
        /// <summary>Download and run the release's Setup.exe from GitHub.</summary>
        GitHubSetup,

        /// <summary>Linux: the install script that came with this copy, or its instructions for a copy without one.</summary>
        InstallScript,

        /// <summary>The Store updates the package; send the user to its listing.</summary>
        Store,
    }

    public enum AutostartRoute
    {
        /// <summary>A .url in the user's Startup folder.</summary>
        StartupShortcut,

        /// <summary>The startup task the package manifest declares (<see cref="AppPackagePolicy.StartupTaskId"/>).</summary>
        StartupTask,
    }

    public enum GroutRoute
    {
        /// <summary>The browser starts the relay MosaicShell registers.</summary>
        NativeMessaging,

        /// <summary>Grout connects to MosaicShell on 127.0.0.1, once the two are paired.</summary>
        PairedConnection,
    }

    /// <summary>Where the packaged (Store) copy has to behave differently from Setup and the portable zip.</summary>
    public static class AppPackagePolicy
    {
        /// <summary>Partner Center's Store ID for MosaicShell.</summary>
        public const string StoreProductId = "9NBL4SQGW03M";

        /// <summary>The <c>desktop:StartupTask</c> TaskId in the package manifest.</summary>
        public const string StartupTaskId = "MosaicShellStartup";

        public static string StoreProductPage => $"ms-windows-store://pdp/?ProductId={StoreProductId}";

        /// <summary>The README's Linux section, which has the install command.</summary>
        public const string LinuxInstallPage = "https://github.com/uairhahs/MosaicShell#linux";

        public static UpdateRoute UpdateRouteFor(bool isWindows, AppPackageInfo package)
        {
            return package.IsPackaged ? UpdateRoute.Store
                : isWindows ? UpdateRoute.GitHubSetup
                : UpdateRoute.InstallScript;
        }

        public static AutostartRoute AutostartRouteFor(AppPackageInfo package)
        {
            return package.IsPackaged ? AutostartRoute.StartupTask : AutostartRoute.StartupShortcut;
        }

        /// <summary>
        /// How Grout reaches this copy. Packaged, not by native messaging: Windows keeps a package's registry writes to
        /// itself, so no browser finds the native messaging host, and the capability that lifts that
        /// (unvirtualizedResources) was refused by the Store.
        /// </summary>
        public static GroutRoute GroutRouteFor(AppPackageInfo package)
        {
            return package.IsPackaged ? GroutRoute.PairedConnection : GroutRoute.NativeMessaging;
        }

        /// <summary>
        /// The data folder. Packaged, it is the package's own folder, which is where Windows redirects new files under
        /// AppData anyway: naming it outright gives File Explorer a path that exists, and keeps the Store copy's files
        /// apart from a Setup copy's.
        /// </summary>
        public static string DataRootFor(AppPackageInfo package, string localAppData)
        {
            return package.IsPackaged
                ? Path.Combine(localAppData, "Packages", package.FamilyName!, "LocalCache", "Local", "MosaicShell")
                : Path.Combine(localAppData, "MosaicShell");
        }
    }
}
