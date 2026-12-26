namespace MosaicShell.Core.Modules
{
    /// <summary>What Inlay lists for what is typed, the best match first.</summary>
    public static class InlayLaunchLogic
    {
        private const string PinnedGroup = "Pinned";
        private const int NoMatch = int.MaxValue;

        public static bool IsPinned(LaunchTarget target)
        {
            return target.Group == PinnedGroup;
        }

        public static IReadOnlyList<LaunchTarget> BuildTargets(string? filter, IReadOnlyList<string> pins)
        {
            return BuildTargets(filter, pins, LaunchTargetCatalog.All(), OperatingSystem.IsWindows());
        }

        internal static IReadOnlyList<LaunchTarget> BuildTargets(
            string? filter, IReadOnlyList<string> pins, IReadOnlyList<LaunchTarget> catalog, bool windows = true)
        {
            string typed = filter?.Trim() ?? "";
            return [.. Pinned(pins, catalog, windows).Concat(catalog)
                .DistinctBy(t => t.Target, StringComparer.OrdinalIgnoreCase)
                .Select(t => (Target: t, Rank: Rank(t, typed)))
                .Where(t => t.Rank != NoMatch)
                .OrderBy(t => t.Rank)
                .Select(t => t.Target)];
        }

        /// <summary>Whether <paramref name="typed"/> is a path or an address, which opens without being in the list.</summary>
        public static bool CanOpenAsTyped(string? typed)
        {
            string text = typed?.Trim() ?? "";
            return text.StartsWith('/')
                || text.StartsWith(@"\\", StringComparison.Ordinal)
                || (!text.Contains(' ') && Uri.TryCreate(text, UriKind.Absolute, out _))
                || (text.Length > 2 && char.IsAsciiLetter(text[0]) && text[1] == ':' && text[2] is '\\' or '/');
        }

        private static IEnumerable<LaunchTarget> Pinned(IReadOnlyList<string> pins, IReadOnlyList<LaunchTarget> catalog, bool windows)
        {
            foreach (string pin in pins)
            {
                if (LaunchTargetCatalog.TryResolveLabel(pin, catalog, out string target, out string name)
                    && (windows || !LaunchTargetCatalog.IsWindowsOnly(target)))
                {
                    yield return new LaunchTarget(name, target, PinnedGroup);
                }
            }
        }

        /// <summary>How well an app matches, 0 being best. Apps that match equally well keep the order they came in.</summary>
        private static int Rank(LaunchTarget app, string typed)
        {
            string name = app.DisplayName;
            return typed.Length == 0 || name.Equals(typed, StringComparison.CurrentCultureIgnoreCase) ? 0
                : name.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase) ? 1
                : name.Contains(" " + typed, StringComparison.CurrentCultureIgnoreCase) ? 2
                : name.Contains(typed, StringComparison.CurrentCultureIgnoreCase) ? 3
                : ProgramName(app.Target).Contains(typed, StringComparison.OrdinalIgnoreCase) ? 4
                : NoMatch;
        }

        /// <summary>The target without its folders, which would match far too much.</summary>
        private static string ProgramName(string target)
        {
            return target[(target.LastIndexOfAny(['\\', '/']) + 1)..];
        }
    }
}
