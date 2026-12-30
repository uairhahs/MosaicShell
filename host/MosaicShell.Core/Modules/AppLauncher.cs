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

            return TryStart(Inlay.Addresses.IsWeb(target) ? "A web address" : "An app or file", () => StartInfo(target));
        }

        /// <summary>Runs a line in a terminal, which stays open for what it writes, and says whether that worked.</summary>
        public static bool TryRunInTerminal(string line)
        {
            return TryStart("A terminal", () =>
#if WINDOWS
                new ProcessStartInfo("cmd.exe") { Arguments = "/k " + line, UseShellExecute = true, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
#else
                Services.Linux.LinuxAppLauncher.InTerminal(line));
#endif
        }

        private static bool TryStart(string kind, Func<ProcessStartInfo?> how)
        {
            try
            {
                ProcessStartInfo? start = how();
                if (start is null)
                {
                    return false;
                }

                using Process? started = Process.Start(start);
                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                // Neither the target nor the message, which repeats it: either can be what somebody typed.
                string reason = ex is System.ComponentModel.Win32Exception native ? $"error {native.NativeErrorCode}" : ex.GetType().Name;
                DiagnosticLog.Append("launcher.log", $"{kind} did not start: {reason}");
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
