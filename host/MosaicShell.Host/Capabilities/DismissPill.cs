using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>
    /// The button that sends a flyout or an overlay away (<see cref="TesseraFlyoutDismissSpec"/>). It acts on release
    /// inside itself, so sliding off cancels a press, and a lost pointer capture cancels too.
    /// </summary>
    internal sealed class DismissPill : Border
    {
        private readonly TextBlock _text;
        private bool _pressed;
        private double _scale;

        /// <summary>Released inside it.</summary>
        public event Action? Clicked;

        /// <summary>The pointer arrived or left.</summary>
        public event Action? HoverChanged;

        public bool IsHovered { get; private set; }

        public DismissPill()
        {
            _text = new TextBlock
            {
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI, Cantarell, Noto Sans, sans-serif"),
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false,
            };
            Child = _text;
            Cursor = new Cursor(StandardCursorType.Hand);
            Label = TesseraFlyoutDismissSpec.Label;
            ApplyScale(1);
            SyncFill();

            PointerEntered += (_, _) => SetHovered(true);
            PointerExited += (_, _) => SetHovered(false);
            PointerPressed += OnPressed;
            PointerReleased += OnReleased;
            PointerCaptureLost += (_, _) => { _pressed = false; SyncFill(); };
        }

        /// <summary>Its text, and its accessible name.</summary>
        public string? Label
        {
            get => _text.Text;
            set
            {
                _text.Text = value;
                AutomationProperties.SetName(this, value);
            }
        }

        /// <summary>Sizes it and its text for the flyout scale; a no-op when the scale is unchanged.</summary>
        public void ApplyScale(double scale)
        {
            if (Math.Abs(scale - _scale) < 0.001)
            {
                return;
            }

            _scale = scale;
            Height = TesseraFlyoutDismissSpec.HeightDip * scale;
            Padding = new Thickness(TesseraFlyoutDismissSpec.PaddingXDip * scale, 0);
            CornerRadius = new CornerRadius(Height / 2);
            _text.FontSize = TesseraFlyoutDismissSpec.FontSizeDip * scale;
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
