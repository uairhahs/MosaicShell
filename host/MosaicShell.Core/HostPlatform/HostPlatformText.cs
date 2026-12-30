using MosaicShell.Core.Services.Xdg;

namespace MosaicShell.Core.HostPlatform
{
    /// <summary>
    /// The Hub's texts that name the operating system, for the system the Host runs on:
    /// Windows, or on Linux the desktop where it is known (<see cref="XdgCurrentDesktop"/>). Kept pure so it is tested on
    /// every OS.
    /// </summary>
    /// <param name="OsName">The system as the texts name it: Windows, KDE Plasma, GNOME or Linux.</param>
    /// <param name="About">The Hub's About text.</param>
    /// <param name="Autostart">The start-at-login toggle's description.</param>
    /// <param name="AccentPlaceholder">The accent box's placeholder, for the System accent.</param>
    public sealed record HostPlatformText(
        string OsName,
        string About,
        string Autostart,
        string AccentPlaceholder)
    {
        public const string Windows = "Windows";
        public const string Plasma = "KDE Plasma";
        public const string Gnome = "GNOME";
        public const string Linux = "Linux";

        /// <summary>The texts for this process's system.</summary>
        public static HostPlatformText Current { get; } = For(OperatingSystem.IsWindows(), XdgCurrentDesktop.Current);

        public static string NameFor(bool isWindows, string? xdgCurrentDesktop)
        {
            return isWindows ? Windows
                : XdgCurrentDesktop.IsPlasma(xdgCurrentDesktop) ? Plasma
                : XdgCurrentDesktop.IsGnome(xdgCurrentDesktop) ? Gnome
                : Linux;
        }

        public static HostPlatformText For(bool isWindows, string? xdgCurrentDesktop)
        {
            string os = NameFor(isWindows, xdgCurrentDesktop);
            return new HostPlatformText(
                os,
                $"MosaicShell is a native {os} desktop shell. Add modules for pop-ups, launchers, clocks and overlays, and turn them on: they keep working in the background while MosaicShell runs, with this window closed.",
                $"Starts when you sign in to {os}.",
                "Blank uses the system accent");
        }

        /// <summary>
        /// Said of a shortcut taken from the system: a program without administrator rights gets no key presses, not even
        /// through a hook, while a window with them has the focus.
        /// </summary>
        public string TakenShortcut(string gesture)
        {
            return $"{OsName} keeps {gesture} from MosaicShell while an app that runs as administrator is in front.";
        }

        /// <summary>The status line when a captured shortcut is one the system keeps.</summary>
        public string ReservedShortcut(string gesture)
        {
            return $"{gesture} is reserved by {OsName}. Pick Ctrl+Alt+Letter instead.";
        }
    }
}
