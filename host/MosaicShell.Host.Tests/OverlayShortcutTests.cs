using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>What a module's shortcut does with its overlay, through the real windows.</summary>
    public sealed class OverlayShortcutTests : HeadlessHostTest
    {
        /// <summary>Inlay's own view, and how many were made.</summary>
        private sealed class CountedInlay(InlayMemory memory) : ITileViewFactory
        {
            public List<InlayTileView> Made { get; } = [];

            public string ModuleId => ModuleIds.Inlay;

            public Control Create(HostServices services)
            {
                Made.Add(new InlayTileView(services, memory, [], _ => true));
                return Made[^1];
            }
        }

        [AvaloniaFact]
        public async Task An_overlay_kept_ready_is_made_before_it_is_asked_for_and_shows_what_is_true_then()
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, ModuleIds.Inlay));
            ModuleManifest.WriteDefault(ModuleIds.Inlay);
            ModuleSettingsStore.Save(ModuleIds.Inlay, new InlaySettings { Version = 1, KeepSearchSeconds = 60 });
            HostServices services = HostServicesFakes.Create();
            InlayMemory memory = new() { Typed = "old", ClosedAt = services.Clock.GetUtcNow() };
            CountedInlay inlay = new(memory);
            TileSurfaceFactory.RegistryInstance.Register(inlay);
            try
            {
                TileRuntime runtime = null!;
                AvaloniaTileSurfaceHost tiles = null!;
                AvaloniaHostUiBridge bridge = new(() => runtime, () => tiles, new NullFlyoutPresenter(), services, _ => { });
                tiles = new AvaloniaTileSurfaceHost(services, bridge, id => runtime.Stop(id));
                runtime = new TileRuntime(tiles);

                bridge.KeepOverlayReady(ModuleIds.Inlay, ready: true);
                _ = HeadlessPump.Until(() => inlay.Made.Count == 1).Should().BeTrue();
                _ = runtime.IsRunning(ModuleIds.Inlay).Should().BeFalse();
                _ = TopLevel.GetTopLevel(inlay.Made[0])!.IsVisible.Should().BeFalse();

                memory.Typed = "new";
                await bridge.ToggleOverlayAsync(ModuleIds.Inlay);
                HeadlessPump.For(60);
                _ = inlay.Made.Should().HaveCount(1, "the one that waited is shown");
                _ = TopLevel.GetTopLevel(inlay.Made[0])!.IsVisible.Should().BeTrue();
                TextBox box = inlay.Made[0].GetVisualDescendants().OfType<TextBox>().Single();
                _ = box.Text.Should().Be("new");
                _ = box.IsFocused.Should().BeTrue();

                await bridge.ToggleOverlayAsync(ModuleIds.Inlay);
                _ = HeadlessPump.Until(() => inlay.Made.Count == 2).Should().BeTrue("the next one is made once this one is gone");

                DateTimeOffset closed = memory.ClosedAt = DateTimeOffset.UnixEpoch;
                bridge.KeepOverlayReady(ModuleIds.Inlay, ready: false);
                HeadlessPump.For(60);
                _ = memory.ClosedAt.Should().Be(closed, "one that was never shown remembers nothing");
                _ = inlay.Made[1].IsAttachedToVisualTree().Should().BeFalse();
            }
            finally
            {
                TileSurfaceFactory.RegistryInstance.RegisterBuiltIns();
            }
        }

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
