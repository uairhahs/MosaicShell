using System.Diagnostics;
using System.Globalization;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>The installed apps, and how to start one, in the user's language and desktop.</summary>
    public static class LinuxAppLauncher
    {
        /// <summary>Terminals, with the option that gives each a command to run.</summary>
        private static readonly (string Program, string[] Options)[] Terminals =
        [
            ("xdg-terminal-exec", []),
            ("konsole", ["-e"]),
            ("gnome-terminal", ["--"]),
            ("kitty", []),
            ("alacritty", ["-e"]),
            ("foot", []),
            ("xterm", ["-e"]),
        ];

        /// <summary>The user's language as .desktop files write it, such as <c>de_AT</c>.</summary>
        private static string Language => CultureInfo.CurrentUICulture.Name.Replace('-', '_');

        /// <summary>The apps a launcher lists here.</summary>
        public static IReadOnlyList<(string Id, DesktopEntry Entry)> Apps()
        {
            string[] desktops = (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Split(':');
            return LinuxDesktopEntries.ForCurrentUser().Apps(desktops, Language);
        }

        /// <summary>The pages of the desktop's settings app, where it lists them.</summary>
        public static IEnumerable<(string Id, DesktopEntry Entry)> SettingsPages()
        {
            return Xdg.XdgCurrentDesktop.IsPlasma(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"))
                ? LinuxDesktopEntries.ForCurrentUser().All(Language).Where(page => page.Entry.IsSettingsPage && !page.Id.EndsWith("_x11.desktop", StringComparison.Ordinal))
                : [];
        }

        /// <summary>How to run a line in a terminal that stays open for its output, or null when there is no terminal.</summary>
        public static ProcessStartInfo? InTerminal(string line)
        {
            return InTerminal(["sh", "-c", line + "\nexec \"${SHELL:-sh}\""], IsOnPath) is { } command
                ? new ProcessStartInfo(command.First(), command.Skip(1)) { WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }
                : null;
        }

        private static IEnumerable<string>? InTerminal(IEnumerable<string> command, Func<string, bool> isOnPath)
        {
            (string? terminal, string[] options) = Terminals.FirstOrDefault(t => isOnPath(t.Program));
            return terminal is null ? null : [terminal, .. options, .. command];
        }

        /// <summary>How to start the app with this id, or null when it is not installed or needs a terminal and there is none.</summary>
        public static ProcessStartInfo? StartInfo(string id)
        {
            return Find(id) is { } app ? StartInfo(app, IsOnPath) : null;
        }

        /// <summary>The app with this id, or null when it is not installed.</summary>
        public static DesktopEntry? Find(string id)
        {
            return LinuxDesktopEntries.ForCurrentUser().Find(id, Language);
        }

        /// <summary>How to start <paramref name="app"/>, or null when it needs a terminal and there is none.</summary>
        public static ProcessStartInfo? StartInfo(DesktopEntry app, Func<string, bool> isOnPath)
        {
            IEnumerable<string> command = app.Command;
            if (app.Terminal)
            {
                if (InTerminal(command, isOnPath) is not { } inTerminal)
                {
                    return null;
                }

                command = inTerminal;
            }

            return new ProcessStartInfo(command.First(), command.Skip(1))
            {
                WorkingDirectory = app.WorkingDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            };
        }

        public static bool IsOnPath(string program)
        {
            return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Any(dir => File.Exists(Path.Combine(dir, program)));
        }
    }
}
