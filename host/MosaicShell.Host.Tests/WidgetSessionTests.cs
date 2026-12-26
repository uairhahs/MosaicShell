using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Tests
{
    /// <summary>Widgets come back where they were, at the size they had.</summary>
    public sealed class WidgetSessionTests : HeadlessHostTest
    {
        [AvaloniaFact]
        public void Every_widget_comes_back_at_its_own_place_and_size()
        {
            TileSessionState[] saved = [new("Canvas", 60, 70, 380, 440), new("Chrono", 500, 200, 520, 410)];
            SessionStore.Save(saved);
            using HostServices services = HostServicesFakes.Create();
            AvaloniaTileSurfaceHost windows = new(services, NullHostUiBridge.Instance);
            RestoringSurfaceHost host = new(windows);

            foreach (TileSessionState widget in saved)
            {
                _ = host.Show(widget.ModuleId, out string? error).Should().BeTrue(error);
            }

            HeadlessPump.For(100);
            windows.PersistAll();
            _ = SessionStore.Load().Should().BeEquivalentTo(saved);

            foreach (TileSessionState widget in saved)
            {
                host.Close(widget.ModuleId);
            }
        }
    }
}
