using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Host.Capabilities;

namespace MosaicShell.Host.Tiles
{
    /// <summary>
    /// How an overlay's window goes away: the <see cref="FlyoutDismissLink"/> under it, and using another window, unless
    /// it is pinned. The button names Esc only while the overlay has the focus, because only then does the key reach it.
    /// </summary>
    internal sealed class OverlayDismissal
    {
        private readonly Window _overlay;
        private readonly string _moduleId;
        private readonly Func<bool> _isInUse;
        private readonly PinPill? _pin;
        private readonly FlyoutDismissLink _link;

        /// <summary>
        /// Runs while the overlay is without the focus it had. Not at once: a shortcut or a drag can take the focus for a
        /// moment, and what the person went to may still be opening.
        /// </summary>
        private readonly DispatcherTimer _away = new() { Interval = TimeSpan.FromMilliseconds(150) };
        private bool _settled;
        private bool _hadFocus;

        /// <param name="isInUse">Whether the person is still busy with the overlay, although another window has the focus.</param>
        public OverlayDismissal(Window overlay, string moduleId, Func<bool> isInUse)
        {
            (_overlay, _moduleId, _isInUse) = (overlay, moduleId, isInUse);
            if (ModuleOverlaySettings.CanPin(moduleId))
            {
                _pin = new PinPill();
                _pin.Clicked += () =>
                {
                    ModuleOverlaySettings.TogglePin(moduleId);
                    // The click took the focus, and Esc with it.
                    overlay.Activate();
                };
            }

            _link = new FlyoutDismissLink(_pin);
            _link.Pill.Clicked += overlay.Close;
            _away.Tick += (_, _) => CloseIfLeft();
            // A second window that shows before the overlay has the focus keeps KWin from giving it. The overlay may not
            // get it at all, so the wait ends.
            overlay.Activated += (_, _) =>
            {
                _hadFocus = true;
                Settle();
            };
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
                _away.Stop();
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

        private void CloseIfLeft()
        {
            if (!_isInUse() && !_link.Pill.IsHovered && _pin?.IsHovered != true)
            {
                _overlay.Close();
            }
        }

        /// <summary>Puts the button where the overlay is now, with what closes the overlay now.</summary>
        public void Follow()
        {
            if (!_settled)
            {
                return;
            }

            bool pinned = ModuleOverlaySettings.IsPinned(_moduleId);
            _away.IsEnabled = _overlay.IsVisible && _hadFocus && !_overlay.IsActive && !pinned;
            if (!_overlay.IsVisible)
            {
                _link.Hide();
                return;
            }

            _pin?.ShowPinned(pinned);
            _link.Pill.ShowEsc(_overlay.IsActive && ModuleOverlaySettings.CloseOnEscape(_moduleId));
            PixelSize size = PixelSize.FromSize(_overlay.ClientSize, _overlay.RenderScaling);
            _link.ShowUnder(new TesseraFlyoutDismissSpec.PanelBounds(_overlay.Position.X, _overlay.Position.Y, size.Width, size.Height), _overlay);
        }
    }
}
