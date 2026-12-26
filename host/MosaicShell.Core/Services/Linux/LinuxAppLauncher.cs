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

        /// <summary>How to start the app with this id, or null when it is not installed or needs a terminal and there is none.</summary>
        public static ProcessStartInfo? StartInfo(string id)
        {
            return LinuxDesktopEntries.ForCurrentUser().Find(id, Language) is DesktopEntry app ? StartInfo(app, IsOnPath) : null;
        }

        /// <summary>How to start <paramref name="app"/>, or null when it needs a terminal and there is none.</summary>
        public static ProcessStartInfo? StartInfo(DesktopEntry app, Func<string, bool> isOnPath)
        {
            IEnumerable<string> command = app.Command;
            if (app.Terminal)
            {
                (string? terminal, string[] options) = Terminals.FirstOrDefault(t => isOnPath(t.Program));
                if (terminal is null)
                {
                    return null;
                }

                command = [terminal, .. options, .. command];
            }

            return new ProcessStartInfo(command.First(), command.Skip(1))
            {
                WorkingDirectory = app.WorkingDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            };
        }

        private static bool IsOnPath(string program)
        {
            return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Any(dir => File.Exists(Path.Combine(dir, program)));
        }
    }
}
