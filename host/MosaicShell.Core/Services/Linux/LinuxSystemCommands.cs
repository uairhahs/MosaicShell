using System.Diagnostics;
using MosaicShell.Core.Services.Xdg;
using Tmds.DBus.Protocol;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>
    /// Locking, leaving and the bin on Linux. Plasma and GNOME are asked to leave through their session managers, which let
    /// open apps ask about unsaved work; other desktops through logind, which does not.
    /// </summary>
    public sealed class LinuxSystemCommands(string? desktop, Func<string, bool> isOnPath) : ISystemCommands
    {
        private const string Login = "org.freedesktop.login1";
        private const string LoginPath = "/org/freedesktop/login1";
        private const string LoginManager = "org.freedesktop.login1.Manager";
        private const string Plasma = "org.kde.Shutdown";
        private const string Gnome = "org.gnome.SessionManager";

        /// <summary>A D-Bus call. Flag is the type of its one argument, if it has one: a yes or no for logind, a mode of 0 for GNOME.</summary>
        private sealed record Call(bool OnSystemBus, string Service, string Path, string Interface, string Member, string? Flag = null);

        public bool Offers(SystemCommand command)
        {
            return command == SystemCommand.EmptyBin ? BinCommand() is not null : Route(command) is not null;
        }

        public bool Run(SystemCommand command)
        {
            if (command == SystemCommand.EmptyBin)
            {
                return BinCommand() is { } bin && Start(bin);
            }

            if (Route(command) is not { } call || (call.OnSystemBus ? DBusAddress.System : DBusAddress.Session) is not { Length: > 0 } address)
            {
                return false;
            }

            _ = SendAsync(address, call);
            return true;
        }

        private Call? Route(SystemCommand command)
        {
            bool plasma = XdgCurrentDesktop.IsPlasma(desktop);
            bool gnome = XdgCurrentDesktop.IsGnome(desktop);
            return command switch
            {
                SystemCommand.Lock when plasma => new(false, "org.freedesktop.ScreenSaver", "/ScreenSaver", "org.freedesktop.ScreenSaver", "Lock"),
                SystemCommand.Lock when gnome => new(false, "org.gnome.ScreenSaver", "/org/gnome/ScreenSaver", "org.gnome.ScreenSaver", "Lock"),
                SystemCommand.Sleep => new(true, Login, LoginPath, LoginManager, "Suspend", "b"),
                SystemCommand.LogOut when plasma => new(false, Plasma, "/Shutdown", Plasma, "logout"),
                SystemCommand.LogOut when gnome => new(false, Gnome, "/org/gnome/SessionManager", Gnome, "Logout", "u"),
                SystemCommand.Restart when plasma => new(false, Plasma, "/Shutdown", Plasma, "logoutAndReboot"),
                SystemCommand.Restart when gnome => new(false, Gnome, "/org/gnome/SessionManager", Gnome, "Reboot"),
                SystemCommand.Restart => new(true, Login, LoginPath, LoginManager, "Reboot", "b"),
                SystemCommand.ShutDown when plasma => new(false, Plasma, "/Shutdown", Plasma, "logoutAndShutdown"),
                SystemCommand.ShutDown when gnome => new(false, Gnome, "/org/gnome/SessionManager", Gnome, "Shutdown"),
                SystemCommand.ShutDown => new(true, Login, LoginPath, LoginManager, "PowerOff", "b"),
                _ => null,
            };
        }

        /// <summary>The desktop's own tool, which knows every disk's bin.</summary>
        private ProcessStartInfo? BinCommand()
        {
            return isOnPath("ktrash6") ? new ProcessStartInfo("ktrash6", ["--empty"])
                : isOnPath("gio") ? new ProcessStartInfo("gio", ["trash", "--empty"])
                : null;
        }

        private static bool Start(ProcessStartInfo command)
        {
            try
            {
                using Process? started = Process.Start(command);
                return started is not null;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                DiagnosticLog.Append("launcher.log", $"{command.FileName} did not start: {ex.Message}");
                return false;
            }
        }

        private static async Task SendAsync(string address, Call call)
        {
            try
            {
                using DBusConnection connection = new(address);
                await connection.ConnectAsync().ConfigureAwait(false);
                await DBusCalls.CallAsync(connection, call.Service, call.Path, call.Interface, call.Member, call.Flag, call.Flag switch
                {
                    "b" => static (ref writer) => writer.WriteBool(true),
                    "u" => static (ref writer) => writer.WriteUInt32(0),
                    _ => null,
                }).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is DBusErrorReplyException or DBusConnectionException or ObjectDisposedException)
            {
                DiagnosticLog.Append("launcher.log", $"{call.Member} was refused: {ex.Message}");
            }
        }
    }
}
