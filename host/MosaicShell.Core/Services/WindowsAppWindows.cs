using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.UI.Shell.PropertiesSystem;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Brings the window of a media session's app to the front (<see cref="SmtcAppWindowPolicy"/>). Windows allows it
    /// because the click that asked for it went to this process.
    /// </summary>
    internal static class WindowsAppWindows
    {
        public static void Activate(string? sourceAppId, string? title)
        {
            if (SmtcAppWindowPolicy.Pick(Visible(), sourceAppId, title) is not { } window)
            {
                return;
            }

            HWND handle = new(window.Handle);
            if (PInvoke.IsIconic(handle))
            {
                _ = PInvoke.ShowWindow(handle, SHOW_WINDOW_CMD.SW_RESTORE);
            }

            _ = PInvoke.SetForegroundWindow(handle);
        }

        /// <summary>The titled, visible top-level windows, topmost first (the order Windows enumerates them in).</summary>
        private static List<AppWindow> Visible()
        {
            List<AppWindow> windows = [];
            _ = PInvoke.EnumWindows(
                (handle, _) =>
                {
                    if (PInvoke.IsWindowVisible(handle) && TitleOf(handle) is { Length: > 0 } title)
                    {
                        windows.Add(new AppWindow(handle, title, AppUserModelIdOf(handle), ProgramOf(handle)));
                    }

                    return true;
                },
                0);
            return windows;
        }

        private static string TitleOf(HWND handle)
        {
            int length = PInvoke.GetWindowTextLength(handle);
            if (length <= 0)
            {
                return "";
            }

            char[] buffer = new char[length + 1];
            return new string(buffer, 0, PInvoke.GetWindowText(handle, buffer));
        }

        /// <summary>The window's own taskbar identity, which Store apps and installed web apps set; null when it has none.</summary>
        private static string? AppUserModelIdOf(HWND handle)
        {
            try
            {
                _ = PInvoke.SHGetPropertyStoreForWindow(handle, out IPropertyStore store).ThrowOnFailure();
                store.GetValue(PInvoke.PKEY_AppUserModel_ID, out PROPVARIANT value);
                char[] buffer = new char[256];
                bool read = PInvoke.PropVariantToString(value, buffer).Succeeded;
                _ = PInvoke.PropVariantClear(ref value);
                string id = new string(buffer).TrimEnd('\0');
                return read && id.Length > 0 ? id : null;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException)
            {
                return null;
            }
        }

        private static unsafe string? ProgramOf(HWND handle)
        {
            uint pid = 0;
            _ = PInvoke.GetWindowThreadProcessId(handle, &pid);
            try
            {
                using Process process = Process.GetProcessById((int)pid);
                return process.ProcessName;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return null;
            }
        }
    }
}
