using System.Text.RegularExpressions;

namespace MosaicShell.Core.Update
{
    /// <summary>
    /// Date+build release tags: <c>yyyy.M.d-b{N}</c> (optional leading <c>v</c>).
    /// Used by GitHub release CI, assembly informational version, and update checks.
    /// </summary>
    public readonly record struct HostBuildVersionParts(int Year, int Month, int Day, int Build)
    {
    }

    public static class HostBuildVersionPolicy
    {
        /// <summary>
        /// Local builds: this label alone, or stamped as <c>0.0.0-dev.{UTC time}.g{commit}</c> by build-tarball.sh. Older than
        /// every release, so a release always replaces one.
        /// </summary>
        public const string LocalDevLabel = "0.0.0-dev";

        private static readonly Regex ReleaseTag = new(
            @"^v?(?<y>\d{4})\.(?<m>\d{1,2})\.(?<d>\d{1,2})-b(?<b>\d+)$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool TryParse(string? raw, out HostBuildVersionParts parts)
        {
            parts = default;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string text = Normalize(raw);
            Match match = ReleaseTag.Match(text);
            if (!match.Success)
            {
                return false;
            }

            parts = new HostBuildVersionParts(
                int.Parse(match.Groups["y"].Value),
                int.Parse(match.Groups["m"].Value),
                int.Parse(match.Groups["d"].Value),
                int.Parse(match.Groups["b"].Value));
            return true;
        }

        /// <summary>Negative if <paramref name="left"/> is older; positive if newer; 0 if equal.</summary>
        public static int Compare(string? left, string? right)
        {
            string a = Normalize(left);
            string b = Normalize(right);
            if (a.Equals(b, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            bool aParsed = TryParse(a, out HostBuildVersionParts aParts);
            bool bParsed = TryParse(b, out HostBuildVersionParts bParts);
            return aParsed && bParsed
                ? CompareParsed(aParts, bParts)
                : IsLocalDev(a) && bParsed ? -1 : aParsed && IsLocalDev(b) ? 1 : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsNewer(string? latest, string? current)
        {
            return Compare(latest, current) > 0;
        }

        public static bool IsLocalDev(string? label)
        {
            string text = Normalize(label);
            return text.Equals(LocalDevLabel, StringComparison.OrdinalIgnoreCase)
                || text.StartsWith(LocalDevLabel + ".", StringComparison.OrdinalIgnoreCase);
        }

        private static int CompareParsed(HostBuildVersionParts left, HostBuildVersionParts right)
        {
            int dateCompare = left.Year.CompareTo(right.Year);
            if (dateCompare != 0)
            {
                return dateCompare;
            }

            dateCompare = left.Month.CompareTo(right.Month);
            if (dateCompare != 0)
            {
                return dateCompare;
            }

            dateCompare = left.Day.CompareTo(right.Day);
            return dateCompare != 0 ? dateCompare : left.Build.CompareTo(right.Build);
        }

        private static string Normalize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return LocalDevLabel;
            }

            string text = raw.Trim();
            int plus = text.IndexOf('+');
            if (plus >= 0)
            {
                text = text[..plus];
            }

            return text.TrimStart('v', 'V');
        }
    }
}
