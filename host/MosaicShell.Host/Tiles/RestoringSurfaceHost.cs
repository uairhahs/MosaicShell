using MosaicShell.Core.Runtime;

namespace MosaicShell.Host.Tiles
{
    /// <summary>Opens each widget where, and as big as, it was when it was last open.</summary>
    internal sealed class RestoringSurfaceHost(AvaloniaTileSurfaceHost inner) : ITileSurfaceHost
    {
        /// <summary>Read once: the first widget to open rewrites the file with only itself in it.</summary>
        private readonly Dictionary<string, TileSessionState> _saved = SessionStore.Load()
            .DistinctBy(s => s.ModuleId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(s => s.ModuleId, StringComparer.OrdinalIgnoreCase);

        public bool Show(string moduleId, out string? error)
        {
            _ = _saved.Remove(moduleId, out TileSessionState? prior);
            return inner.Show(moduleId, prior, out error);
        }

        public void Focus(string moduleId)
        {
            inner.Focus(moduleId);
        }

        public void Close(string moduleId)
        {
            inner.Close(moduleId);
        }
    }
}
