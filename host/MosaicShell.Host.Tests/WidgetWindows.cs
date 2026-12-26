using Avalonia.Controls;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    internal static class WidgetWindows
    {
        /// <summary>A widget's window on a pretend desktop, around its own view or <paramref name="view"/>.</summary>
        public static TileOverlayWindow Open(string moduleId, Control? view = null, HostServices? services = null)
        {
            _ = ModuleCatalog.TryGet(moduleId, out ModuleInfo? info);
            services ??= HostServicesFakes.Create();
            TileOverlayWindow window = new(
                info!, view ?? TileSurfaceFactory.Create(info!, services), NullHostUiBridge.Instance, services.TransparencyEffects);
            window.Show();
            return window;
        }
    }
}
