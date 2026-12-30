namespace MosaicShell.Core.Services
{
    /// <summary>One top-level window: its handle, title, taskbar identity and the program that owns it.</summary>
    public sealed record AppWindow(nint Handle, string Title, string? AppUserModelId, string? ProgramName)
    {
        /// <summary>The whole path of the program, where it can be read.</summary>
        public string? ProgramPath { get; init; }
    }

    /// <summary>
    /// Which window belongs to the app Windows' media controls name. That name is the app's taskbar identity (Store apps,
    /// installed web apps, Firefox) or, for a plain program, its name with or without ".exe" (Spotify.exe, MSEdge).
    /// </summary>
    public static class SmtcAppWindowPolicy
    {
        /// <param name="windows">Topmost first.</param>
        /// <param name="sourceAppId">The media session's <c>SourceAppUserModelId</c>.</param>
        /// <param name="title">The track, which a browser shows in the playing window's title.</param>
        public static AppWindow? Pick(IReadOnlyList<AppWindow> windows, string? sourceAppId, string? title)
        {
            if (string.IsNullOrWhiteSpace(sourceAppId))
            {
                return null;
            }

            List<AppWindow> own = [.. windows.Where(w => Same(w.AppUserModelId, sourceAppId))];
            if (own.Count == 0)
            {
                own = [.. windows.Where(w => Same(WithoutExe(w.ProgramName), WithoutExe(sourceAppId)))];
            }

            return (string.IsNullOrWhiteSpace(title)
                    ? null
                    : own.FirstOrDefault(w => w.Title.Contains(title, StringComparison.OrdinalIgnoreCase)))
                ?? own.FirstOrDefault();
        }

        private static bool Same(string? a, string? b)
        {
            return !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static string? WithoutExe(string? name)
        {
            return name is not null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
        }
    }
}
