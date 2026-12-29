using System.Diagnostics.CodeAnalysis;
using MosaicShell.Core.HostPlatform;

namespace MosaicShell.Core
{
    public static class AppPaths
    {

        /// <summary>Optional override for tests / portable installs. Cleared with <see cref="ClearRootOverride"/>.</summary>
        public static void SetRootOverride(string? root)
        {
            RootDirectory = string.IsNullOrWhiteSpace(root) ? null : Path.GetFullPath(root);
        }

        public static void ClearRootOverride()
        {
            RootDirectory = null;
        }

        [AllowNull]
        public static string RootDirectory
        {
            get =>
            field
            ?? Environment.GetEnvironmentVariable("MOSAICSHELL_HOME")
            ?? AppPackagePolicy.DataRootFor(
                AppPackageInfo.Current,
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)); private set;
        }

        public static string ConfigDirectory => Path.Combine(RootDirectory, "Config");
        public static string ModulesDirectory => Path.Combine(RootDirectory, "Modules");
        public static string CacheDirectory => Path.Combine(RootDirectory, "Cache");

        /// <summary>The flyout log the Host and Worker write (<c>Cache/flyout.log</c> under the data folder).</summary>
        public static string FlyoutLogPath => Path.Combine(CacheDirectory, "flyout.log");

        public static void EnsureLayout()
        {
            _ = Directory.CreateDirectory(ConfigDirectory);
            _ = Directory.CreateDirectory(ModulesDirectory);
            _ = Directory.CreateDirectory(CacheDirectory);
        }
    }
}
