using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Host.Capabilities;

namespace MosaicShell.Host.Tiles
{
    /// <summary>
    /// How an overlay's window goes away: the <see cref="DismissPill"/> under it, and using another window, unless
    /// it is pinned. The button is out of the way while the pointer is on the overlay, and its Esc key is dimmed while the
    /// overlay is without the focus, because the key does not reach it then. A pinned overlay has only its pin.
    /// </summary>
    internal sealed class OverlayDismissal
    {
        private readonly Window _overlay;
        private readonly string _moduleId;
        private readonly Func<bool> _isInUse;
        private readonly PinPill? _pin;
        private readonly PillLink? _pinLink;
        private readonly DismissPill _dismiss = new();
        private readonly PillLink _dismissLink;

        /// <summary>
        /// Runs while the overlay is without the focus it had. Not at once: a shortcut or a drag can take the focus for a
        /// moment, and what the person went to may still be opening.
        /// </summary>
        private readonly DispatcherTimer _away = new() { Interval = TimeSpan.FromMilliseconds(150) };
        private bool _settled;
        private bool _hadFocus;

        /// <param name="overlay">The window to close.</param>
        /// <param name="moduleId">The module it belongs to, whose settings say whether it can be pinned.</param>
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
                _pinLink = new PillLink(_pin, "Pin");
            }

            _dismiss.Clicked += overlay.Close;
            _dismissLink = new PillLink(_dismiss, TesseraFlyoutDismissSpec.Label);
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
                if (e.Property == TopLevel.ClientSizeProperty || e.Property == WindowBase.IsActiveProperty || e.Property == Visual.IsVisibleProperty
                    || e.Property == InputElement.IsPointerOverProperty)
                {
                    Follow();
                }
            };
            overlay.Closed += (_, _) =>
            {
                _settled = false;
                _away.Stop();
                _dismissLink.Close();
                _pinLink?.Close();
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
            if (!_isInUse() && !_dismiss.IsHovered && _pin?.IsHovered != true)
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
                _dismissLink.Hide();
                _pinLink?.Hide();
                return;
            }

            _pin?.ShowPinned(pinned);
            _dismiss.ShowEsc(ModuleOverlaySettings.CloseOnEscape(_moduleId), _overlay.IsActive);
            PixelSize size = PixelSize.FromSize(_overlay.ClientSize, _overlay.RenderScaling);
            TesseraFlyoutDismissSpec.PanelBounds at = new(_overlay.Position.X, _overlay.Position.Y, size.Width, size.Height);
            bool shown = !_overlay.IsPointerOver;
            // The pin has the corner and its own window, so it stays put when the button beside it goes.
            _pinLink?.ShowUnder(at, _overlay, shown: shown);
            if (pinned)
            {
                _dismissLink.Hide();
            }
            else
            {
                _dismissLink.ShowUnder(at, _overlay, shown: shown, inset: _pin is null ? 0 : _pin.Width + TesseraFlyoutDismissSpec.GapDip);
            }
        }
    }
}
