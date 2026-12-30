using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Shell.PropertiesSystem;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Finds the windows of other apps and brings one to the front. Windows allows it because the click or key that asked for
    /// it went to this process.
    /// </summary>
    internal static class WindowsAppWindows
    {
        /// <summary>For a media session's app (<see cref="SmtcAppWindowPolicy"/>).</summary>
        public static void Activate(string? sourceAppId, string? title)
        {
            if (SmtcAppWindowPolicy.Pick(Visible(), sourceAppId, title) is { } window)
            {
                _ = Show(window);
            }
        }

        public static bool Show(AppWindow window)
        {
            HWND handle = new(window.Handle);
            if (PInvoke.IsIconic(handle))
            {
                _ = PInvoke.ShowWindow(handle, SHOW_WINDOW_CMD.SW_RESTORE);
            }

            return PInvoke.SetForegroundWindow(handle);
        }

        /// <summary>Those of <see cref="Visible"/> that the taskbar would show, on any virtual desktop.</summary>
        public static List<AppWindow> OnTaskbar()
        {
            return [.. Visible().Where(w => IsOnTaskbar(new HWND(w.Handle), w.ProgramName))];
        }

        private static unsafe bool IsOnTaskbar(HWND handle, string? program)
        {
            if (((WINDOW_EX_STYLE)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE)).HasFlag(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW))
            {
                return false;
            }

            // Windows keeps closed Store apps as hidden windows of this program. For other programs hidden means another desktop.
            int cloaked = 0;
            return program != "ApplicationFrameHost"
                || PInvoke.DwmGetWindowAttribute(handle, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(int)).Failed
                || cloaked == 0;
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
                        windows.Add(new AppWindow(handle, title, AppUserModelIdOf(handle), ProgramOf(handle)) { ProgramPath = PathOf(handle) });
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

        private static unsafe string? PathOf(HWND handle)
        {
            uint pid = 0;
            _ = PInvoke.GetWindowThreadProcessId(handle, &pid);
            using SafeFileHandle process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            char* text = stackalloc char[1024];
            uint length = 1024;
            return !process.IsInvalid && PInvoke.QueryFullProcessImageName(new HANDLE(process.DangerousGetHandle()), PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, text, &length)
                ? new string(text, 0, (int)length)
                : null;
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
