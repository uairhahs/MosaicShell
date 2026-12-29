using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Chord
{
    /// <summary>Which of Chord's actions fit what is typed, and which one is highlighted.</summary>
    /// <param name="Fits">For each action, in the order they are shown.</param>
    /// <param name="Best">The action Enter opens, or -1 when none fits.</param>
    public sealed record ChordFinder(IReadOnlyList<bool> Fits, int Best)
    {
        public const int Columns = 4;

        public static ChordFinder Find(IReadOnlyList<ChordAction> actions, string typed)
        {
            int[] ranks = [.. actions.Select(a => LaunchMatch.Rank(a.Name, a.Target, typed.Trim()))];
            int best = ranks.Length == 0 ? LaunchMatch.None : ranks.Min();
            return new ChordFinder([.. ranks.Select(r => r != LaunchMatch.None)], best == LaunchMatch.None ? -1 : Array.IndexOf(ranks, best));
        }

        /// <summary>The next action that fits, <paramref name="step"/> places at a time; <paramref name="from"/> when there is none that way.</summary>
        public int Next(int from, int step)
        {
            for (int i = from + step; i >= 0 && i < Fits.Count; i += step)
            {
                if (Fits[i])
                {
                    return i;
                }
            }

            return from;
        }
    }
}
