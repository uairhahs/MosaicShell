namespace MosaicShell.Core.Services.Linux
{
    /// <summary><see cref="IRunningApps"/> by the name of an app's .desktop file, which its windows carry.</summary>
    /// <param name="windows">What brings a window to the front here, or null where nothing can.</param>
    /// <param name="find">The installed app with an id such as <c>firefox.desktop</c>.</param>
    public sealed class LinuxRunningApps(IAppWindowActivator? windows, Func<string, DesktopEntry?> find) : IRunningApps
    {
        private const string Extension = ".desktop";

        /// <summary>The caller waits for the answer, to start the app when there is no window.</summary>
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(1);

        public bool CanShow => windows is not null;

        public bool TryShow(string launchTarget)
        {
            // The window of a text program is its terminal's.
            if (windows is null || !launchTarget.EndsWith(Extension, StringComparison.Ordinal) || find(launchTarget) is not { Terminal: false } app)
            {
                return false;
            }

            AppWindowTarget target = new(null, launchTarget[..^Extension.Length], null) { WindowClass = app.WindowClass };
            // Off the caller's thread, so a caller with a synchronization context cannot deadlock the reply.
            Task<bool> shown = Task.Run(() => windows.ActivateAsync(target));
            return shown.Wait(Wait) && shown.Result;
        }
    }
}
