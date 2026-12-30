using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Shell;

namespace MosaicShell.Core.Services
{
    /// <summary>App icons as Explorer shows them.</summary>
    public sealed class WindowsAppIcons : IAppIcons
    {
        /// <summary>The folder of every app in Start, by its application user model id.</summary>
        public const string AppsFolder = @"shell:AppsFolder\";

        private const string SettingsApp = AppsFolder + "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
        private const string AppPaths = @"Software\Microsoft\Windows\CurrentVersion\App Paths\";

        public AppIconImage? Find(string source, int pixels)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return null;
            }

            try
            {
                SIZE size = new(pixels, pixels);
                Item(ShellName(source)).GetImage(size, SIIGBF.SIIGBF_ICONONLY | SIIGBF.SIIGBF_SCALEUP, out DeleteObjectSafeHandle picture);
                using (picture)
                {
                    return Pixels(picture);
                }
            }
            catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or InvalidCastException or ArgumentException)
            {
                // Nothing by that name.
                return null;
            }
        }

        private static unsafe IShellItemImageFactory Item(string name)
        {
            Guid wanted = typeof(IShellItemImageFactory).GUID;
            fixed (char* text = name)
            {
                _ = PInvoke.SHCreateItemFromParsingName(text, null, &wanted, out object item).ThrowOnFailure();
                return (IShellItemImageFactory)item;
            }
        }

        private static string ShellName(string source)
        {
            return source.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase) ? SettingsApp
                : source.Contains('\\') || source.Contains(':') ? source
                : ProgramFile(source) ?? source;
        }

        /// <summary>The file a bare name such as "notepad" starts, found the way Run finds it.</summary>
        internal static string? ProgramFile(string name)
        {
            string file = Path.HasExtension(name) ? name : name + ".exe";
            foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using RegistryKey? key = root.OpenSubKey(AppPaths + file);
                if (key?.GetValue(null) is string { Length: > 0 } known && Environment.ExpandEnvironmentVariables(known.Trim('"')) is string path && File.Exists(path))
                {
                    return path;
                }
            }

            return Environment.ExpandEnvironmentVariables(Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(dir => Path.Combine(dir.Trim('"'), file))
                .FirstOrDefault(File.Exists);
        }

        private static unsafe AppIconImage? Pixels(DeleteObjectSafeHandle picture)
        {
            HBITMAP handle = new(picture.DangerousGetHandle());
            BITMAP shape = default;
            if (PInvoke.GetObject(handle, sizeof(BITMAP), &shape) == 0 || shape.bmWidth <= 0 || shape.bmHeight == 0)
            {
                return null;
            }

            int height = Math.Abs(shape.bmHeight);
            BITMAPINFO wanted = default;
            wanted.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
            wanted.bmiHeader.biWidth = shape.bmWidth;
            // A negative height asks for the top row first.
            wanted.bmiHeader.biHeight = -height;
            wanted.bmiHeader.biPlanes = 1;
            wanted.bmiHeader.biBitCount = 32;
            byte[] data = new byte[shape.bmWidth * height * 4];
            HDC screen = PInvoke.GetDC(HWND.Null);
            try
            {
                fixed (byte* rows = data)
                {
                    return PInvoke.GetDIBits(screen, handle, 0, (uint)height, rows, &wanted, DIB_USAGE.DIB_RGB_COLORS) == 0
                        ? null
                        : new AppIconImage(AppIconFormat.Pixels, data, shape.bmWidth, height);
                }
            }
            finally
            {
                _ = PInvoke.ReleaseDC(HWND.Null, screen);
            }
        }
    }
}
