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
                : StartsEveryWord(name, typed) || Initials(name).StartsWith(typed, StringComparison.CurrentCultureIgnoreCase) ? 4
                : ProgramName(target).Contains(typed, StringComparison.OrdinalIgnoreCase) ? 5
                : None;
        }

        /// <summary>For words that something is found by without being called so: after every match by name.</summary>
        public static int RankWords(string words, string typed)
        {
            return typed.Length > 1 && StartsEveryWord(words, typed) ? 6 : None;
        }

        /// <summary><c>dis set</c> for Display Settings: each typed word starts one of the name's.</summary>
        private static bool StartsEveryWord(string name, string typed)
        {
            string[] words = Words(name);
            return Words(typed) is { Length: > 0 } parts
                && parts.All(part => words.Any(word => word.StartsWith(part, StringComparison.CurrentCultureIgnoreCase)));
        }

        /// <summary><c>vsc</c> for Visual Studio Code. One letter is no initials.</summary>
        private static string Initials(string name)
        {
            return Words(name) is { Length: > 1 } words ? string.Concat(words.Select(w => w[0])) : "";
        }

        private static string[] Words(string text)
        {
            return text.Split([' ', '-', ';', ',', '.', '(', ')', '/'], StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>The target without its folders, which would match far too much.</summary>
        private static string ProgramName(string target)
        {
            return target[(target.LastIndexOfAny(['\\', '/']) + 1)..];
        }
    }
}
