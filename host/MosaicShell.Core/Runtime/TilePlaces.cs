namespace MosaicShell.Core.Runtime
{
    /// <summary>
    /// Where each tile was when it was last open, kept while it is closed. <see cref="SessionStore"/> lists only the open ones.
    /// </summary>
    public sealed class TilePlaces
    {
        private readonly Dictionary<string, TileSessionState> _places =
            (File.Exists(StorePath) ? SessionStore.Read(StorePath) : SessionStore.Load())
            .DistinctBy(s => s.ModuleId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(s => s.ModuleId, StringComparer.OrdinalIgnoreCase);

        private static string StorePath => Path.Combine(AppPaths.ConfigDirectory, "places.json");

        public TileSessionState? Find(string moduleId)
        {
            return _places.GetValueOrDefault(moduleId);
        }

        /// <summary>Keeps <paramref name="place"/>; null when the tile is where it always opens.</summary>
        public void Remember(string moduleId, TileSessionState? place)
        {
            if (Find(moduleId) == place)
            {
                return;
            }

            _ = _places.Remove(moduleId);
            if (place is not null)
            {
                _places[moduleId] = place;
            }

            SessionStore.Write(StorePath, _places.Values);
        }
    }
}
