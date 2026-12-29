using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Host.Capabilities;

namespace MosaicShell.Host.Tiles
{
    /// <summary>
    /// Keeps a <see cref="FlyoutDismissLink"/> under an overlay's window while it is open. It says that Esc closes the
    /// overlay only while the overlay has the focus, because only then does the key reach it.
    /// </summary>
    internal sealed class OverlayDismissLink
    {
        private readonly Window _overlay;
        private readonly string _moduleId;
        private readonly FlyoutDismissLink _link = new();
        private bool _settled;

        public OverlayDismissLink(Window overlay, string moduleId)
        {
            (_overlay, _moduleId) = (overlay, moduleId);
            _link.Pill.Clicked += overlay.Close;
            // A second window that shows before the overlay has the focus keeps KWin from giving it. The overlay may not
            // get it at all, so the wait ends.
            overlay.Activated += (_, _) => Settle();
            overlay.Opened += (_, _) => DispatcherTimer.RunOnce(Settle, TimeSpan.FromMilliseconds(500));
            overlay.PositionChanged += (_, _) => Follow();
            overlay.PropertyChanged += (_, e) =>
            {
                if (e.Property == TopLevel.ClientSizeProperty || e.Property == WindowBase.IsActiveProperty || e.Property == Visual.IsVisibleProperty)
                {
                    Follow();
                }
            };
            overlay.Closed += (_, _) =>
            {
                _settled = false;
                _link.Close();
            };
        }

        private void Settle()
        {
            if (_overlay.IsVisible)
            {
                _settled = true;
                Follow();
            }
        }

        /// <summary>Puts it where the overlay is now, with what closes the overlay now.</summary>
        public void Follow()
        {
            if (!_settled)
            {
                return;
            }

            if (!_overlay.IsVisible)
            {
                _link.Hide();
                return;
            }

            _link.Pill.Label = ModuleOverlaySettings.DismissPrompt(_moduleId, _overlay.IsActive);
            PixelSize size = PixelSize.FromSize(_overlay.ClientSize, _overlay.RenderScaling);
            _link.ShowUnder(new TesseraFlyoutDismissSpec.PanelBounds(_overlay.Position.X, _overlay.Position.Y, size.Width, size.Height), _overlay);
        }
    }
}
