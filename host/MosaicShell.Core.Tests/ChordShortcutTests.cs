using FluentAssertions;
using MosaicShell.Core.Capabilities.BuiltIn;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    /// <summary>The shortcut an action can have, and the notice it leaves.</summary>
    public sealed class ChordShortcutTests : IDisposable
    {
        private const string Files = "cap:Chord:open:1:Files";
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicChord_" + Guid.NewGuid().ToString("N"));
        private readonly FakeRunningApps _running = new();
        private readonly HostServices _services;
        private readonly RecordingHostUiBridge _hostUi = new();
        private readonly List<string> _launched = [];
        private bool _opens = true;

        public ChordShortcutTests()
        {
            _services = HostServicesFakes.Create(runningApps: _running);
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        private FakeHotkeyService Hotkeys => (FakeHotkeyService)_services.Hotkeys;

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        private ChordCapability Chord(string notice = ChordNotices.Bottom)
        {
            Save(notice);
            BridgeUi ui = new(new CaptureFlyouts([]), _hostUi);
            return new ChordCapability(TestCapabilityContext.Create(_services, ui, ModuleIds.Chord), target =>
            {
                _launched.Add(target);
                return _opens;
            });
        }

        private static void Save(string notice)
        {
            ModuleSettingsStore.Save(ModuleIds.Chord, new ChordSettings
            {
                Version = 1,
                Notice = notice,
                Actions = [new() { Name = "Browser", Target = "browser" }, new() { Name = "Files", Target = "files", Shortcut = "Ctrl+Alt+F" }],
            });
        }

        [Fact]
        public async Task An_actions_shortcut_opens_it_without_Chord_and_says_so()
        {
            ChordCapability chord = Chord();
            await chord.ArmAsync();

            _ = Hotkeys.TryInvoke(Files).Should().BeTrue();
            _ = Hotkeys.TryInvoke("cap:Chord:open:0:Browser").Should().BeFalse("it has no shortcut");

            _ = _launched.Should().Equal("files");
            _ = _hostUi.OpenCount.Should().Be(0);
            _ = _hostUi.Notices.Should().Equal(new LaunchNotice("Files", "files", ChordNotices.Bottom, true));

            await chord.DisarmAsync();
            _ = Hotkeys.TryInvoke(Files).Should().BeFalse();
        }

        [Fact]
        public async Task An_actions_shortcut_shows_the_window_of_an_app_that_is_open()
        {
            _ = _running.Open.Add("files");
            ChordCapability chord = Chord();
            await chord.ArmAsync();

            _ = Hotkeys.TryInvoke(Files);

            _ = _running.Shown.Should().Equal("files");
            _ = _launched.Should().BeEmpty();
            _ = _hostUi.Notices.Should().ContainSingle().Which.Opened.Should().BeTrue();
            await chord.DisarmAsync();
        }

        [Fact]
        public async Task The_notice_can_be_off_but_a_failure_is_always_said()
        {
            ChordCapability chord = Chord();
            await chord.ArmAsync();
            Save(ChordNotices.None);

            _ = Hotkeys.TryInvoke(Files);
            _ = _hostUi.Notices.Should().BeEmpty("the choice counts without arming again");

            _opens = false;
            _ = Hotkeys.TryInvoke(Files);
            _ = _hostUi.Notices.Should().ContainSingle().Which.Opened.Should().BeFalse();
            await chord.DisarmAsync();
        }

        [Fact]
        public async Task A_taken_shortcut_is_reported()
        {
            ChordCapability chord = Chord();
            Hotkeys.FailRegistrations = true;

            await chord.ArmAsync();

            _ = chord.HotkeyError.Should().NotBeNullOrEmpty();
            await chord.DisarmAsync();
        }
    }
}
