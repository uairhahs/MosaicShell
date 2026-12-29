using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>
    /// A fine line to set a level on, from 0 to 1. Only the user's own changes reach <see cref="Moved"/>, and while they
    /// drag, nothing else moves the handle.
    /// </summary>
    internal sealed class LevelLine : RangeBase
    {
        private const double Step = 0.05;
        private readonly double _thickness;
        private readonly Size _handle;
        private bool _dragging;
        private IBrush _fill = Brushes.White;
        private IBrush _knob = Brushes.White;

        /// <param name="orientation">The way the level grows: to the right, or upwards.</param>
        /// <param name="thickness">Of the line.</param>
        /// <param name="handle">Its size along the line, then across it.</param>
        public LevelLine(Orientation orientation, double thickness, Size handle)
        {
            (Orientation, _thickness, _handle) = (orientation, thickness, handle);
            (Minimum, Maximum, SmallChange, LargeChange) = (0, 1, Step, 2 * Step);
            Focusable = true;
            Cursor = new Cursor(StandardCursorType.Hand);
        }

        public Orientation Orientation { get; }

        public IBrush Rest { get; init; } = Brushes.Transparent;

        /// <summary>Ends straight instead of round, for a line inside something that rounds it.</summary>
        public bool IsSquare { get; init; }

        public event Action<double>? Moved;

        public void Show(double level, IBrush fill, IBrush knob)
        {
            (_fill, _knob) = (fill, knob);
            if (!_dragging)
            {
                Value = level;
            }

            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            // Without a fill only the line itself could be grabbed.
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            bool upright = Orientation == Orientation.Vertical;
            (double length, double across) = upright ? (Bounds.Height, Bounds.Width) : (Bounds.Width, Bounds.Height);
            double half = _handle.Width / 2, run = length - _handle.Width, at = half + (run * Value);

            void Bar(IBrush brush, double from, double to, double width)
            {
                double side = (across - width) / 2;
                Rect bar = upright ? new(side, length - to, width, to - from) : new(from, side, to - from, width);
                double corner = IsSquare ? 0 : Math.Min(width, to - from) / 2;
                context.DrawRectangle(brush, null, bar, corner, corner);
            }

            Bar(Rest, half, length - half, _thickness);
            Bar(_fill, half, at, _thickness);
            Bar(_knob, at - half, at + half, _handle.Height);
            if (IsFocused && _byKeyboard)
            {
                context.DrawRectangle(null, new Pen(_knob, 1.5), new Rect(Bounds.Size).Deflate(1), 5, 5);
            }
        }

        private bool _byKeyboard;

        protected override void OnGotFocus(FocusChangedEventArgs e)
        {
            base.OnGotFocus(e);
            _byKeyboard = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;
            InvalidateVisual();
        }

        protected override void OnLostFocus(FocusChangedEventArgs e)
        {
            base.OnLostFocus(e);
            InvalidateVisual();
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                _dragging = true;
                e.Pointer.Capture(this);
                Follow(e.GetPosition(this));
                // Otherwise the press would move the window.
                e.Handled = true;
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (_dragging)
            {
                Follow(e.GetPosition(this));
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            _dragging = false;
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            _dragging = false;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            double? level = e.Key switch
            {
                Key.Up or Key.Right => Value + SmallChange,
                Key.Down or Key.Left => Value - SmallChange,
                Key.PageUp => Value + LargeChange,
                Key.PageDown => Value - LargeChange,
                Key.Home => 0,
                Key.End => 1,
                _ => null,
            };
            if (level is { } chosen)
            {
                Choose(chosen);
                e.Handled = true;
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new Peer(this);
        }

        private void Follow(Point pointer)
        {
            double half = _handle.Width / 2;
            Choose(Orientation == Orientation.Vertical
                ? (Bounds.Height - half - pointer.Y) / (Bounds.Height - _handle.Width)
                : (pointer.X - half) / (Bounds.Width - _handle.Width));
        }

        private void Choose(double level)
        {
            Value = Math.Clamp(level, 0, 1);
            InvalidateVisual();
            Moved?.Invoke(Value);
        }

        private sealed class Peer(LevelLine owner) : RangeBaseAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore()
            {
                return AutomationControlType.Slider;
            }
        }
    }
}
