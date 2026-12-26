using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.BuiltIn;
using MosaicShell.Core.HubShell;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    [Collection("AppPathsIsolation")]
    public sealed class SlateCapabilityTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicSlateCap_" + Guid.NewGuid().ToString("N"));
        private readonly HostServices _services = HostServicesFakes.Create();
        private readonly RecordingHostUiBridge _hostUi = new();

        public SlateCapabilityTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        private async Task<SlateCapability> Armed(SlateSettings settings)
        {
            ModuleSettingsStore.Save("Slate", settings);
            SlateCapability cap = new(TestCapabilityContext.Create(_services, new BridgeUi(new NullFlyoutPresenter(), _hostUi), "Slate"));
            await cap.ArmAsync();
            return cap;
        }

        private void GoIdle()
        {
            ((FakeIdleService)_services.Idle).RaiseIdle();
        }

        [Theory]
        [InlineData(true, true, 0)]
        [InlineData(true, false, 1)]
        [InlineData(false, true, 1)]
        public async Task It_stays_hidden_while_media_plays_only_when_asked(bool notWhileMediaPlays, bool playing, int opened)
        {
            ((FakeMediaSessionService)_services.Media).Current = new MediaSessionInfo("Track", "Artist", "app", playing);
            using SlateCapability cap = await Armed(new SlateSettings { NotWhileMediaPlays = notWhileMediaPlays });

            GoIdle();

            _ = _hostUi.OpenCount.Should().Be(opened);
        }

        [Fact]
        public async Task What_kept_it_hidden_only_delays_it_while_nobody_is_there()
        {
            FakeMediaSessionService media = (FakeMediaSessionService)_services.Media;
            media.Current = new MediaSessionInfo("Track", "Artist", "app", true);
            _services.Idle.Threshold = TimeSpan.FromSeconds(30);
            ((FakeIdleService)_services.Idle).IdleTime = TimeSpan.FromMinutes(6);
            using SlateCapability cap = await Armed(new SlateSettings { NotWhileMediaPlays = true });
            GoIdle();
            _ = _hostUi.OpenCount.Should().Be(0);

            media.Current = null;

            _ = SpinWait.SpinUntil(() => _hostUi.OpenCount == 1, TimeSpan.FromSeconds(10)).Should().BeTrue();
        }

        [Theory]
        [InlineData("Progman", true)]
        [InlineData("WorkerW", true)]
        [InlineData("Chrome_WidgetWin_1", false)]
        public void The_Windows_desktop_is_no_full_screen_app(string windowClass, bool desktop)
        {
            _ = FullscreenPolicy.IsDesktop(windowClass).Should().Be(desktop);
        }

        [Fact]
        public async Task The_show_shortcut_opens_it_at_once_even_when_paused()
        {
            using SlateCapability cap = await Armed(new SlateSettings { ShowNowGesture = "Ctrl+Alt+L", Paused = true });

            _ = ((FakeHotkeyService)_services.Hotkeys).TryInvoke("cap:Slate:show").Should().BeTrue();

            _ = _hostUi.OpenCount.Should().Be(1);
        }

        [Fact]
        public async Task The_pause_shortcut_turns_the_idle_clock_off_and_on_again()
        {
            using SlateCapability cap = await Armed(new SlateSettings { PauseGesture = "Ctrl+Alt+P" });
            FakeHotkeyService hotkeys = (FakeHotkeyService)_services.Hotkeys;

            _ = hotkeys.TryInvoke("cap:Slate:pause").Should().BeTrue();
            GoIdle();
            _ = _hostUi.OpenCount.Should().Be(0);
            _ = ModuleSettingsStore.Load("Slate", () => new SlateSettings()).Paused.Should().BeTrue();

            _ = hotkeys.TryInvoke("cap:Slate:pause").Should().BeTrue();
            GoIdle();
            _ = _hostUi.OpenCount.Should().Be(1);
        }

        [Fact]
        public async Task Without_shortcuts_it_registers_none_and_turning_it_off_lets_go_of_them()
        {
            FakeHotkeyService hotkeys = (FakeHotkeyService)_services.Hotkeys;
            using (SlateCapability none = await Armed(new SlateSettings()))
            {
                _ = hotkeys.TryInvoke("cap:Slate:show").Should().BeFalse();
                _ = none.HotkeyError.Should().BeNull();
            }

            SlateCapability cap = await Armed(new SlateSettings { ShowNowGesture = "Ctrl+Alt+L" });
            await cap.DisarmAsync();
            _ = hotkeys.TryInvoke("cap:Slate:show").Should().BeFalse();
        }

        [Fact]
        public async Task A_shortcut_another_app_holds_is_reported_and_the_idle_clock_still_works()
        {
            ((FakeHotkeyService)_services.Hotkeys).FailRegistrations = true;
            using SlateCapability cap = await Armed(new SlateSettings { ShowNowGesture = "Ctrl+Alt+L" });

            _ = cap.HotkeyError.Should().Contain("Ctrl+Alt+L");
            GoIdle();
            _ = _hostUi.OpenCount.Should().Be(1);
        }

        [Fact]
        public void Its_status_line_says_when_it_is_paused()
        {
            ModuleSettingsStore.Save("Slate", new SlateSettings { Paused = true });
            _ = ModuleCatalog.TryGet("Slate", out ModuleInfo? slate).Should().BeTrue();

            _ = ModuleStatusLine.For(slate!, true, null, DesktopFeatures.All).Should().Be(new ModuleStatus("Paused", false));
        }
    }
}
