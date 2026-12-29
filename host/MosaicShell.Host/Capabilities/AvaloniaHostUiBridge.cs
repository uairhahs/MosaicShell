using Avalonia.Threading;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Host.Theming;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>Avalonia implementation of overlay / config / flyout preview host actions.</summary>
    public sealed class AvaloniaHostUiBridge(
        Func<TileRuntime> getRuntime,
        Func<AvaloniaTileSurfaceHost> getTileHost,
        IFlyoutPresenter flyouts,
        HostServices services,
        Action<string> openModuleConfig) : IHostUiBridge
    {
        private LaunchNoticeWindow? _notice;

        public Task OpenOverlayAsync(string moduleId)
        {
            return Dispatcher.UIThread.InvokeAsync(() =>
            {
                TileRuntime runtime = getRuntime();
                AvaloniaTileSurfaceHost tileHost = getTileHost();
                if (tileHost.IsCovering(moduleId))
                {
                    _ = runtime.Stop(moduleId);
                }
                else if (runtime.IsRunning(moduleId))
                {
                    tileHost.Focus(moduleId);
                    DiagnosticLog.Append("hotkeys.log", $"{moduleId} overlay focused");
                }
                else
                {
                    ModuleLaunchResult started = runtime.Start(moduleId);
                    DiagnosticLog.Append(
                        "hotkeys.log",
                        $"{moduleId} overlay start -> {started.Started} {started.Blocker} {started.Message}");
                }
            }).GetTask();
        }

        public void CloseOverlay(string moduleId)
        {
            Dispatcher.UIThread.Post(() => getTileHost().Close(moduleId));
        }

        public void FocusOverlay(string moduleId)
        {
            Dispatcher.UIThread.Post(() => getTileHost().Focus(moduleId));
        }

        public void OpenModuleConfig(string moduleId)
        {
            Dispatcher.UIThread.Post(() => openModuleConfig(moduleId));
        }

        public void RefreshOverlay(string moduleId)
        {
            Dispatcher.UIThread.Post(() => getTileHost().Refresh(moduleId));
        }

        public void PreviewFlyout(FlyoutRequest request)
        {
            Dispatcher.UIThread.Post(() => flyouts.Show(request));
        }

        public void ShowLaunchNotice(LaunchNotice notice)
        {
            Dispatcher.UIThread.Post(() =>
            {
                _notice?.Close();
                LaunchNoticeWindow window = new(notice, services.AppIcons, services.Accent, ReducedMotion.IsOn);
                window.Closed += (_, _) => _notice = _notice == window ? null : _notice;
                _notice = window;
                window.Appear();
            });
        }
    }
}
