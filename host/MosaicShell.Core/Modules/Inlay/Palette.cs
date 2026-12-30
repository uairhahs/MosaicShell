namespace MosaicShell.Core.Modules.Inlay
{
    /// <summary>Everything Inlay finds, as one list with the best match first.</summary>
    public sealed class Palette(IReadOnlyList<IPaletteSource> sources, PaletteUsage usage)
    {
        private const int Most = 40;

        /// <summary>After everything that matches by name or by its words.</summary>
        private const int Last = 10;

        /// <summary>What fits <paramref name="text"/>. With nothing typed, everything there is, by use.</summary>
        public IReadOnlyList<PaletteItem> Find(string text)
        {
            string typed = text.Trim();
            IPaletteSource? only = typed.Length > 0 ? sources.FirstOrDefault(s => s.Prefix == typed[0]) : null;
            if (only is not null)
            {
                typed = typed[1..].Trim();
            }

            IEnumerable<PaletteItem> all = only is not null ? only.Items(typed, alone: true) : sources.SelectMany(s => s.Items(typed, alone: false));
            return [.. all
                .Select(item => (Item: item, Place: Place(item, typed)))
                .Where(found => found.Place is not null)
                // What fits equally well keeps the order it came in.
                .OrderBy(found => found.Place)
                .Take(Most)
                .Select(found => found.Item)];
        }

        /// <summary>What was used last, the latest first.</summary>
        public IReadOnlyList<PaletteItem> Recent(int most, IReadOnlyCollection<string> without)
        {
            Dictionary<string, PaletteItem> known = sources.SelectMany(s => s.Items("", alone: false))
                .DistinctBy(item => item.Key)
                .ToDictionary(item => item.Key);
            return [.. usage.Latest().Where(key => !without.Contains(key) && known.ContainsKey(key)).Take(most).Select(key => known[key])];
        }

        public void Used(PaletteItem item)
        {
            if (item.IsCounted)
            {
                usage.Count(item.Key);
            }
        }

        private double? Place(PaletteItem item, string typed)
        {
            if (item.Fixed is { } place)
            {
                return place;
            }

            int rank = LaunchMatch.Rank(item.Title, item.Target ?? "", typed);
            if (rank == LaunchMatch.None)
            {
                rank = LaunchMatch.RankWords(item.Words, typed);
            }

            // One letter is too little to put what could lose work under Enter.
            if (rank != LaunchMatch.None && typed.Length == 1 && item.Actions[0].Question is not null)
            {
                return Last;
            }

            // Much used beats a slightly better name, but never an exact one.
            return rank == LaunchMatch.None ? null : rank == 0 && typed.Length > 0 ? 0 : rank + 1 - usage.Boost(item.Key);
        }
    }
}
