namespace MosaicShell.Core.Services
{
    /// <summary>The app whose window should come to the front. Any part can be missing; the title picks between its windows.</summary>
    public sealed record AppWindowTarget(int? ProcessId, string? AppId, string? Title)
    {
        /// <summary>What the app says its windows call themselves, where that is not its id.</summary>
        public string? WindowClass { get; init; }
    }

    /// <summary>Brings another app's window to the front.</summary>
    public interface IAppWindowActivator : IDisposable
    {
        /// <summary>Says whether a window matched; never throws.</summary>
        Task<bool> ActivateAsync(AppWindowTarget target);
    }

    /// <summary>Finds the open windows of what a launcher lists.</summary>
    public interface IRunningApps
    {
        /// <summary>Whether this desktop lets another app's window be shown.</summary>
        bool CanShow { get; }

        /// <summary>Brings the window last used of the app that <paramref name="launchTarget"/> starts to the front, and says whether it had one.</summary>
        bool TryShow(string launchTarget);
    }

    public static class RunningAppsExtensions
    {
        /// <summary>Shows the app's open window, or starts <paramref name="launchTarget"/> with <paramref name="launch"/> when it has none.</summary>
        public static bool ShowOrLaunch(this IRunningApps apps, string launchTarget, Func<string, bool> launch)
        {
            return apps.TryShow(launchTarget) || launch(launchTarget);
        }
    }

    public sealed class NoRunningApps : IRunningApps
    {
        public bool CanShow => false;

        public bool TryShow(string launchTarget)
        {
            return false;
        }
    }
}
