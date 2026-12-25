using Avalonia.Platform;

namespace MosaicShell.Host.Capabilities
{
    internal static class MonitorScreen
    {
        /// <summary>
        /// The screen for the monitor setting: 1 or less is the primary, and a number past the last screen is the last.
        /// Null when there is no screen.
        /// </summary>
        public static Screen? Resolve(IReadOnlyList<Screen> screens, int monitorIndexOneBased)
        {
            if (screens.Count == 0)
            {
                return null;
            }

            if (monitorIndexOneBased <= 1)
            {
                return screens.FirstOrDefault(static s => s.IsPrimary) ?? screens[0];
            }

            int index = Math.Clamp(monitorIndexOneBased - 1, 0, screens.Count - 1);
            return screens[index];
        }
    }
}
