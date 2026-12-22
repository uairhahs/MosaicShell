using MosaicShell.Core.HostPlatform;

namespace MosaicShell.Core.Update
{
    /// <summary>
    /// Whether a start looks for a newer release by itself. It only ever announces one; downloading and installing stay
    /// behind the buttons.
    /// </summary>
    public static class StartupUpdateCheckPolicy
    {
        /// <summary>The Store updates its own copy, so that one never asks GitHub and has no switch for it.</summary>
        public static bool IsOffered(UpdateRoute route)
        {
            return route != UpdateRoute.Store;
        }

        /// <summary>A local build is older than every release, so it would announce an update at every start.</summary>
        public static bool Runs(bool enabled, UpdateRoute route, string? currentVersion)
        {
            return enabled && IsOffered(route) && !HostBuildVersionPolicy.IsLocalDev(currentVersion);
        }
    }
}
