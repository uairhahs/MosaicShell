using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    public sealed class OverlayBehaviorTests : IDisposable
    {
        private readonly string _root;

        public OverlayBehaviorTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "MosaicOverlayBehavior_" + Guid.NewGuid().ToString("N"));
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        [Fact]
        public void Inlay_enter_resolves_catalog_labels_and_freeform_targets()
        {
            _ = LaunchTargetCatalog.TryResolveLabel("Notepad  (notepad)", LaunchTargetCatalog.Build(windows: true, []), out string? target, out string? display)
                .Should().BeTrue();
            _ = target.Should().Be("notepad");
            _ = display.Should().Be("Notepad");

            _ = LaunchTargetCatalog.TryResolveLabel("ms-settings:", out string? settingsTarget, out _)
                .Should().BeTrue();
            _ = settingsTarget.Should().Be("ms-settings:");
        }

        [Fact]
        public void CloseOnEscape_honors_capability_settings()
        {
            ModuleSettingsStore.Save("Mixdeck", new MixdeckSettings { CloseOnEscape = false });
            ModuleSettingsStore.Save("Inlay", new InlaySettings { CloseOnEscape = false });
            ModuleSettingsStore.Save("Substrate", new SubstrateSettings { CloseOnEscape = false });
            _ = ModuleOverlaySettings.CloseOnEscape("Mixdeck").Should().BeFalse();
            _ = ModuleOverlaySettings.CloseOnEscape("Inlay").Should().BeFalse();
            _ = ModuleOverlaySettings.CloseOnEscape("Substrate").Should().BeFalse();
            _ = ModuleOverlaySettings.CloseOnEscape("Chord").Should().BeTrue();
        }

        [Theory]
        [InlineData(true, true, "Esc or click to dismiss")]
        [InlineData(true, false, "Click to dismiss")]
        [InlineData(false, true, "Click to dismiss")]
        public void The_dismiss_button_names_Esc_only_when_Esc_works(bool closeOnEscape, bool hasFocus, string expected)
        {
            ModuleSettingsStore.Save("Mixdeck", new MixdeckSettings { CloseOnEscape = closeOnEscape });
            _ = ModuleOverlaySettings.DismissPrompt("Mixdeck", hasFocus).Should().Be(expected);
        }
    }
}
