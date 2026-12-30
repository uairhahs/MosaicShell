using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace MosaicShell.Core.Services
{
    /// <summary><see cref="IRunningApps"/> by what a shortcut in Start says it runs (<see cref="LaunchedAppWindowPolicy"/>).</summary>
    public sealed class WindowsRunningApps : IRunningApps
    {
        public bool CanShow => true;

        public bool TryShow(string launchTarget)
        {
            return AppOf(launchTarget) is { } app
                && LaunchedAppWindowPolicy.Pick(WindowsAppWindows.OnTaskbar(), app) is { } window
                && WindowsAppWindows.Show(window);
        }

        /// <summary>What the target starts, or null when it is no app: a file, a folder or an address.</summary>
        private static LaunchedApp? AppOf(string target)
        {
            return target.StartsWith(WindowsAppIcons.AppsFolder, StringComparison.OrdinalIgnoreCase) ? new(target[WindowsAppIcons.AppsFolder.Length..], null, false)
                : target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Shortcut(target)
                : target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(target) ? new(null, target, false)
                : target.IndexOfAny(['\\', '/', ':', ' ']) < 0 && WindowsAppIcons.ProgramFile(target) is { } program ? new(null, program, false)
                : null;
        }

        private static unsafe LaunchedApp? Shortcut(string file)
        {
            try
            {
                Guid wanted = typeof(IShellItem2).GUID;
                fixed (char* text = file)
                {
                    _ = PInvoke.SHCreateItemFromParsingName(text, null, &wanted, out object item).ThrowOnFailure();
                    IShellItem2 link = (IShellItem2)item;
                    return new(
                        Read(link, PInvoke.PKEY_AppUserModel_ID),
                        Read(link, PInvoke.PKEY_Link_TargetParsingPath),
                        Read(link, PInvoke.PKEY_Link_Arguments) is not null);
                }
            }
            catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or InvalidCastException or ArgumentException)
            {
                return null;
            }
        }

        /// <summary>One property of a shortcut; null when it does not have it.</summary>
        private static unsafe string? Read(IShellItem2 link, PROPERTYKEY key)
        {
            try
            {
                link.GetString(key, out PWSTR text);
                string value = text.ToString();
                Marshal.FreeCoTaskMem((nint)text.Value);
                return value.Length > 0 ? value : null;
            }
            catch (COMException)
            {
                return null;
            }
        }
    }
}
