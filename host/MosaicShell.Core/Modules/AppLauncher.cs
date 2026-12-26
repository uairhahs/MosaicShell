using System.Diagnostics;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Modules
{
    /// <summary>Starts what a <see cref="LaunchTarget"/> names: an installed app, a program, a file or an address.</summary>
    public static class AppLauncher
    {
        /// <summary>Starts it, and says whether that worked.</summary>
        public static bool TryLaunch(string? target)
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return false;
            }

            try
            {
                ProcessStartInfo? start = StartInfo(target);
                if (start is null)
                {
                    return false;
                }

                using Process? started = Process.Start(start);
                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                DiagnosticLog.Append("launcher.log", $"{target} did not start: {ex.Message}");
                return false;
            }
        }

        /// <summary>How to start it, or null when it is an app that is gone or cannot run here.</summary>
        private static ProcessStartInfo? StartInfo(string target)
        {
#if !WINDOWS
            if (target.EndsWith(".desktop", StringComparison.Ordinal))
            {
                return Services.Linux.LinuxAppLauncher.StartInfo(target);
            }
#endif
            return new ProcessStartInfo { FileName = target, UseShellExecute = true };
        }
    }
}
