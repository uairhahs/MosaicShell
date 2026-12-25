namespace MosaicShell.Core.Modules
{
    /// <summary>Search/filter logic for Inlay overlay (shared with Host + tests).</summary>
    public static class InlayLaunchLogic
    {
        private const int MaxResults = 28;
        private const string PinnedGroup = "Pinned";

        public static IReadOnlyList<LaunchTarget> BuildTargets(string? filter, IReadOnlyList<string> pins)
        {
            string q = filter?.Trim() ?? "";
            HashSet<string> seen = [with(StringComparer.OrdinalIgnoreCase)];
            List<LaunchTarget> results = [];

            foreach (string pin in pins)
            {
                if (string.IsNullOrWhiteSpace(pin))
                {
                    continue;
                }

                if (LaunchTargetCatalog.TryResolveLabel(pin, out string? target, out string? display))
                {
                    if (!MatchesQuery(q, display, target))
                    {
                        continue;
                    }

                    if (seen.Add(target))
                    {
                        results.Add(new LaunchTarget(display, target, PinnedGroup));
                    }
                }
            }

            foreach (LaunchTarget t in LaunchTargetCatalog.Search(q, MaxResults * 2))
            {
                if (seen.Add(t.Target))
                {
                    results.Add(t);
                }

                if (results.Count >= MaxResults)
                {
                    break;
                }
            }

            return results;
        }

        public static bool TryLaunchFromQuery(string? query)
        {
            if (!LaunchTargetCatalog.TryResolveLabel(query, out string? target, out _))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(target))
            {
                return false;
            }

            try
            {
                _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = target,
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool MatchesQuery(string q, string display, string target)
        {
            return string.IsNullOrEmpty(q) || display.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || target.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || PinnedGroup.Contains(q, StringComparison.OrdinalIgnoreCase);
        }
    }
}
