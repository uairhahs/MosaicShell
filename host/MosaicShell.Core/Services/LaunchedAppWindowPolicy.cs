namespace MosaicShell.Core.Services
{
    /// <summary>What a Windows shortcut starts.</summary>
    /// <param name="AppUserModelId">The taskbar identity it gives the app; null for none.</param>
    /// <param name="ProgramPath">The program it runs; null when it names none, as for a Store app.</param>
    /// <param name="HasArguments">It runs the program with arguments, which may make it another app.</param>
    public sealed record LaunchedApp(string? AppUserModelId, string? ProgramPath, bool HasArguments);

    /// <summary>
    /// Which open window belongs to what a shortcut starts. Kept pure so it is tested on every OS.
    /// </summary>
    public static class LaunchedAppWindowPolicy
    {
        /// <summary>
        /// The topmost window with the shortcut's identity, else the topmost of its program that has no identity of its own:
        /// an installed web app runs in the browser's program and says so by its identity.
        /// </summary>
        /// <param name="windows">Topmost first.</param>
        /// <param name="app">What would be started.</param>
        public static AppWindow? Pick(IReadOnlyList<AppWindow> windows, LaunchedApp app)
        {
            return windows.FirstOrDefault(w => Same(w.AppUserModelId, app.AppUserModelId))
                ?? (app.HasArguments ? null : windows.FirstOrDefault(w => w.AppUserModelId is null && Same(w.ProgramPath, app.ProgramPath)));
        }

        private static bool Same(string? a, string? b)
        {
            return !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
