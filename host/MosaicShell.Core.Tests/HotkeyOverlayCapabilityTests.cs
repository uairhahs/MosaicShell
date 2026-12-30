using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.BuiltIn;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    public sealed class HotkeyOverlayCapabilityTests : IDisposable
    {
        private readonly string _root;

        public HotkeyOverlayCapabilityTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "MosaicHotkeyOverlay_" + Guid.NewGuid().ToString("N"));
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        [Theory]
        [InlineData("Inlay")]
        [InlineData("Chord")]
        [InlineData("Substrate")]
        public async Task Armed_hotkey_toggles_its_overlay_and_no_flyout(string moduleId)
        {
            HostServices services = HostServicesFakes.Create();
            FakeHotkeyService hotkeys = (FakeHotkeyService)services.Hotkeys;
            CountingFlyouts flyouts = new();
            RecordingHostUiBridge hostUi = new();
            BridgeUi ui = new(flyouts, hostUi);

            IModuleCapability cap = moduleId switch
            {
                "Inlay" => new InlayCapability(TestCapabilityContext.Create(services, ui, moduleId)),
                "Chord" => new ChordCapability(TestCapabilityContext.Create(services, ui, moduleId)),
                _ => new SubstrateCapability(TestCapabilityContext.Create(services, ui, moduleId))
            };

            await cap.ArmAsync();
            _ = hotkeys.TryInvoke("cap:" + moduleId).Should().BeTrue();
            _ = hostUi.Toggled.Should().Equal(moduleId);
            _ = flyouts.ShowCount.Should().Be(0);
            await cap.DisarmAsync();
        }

        [Fact]
        public async Task Inlay_is_kept_ready_while_it_is_on()
        {
            RecordingHostUiBridge hostUi = new();
            using InlayCapability inlay = new(TestCapabilityContext.Create(HostServicesFakes.Create(), new BridgeUi(new CountingFlyouts(), hostUi), "Inlay"));

            await inlay.ArmAsync();
            _ = hostUi.KeptReady.Should().Equal("Inlay");

            await inlay.DisarmAsync();
            _ = hostUi.KeptReady.Should().BeEmpty();
        }

        [Theory]
        [InlineData("Mixdeck")]
        [InlineData("Inlay")]
        [InlineData("Chord")]
        [InlineData("Substrate")]
        [InlineData("Slate")]
        public async Task Turning_a_module_off_closes_what_it_has_open(string moduleId)
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, moduleId));
            ModuleManifest.WriteDefault(moduleId);
            CapabilityRegistry registry = new();
            BuiltInCapabilityFactories.RegisterAll(registry);
            RecordingHostUiBridge hostUi = new();
            using CapabilityDaemon daemon = new(registry, HostServicesFakes.Create(), new BridgeUi(new CountingFlyouts(), hostUi));
            _ = (await daemon.ArmAsync(moduleId)).Should().BeTrue();
            _ = hostUi.CloseCount.Should().Be(0);

            _ = (await daemon.DisarmAsync(moduleId)).Should().BeTrue();

            _ = hostUi.LastClosedModule.Should().Be(moduleId);
        }

        [Fact]
        public async Task Starting_again_for_a_changed_setting_leaves_it_open()
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ModulesDirectory, "Chord"));
            ModuleManifest.WriteDefault("Chord");
            CapabilityRegistry registry = new();
            BuiltInCapabilityFactories.RegisterAll(registry);
            RecordingHostUiBridge hostUi = new();
            using CapabilityDaemon daemon = new(registry, HostServicesFakes.Create(), new BridgeUi(new CountingFlyouts(), hostUi));
            _ = await daemon.ArmAsync("Chord");

            _ = (await daemon.ReArmAsync("Chord")).Should().BeTrue();

            _ = hostUi.CloseCount.Should().Be(0);
            _ = daemon.IsArmed("Chord").Should().BeTrue();
        }

        [Fact]
        public async Task Slate_idle_opens_bridge_and_respects_fullscreen_hide()
        {
            HostServices services = HostServicesFakes.Create();
            FakeIdleService idle = (FakeIdleService)services.Idle;
            FakeFullscreenProbe fullscreen = (FakeFullscreenProbe)services.Fullscreen;
            CountingFlyouts flyouts = new();
            RecordingHostUiBridge hostUi = new();
            BridgeUi ui = new(flyouts, hostUi);

            ModuleSettingsStore.Save("Slate", new SlateSettings
            {
                IdleSeconds = 30,
                HideOnFullscreen = true,
                Style = "Square"
            });

            SlateCapability cap = new(TestCapabilityContext.Create(services, ui, "Slate"));
            await cap.ArmAsync();
            _ = idle.IsStarted.Should().BeTrue();
            _ = idle.Threshold.Should().Be(TimeSpan.FromSeconds(30));

            fullscreen.IsForegroundFullscreen = true;
            idle.RaiseIdle();
            _ = hostUi.OpenCount.Should().Be(0);

            fullscreen.IsForegroundFullscreen = false;
            idle.RaiseIdle();
            _ = hostUi.OpenCount.Should().Be(1);
            _ = hostUi.LastOpenedModule.Should().Be("Slate");
            _ = flyouts.ShowCount.Should().Be(0);

            await cap.DisarmAsync();
            _ = hostUi.CloseCount.Should().Be(1);
            _ = hostUi.LastClosedModule.Should().Be("Slate");
            _ = idle.IsStarted.Should().BeFalse();
        }

        [Fact]
        public void HotkeyGestureParser_parses_win_and_space()
        {
            _ = HotkeyGestureParser.TryParse("Ctrl+Alt+I", out ModifierKeys mods, out int vk).Should().BeTrue();
            _ = mods.Should().HaveFlag(ModifierKeys.Control);
            _ = mods.Should().HaveFlag(ModifierKeys.Alt);
            _ = vk.Should().Be('I');

            _ = HotkeyGestureParser.TryParse("Ctrl+Space", out mods, out vk).Should().BeTrue();
            _ = mods.Should().HaveFlag(ModifierKeys.Control);
            _ = vk.Should().Be(0x20);
        }

        [Fact]
        public void HotkeyGestureParser_replaces_os_reserved_defaults()
        {
            _ = HotkeyGestureParser.IsLikelyOsReserved("Win+S").Should().BeTrue();
            _ = HotkeyGestureParser.EnsureRegisterable("Chord", "Win+S").Should().Be("Ctrl+Alt+K");
            _ = HotkeyGestureParser.EnsureRegisterable("Substrate", "Win+A").Should().Be("Ctrl+Alt+Q");
        }

        private sealed class CountingFlyouts : IFlyoutPresenter
        {
            public event Action<string>? TransientDismissed { add { } remove { } }
            public int ShowCount { get; private set; }
            public void Show(FlyoutRequest request)
            {
                ShowCount++;
            }

            public void Update(FlyoutRequest request)
            {
                ShowCount++;
            }

            public void SoftRefresh(FlyoutRequest request) { }
            public void Hide(string moduleId) { }
            public void HideAll() { }
            public bool IsVisible(string moduleId)
            {
                return false;
            }
        }
    }
}
