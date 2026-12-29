namespace MosaicShell.Core.Modules
{
    /// <summary>How well an app fits what is typed, for every launcher.</summary>
    public static class LaunchMatch
    {
        public const int None = int.MaxValue;

        /// <summary>0 is the best; <see cref="None"/> does not fit at all. Everything fits when nothing is typed.</summary>
        public static int Rank(string name, string target, string typed)
        {
            return typed.Length == 0 || name.Equals(typed, StringComparison.CurrentCultureIgnoreCase) ? 0
                : name.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase) ? 1
                : name.Contains(" " + typed, StringComparison.CurrentCultureIgnoreCase) ? 2
                : name.Contains(typed, StringComparison.CurrentCultureIgnoreCase) ? 3
                : ProgramName(target).Contains(typed, StringComparison.OrdinalIgnoreCase) ? 4
                : None;
        }

        /// <summary>The target without its folders, which would match far too much.</summary>
        private static string ProgramName(string target)
        {
            return target[(target.LastIndexOfAny(['\\', '/']) + 1)..];
        }
    }
}
