using System.Diagnostics;

namespace MosaicShell.Core.Update
{
    /// <summary>Inno Setup silent upgrade flags (UniGetUI-style).</summary>
    public static class HostUpdatePolicy
    {
        public const string SilentSetupArgs = "/SILENT /CLOSEAPPLICATIONS /NORESTART /NoAutoStart";

        public static string CacheDirectory =>
            Path.Combine(AppPaths.CacheDirectory, "updates");
    }

    /// <summary>Launches a downloaded MosaicShell-Setup.exe for upgrade.</summary>
    public static class HostUpdateApplier
    {
        public static ProcessStartInfo CreateSetupStartInfo(string setupExePath)
        {
            string full = Path.GetFullPath(setupExePath);
            return File.Exists(full)
                ? new ProcessStartInfo
                {
                    FileName = full,
                    Arguments = HostUpdatePolicy.SilentSetupArgs,
                    UseShellExecute = true,
                }
                : throw new FileNotFoundException("Setup executable not found.", full);
        }

        public static Process LaunchSetup(string setupExePath)
        {
            ProcessStartInfo psi = CreateSetupStartInfo(setupExePath);
            return Process.Start(psi)
                   ?? throw new InvalidOperationException($"Failed to start setup: {setupExePath}");
        }
    }
}
