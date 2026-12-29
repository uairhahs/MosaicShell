using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>
    /// A dark pill on the desktop (<see cref="TesseraFlyoutDismissSpec"/>). It acts on release inside itself, so sliding
    /// off cancels a press, and a lost pointer capture cancels too.
    /// </summary>
    internal abstract class PillButton : Border
    {
        private bool _pressed;
        private double _scale;

        /// <summary>Released inside it.</summary>
        public event Action? Clicked;

        /// <summary>The pointer arrived or left.</summary>
        public event Action? HoverChanged;

        public bool IsHovered { get; private set; }

        protected PillButton()
        {
            Cursor = new Cursor(StandardCursorType.Hand);
            SyncFill();
            PointerEntered += (_, _) => SetHovered(true);
            PointerExited += (_, _) => SetHovered(false);
            PointerPressed += OnPressed;
            PointerReleased += OnReleased;
            PointerCaptureLost += (_, _) => { _pressed = false; SyncFill(); };
        }

        /// <summary>What a screen reader calls it.</summary>
        protected void Call(string? name)
        {
            AutomationProperties.SetName(this, name);
        }

        /// <summary>Sizes it for the flyout scale; a no-op when the scale is unchanged.</summary>
        public void ApplyScale(double scale)
        {
            if (Math.Abs(scale - _scale) >= 0.001)
            {
                _scale = scale;
                Height = TesseraFlyoutDismissSpec.HeightDip * scale;
                CornerRadius = new CornerRadius(Height / 2);
                Resize(scale);
            }
        }

        /// <summary>Sizes what is in it.</summary>
        protected virtual void Resize(double scale)
        {
        }

        private void SetHovered(bool hovered)
        {
            if (IsHovered == hovered)
            {
                return;
            }

            IsHovered = hovered;
            SyncFill();
            HoverChanged?.Invoke();
        }

        private void OnPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }

            e.Handled = true;

            _pressed = true;
            e.Pointer.Capture(this);
            SyncFill();
        }

        private void OnReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (!_pressed)
            {
                return;
            }

            _pressed = false;
            e.Pointer.Capture(null);
            e.Handled = true;
            SyncFill();
            Point at = e.GetPosition(this);
            if (at.X >= 0 && at.Y >= 0 && at.X <= Bounds.Width && at.Y <= Bounds.Height)
            {
                Clicked?.Invoke();
            }
        }

        private void SyncFill()
        {
            byte alpha = _pressed
                ? TesseraFlyoutDismissSpec.PillPressedAlpha
                : IsHovered ? TesseraFlyoutDismissSpec.PillHoverAlpha : TesseraFlyoutDismissSpec.PillAlpha;
            Background = new SolidColorBrush(Color.FromArgb(alpha, 0x11, 0x11, 0x1B));
        }
    }
}
