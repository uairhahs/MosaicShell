#if WINDOWS
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MosaicShell.Core.Services
{
    /// <summary>Locking, leaving and the Recycle Bin on Windows.</summary>
    public sealed partial class WindowsSystemCommands : ISystemCommands
    {
        public bool Offers(SystemCommand command)
        {
            return true;
        }

        public bool Run(SystemCommand command)
        {
            return command switch
            {
                SystemCommand.Lock => LockWorkStation(),
                SystemCommand.Sleep => Sleep(),
                SystemCommand.LogOut => Shutdown("/l"),
                // Without /f, so that apps can still ask about unsaved work.
                SystemCommand.Restart => Shutdown("/r", "/t", "0"),
                SystemCommand.ShutDown => Shutdown("/s", "/t", "0"),
                SystemCommand.EmptyBin => EmptyBin(),
                _ => false,
            };
        }

        /// <summary>Returns once the computer wakes, so not on the caller's thread.</summary>
        private static bool Sleep()
        {
            _ = Task.Run(() => SetSuspendState(false, false, false));
            return true;
        }

        private static bool EmptyBin()
        {
            // No question, window or sound of its own: the palette has asked.
            _ = Task.Run(() => SHEmptyRecycleBin(0, null, 0x7));
            return true;
        }

        private static bool Shutdown(params string[] how)
        {
            try
            {
                using Process? started = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), how) { CreateNoWindow = true });
                return started is not null;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                DiagnosticLog.Append("launcher.log", $"shutdown did not start: {ex.Message}");
                return false;
            }
        }

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool LockWorkStation();

        [LibraryImport("powrprof.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static partial bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate, [MarshalAs(UnmanagedType.U1)] bool force, [MarshalAs(UnmanagedType.U1)] bool withoutWaking);

        [LibraryImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int SHEmptyRecycleBin(nint window, string? drive, uint flags);
    }
}
#endif
