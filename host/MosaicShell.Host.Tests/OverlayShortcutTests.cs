using Avalonia.Headless.XUnit;
using FluentAssertions;
using MosaicShell.Core;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Tests
{
    /// <summary>What a module's shortcut does with its overlay, through the real windows.</summary>
    public sealed class OverlayShortcutTests : HeadlessHostTest
    {
        [AvaloniaTheory]
        [InlineData(ModuleIds.Chord)]
        [InlineData(ModuleIds.Mixdeck)]
        [InlineData(ModuleIds.Inlay)]
        [InlineData(ModuleIds.Substrate)]
        public async Task The_shortcut_opens_it_and_closes_it_however_it_was_opened(string moduleId)
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, moduleId));
            ModuleManifest.WriteDefault(moduleId);
            HostServices services = HostServicesFakes.Create();
            TileRuntime runtime = null!;
            AvaloniaTileSurfaceHost tiles = null!;
            AvaloniaHostUiBridge bridge = new(() => runtime, () => tiles, new NullFlyoutPresenter(), services, _ => { });
            tiles = new AvaloniaTileSurfaceHost(services, bridge, id => runtime.Stop(id));
            runtime = new TileRuntime(tiles);

            await bridge.ToggleOverlayAsync(moduleId);
            _ = runtime.IsRunning(moduleId).Should().BeTrue();
            await bridge.ToggleOverlayAsync(moduleId);
            _ = runtime.IsRunning(moduleId).Should().BeFalse();

            await bridge.OpenOverlayAsync(moduleId);
            await bridge.OpenOverlayAsync(moduleId);
            _ = runtime.IsRunning(moduleId).Should().BeTrue("opening an open one only brings it forward");
            await bridge.ToggleOverlayAsync(moduleId);
            _ = runtime.IsRunning(moduleId).Should().BeFalse();
        }
    }
}
