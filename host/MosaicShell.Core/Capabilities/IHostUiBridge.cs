using MosaicShell.Core.Modules.Chord;

namespace MosaicShell.Core.Capabilities
{
    /// <summary>
    /// Host shell actions (overlays, module config, flyout preview), implemented by Avalonia Host, mocked in tests.
    /// Module-specific preview content is built by the caller into a <see cref="FlyoutRequest"/>.
    /// </summary>
    public interface IHostUiBridge
    {
        /// <summary>Opens it, or brings it to the front.</summary>
        Task OpenOverlayAsync(string moduleId);

        /// <summary>Opens it, or closes it when it is open: what its shortcut does.</summary>
        Task ToggleOverlayAsync(string moduleId);
        void CloseOverlay(string moduleId);
        bool IsOverlayOpen(string moduleId);

        /// <summary>Whether the Hub is the window in use.</summary>
        bool IsHubActive { get; }
        void FocusOverlay(string moduleId);
        void OpenModuleConfig(string moduleId);
        void RefreshOverlay(string moduleId);

        /// <summary>Whether to make its overlay before it is asked for, so that it opens at once.</summary>
        void KeepOverlayReady(string moduleId, bool ready);
        void PreviewFlyout(FlyoutRequest request);

        /// <summary>Says for a moment what a shortcut opened.</summary>
        void ShowLaunchNotice(LaunchNotice notice);
    }

    /// <summary>No-op bridge for design-time / tests that do not exercise host chrome.</summary>
    public sealed class NullHostUiBridge : IHostUiBridge
    {
        public static NullHostUiBridge Instance { get; } = new();

        public Task OpenOverlayAsync(string moduleId)
        {
            return Task.CompletedTask;
        }

        public Task ToggleOverlayAsync(string moduleId)
        {
            return Task.CompletedTask;
        }

        public void CloseOverlay(string moduleId) { }
        public bool IsHubActive => false;

        public bool IsOverlayOpen(string moduleId)
        {
            return false;
        }

        public void FocusOverlay(string moduleId) { }
        public void OpenModuleConfig(string moduleId) { }
        public void RefreshOverlay(string moduleId) { }
        public void KeepOverlayReady(string moduleId, bool ready) { }
        public void PreviewFlyout(FlyoutRequest request) { }
        public void ShowLaunchNotice(LaunchNotice notice) { }
    }
}
