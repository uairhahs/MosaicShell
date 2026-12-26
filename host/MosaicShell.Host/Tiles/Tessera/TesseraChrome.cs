using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Tessera
{
    [Flags]
    internal enum TesseraShellOptions
    {
        None = 0,
        Tinted = 1 << 0,
        Solid = 1 << 1,
        InsetMargin = 1 << 2,
    }

    /// <summary>Shared high-fidelity chrome pieces for Tessera style layouts.</summary>
    internal static class TesseraChrome
    {
        // Catppuccin Mocha crust #11111b, translucent (ClipToBounds off on stroke shell so outline reaches corners)
        public static IBrush DarkSolid => new SolidColorBrush(TesseraPalette.PrimarySolid);
        public static IBrush TileFace => new SolidColorBrush(Color.FromArgb(
            (byte)Math.Clamp(TesseraPalette.ShellAlpha + 10, 100, 230), 0x11, 0x11, 0x1b));
        public static IBrush TileFaceHi => new SolidColorBrush(Color.FromArgb(
            (byte)Math.Clamp(TesseraPalette.ShellAlpha + 25, 120, 240), 0x18, 0x18, 0x25));

        /// <summary>Unified shell entry, glass, tinted glass, solid pill, or inset-margin wrapper.</summary>
        internal static Control Shell(
            Control child,
            double radius,
            TesseraShellOptions options = TesseraShellOptions.None,
            IBrush? background = null,
            Thickness? pad = null,
            double? w = null,
            double? h = null,
            double? maxWidth = null)
        {
            Control result;
            if (options.HasFlag(TesseraShellOptions.Solid))
            {
                result = new Border
                {
                    Width = w ?? double.NaN,
                    Height = h ?? double.NaN,
                    MinWidth = w ?? double.NaN,
                    MaxWidth = w ?? double.NaN,
                    MinHeight = h ?? double.NaN,
                    MaxHeight = h ?? double.NaN,
                    Background = background ?? DarkSolid,
                    CornerRadius = new CornerRadius(radius),
                    ClipToBounds = true,
                    Padding = pad ?? new Thickness(0),
                    Child = child
                };
            }
            else
            {
                Color tint = options.HasFlag(TesseraShellOptions.Tinted)
                    ? background is SolidColorBrush scb ? scb.Color : TesseraPalette.Primary
                    : background is SolidColorBrush primary ? primary.Color : TesseraPalette.Primary;
                result = TesseraGlassPanel.Wrap(
                    child,
                    radius,
                    pad,
                    w,
                    h,
                    maxWidth: maxWidth,
                    tint: tint);
            }

            return !options.HasFlag(TesseraShellOptions.InsetMargin)
                ? result
                : new Border
                {
                    Background = Brushes.Transparent,
                    Margin = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = result
                };
        }

        /// <summary>Skia glass shell (frost, tint and edge).</summary>
        public static Control Glass(Control child, double radius, Thickness? pad = null, double? w = null, double? h = null)
        {
            return Shell(child, radius, TesseraShellOptions.None, pad: pad, w: w, h: h);
        }

        /// <summary>Opaque style pill (Pixel columns), no frost wash.</summary>
        public static Border SolidPill(
            Control child,
            IBrush fill,
            double radius,
            double w,
            double? h = null,
            Thickness? pad = null)
        {
            return (Border)Shell(child, radius, TesseraShellOptions.Solid, fill, pad, w, h);
        }

        public static Control GlassTinted(
            Control child,
            double radius,
            IBrush background,
            Thickness? pad = null,
            double? w = null)
        {
            return Shell(child, radius, TesseraShellOptions.Tinted, background, pad, w);
        }

        /// <summary>A media position or length as m:ss, or h:mm:ss from an hour on.</summary>
        public static string FormatTime(double seconds)
        {
            if (seconds <= 0 || double.IsNaN(seconds))
            {
                return "0:00";
            }

            TimeSpan t = TimeSpan.FromSeconds(seconds);
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
        }

        public const double MonoSize = 14;

        public static FontFamily MonoFont { get; } = new("Cascadia Mono, Consolas, Hack, Noto Sans Mono, DejaVu Sans Mono, Liberation Mono, Ubuntu Mono, Adwaita Mono, monospace");

        /// <summary>Fixed-width text in the one size PlainText uses.</summary>
        public static TextBlock Mono(string text, FontWeight weight = FontWeight.Normal, bool muted = false)
        {
            TextBlock block = Label(text, MonoSize, weight, muted);
            block.FontFamily = MonoFont;
            return block;
        }

        public static TextBlock Label(string text, double size, FontWeight weight = FontWeight.Normal, bool muted = false)
        {
            return new()
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
                Foreground = muted ? TesseraPalette.FontMutedBrush : TesseraPalette.FontBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
        }

        /// <summary>
        /// Makes <paramref name="border"/> a flyout button (<see cref="TesseraPressSpec"/>): hover and pressed fills, a sink
        /// toward the press point, and <paramref name="act"/> on a release inside it. Sliding off before release cancels,
        /// and so does losing the pointer. Under reduced motion the fill still changes and nothing moves.
        /// </summary>
        public static void WirePress(Border border, IBrush normal, IBrush hover, Action act)
        {
            IBrush shownHover = VisibleHover(normal, hover);
            IBrush pressedFill = PressedFill(normal, shownHover);
            ScaleTransform sink = new(1, 1);
            DoubleTransition sinkX = new() { Property = ScaleTransform.ScaleXProperty, Easing = new CubicEaseOut() };
            DoubleTransition sinkY = new() { Property = ScaleTransform.ScaleYProperty, Easing = new CubicEaseOut() };
            if (ReducedMotionPolicy.PressSinks(Theming.ReducedMotion.IsOn))
            {
                sink.Transitions = [sinkX, sinkY];
                border.RenderTransform = sink;
            }

            bool pressed = false;
            bool over = false;
            void Sync(bool inside)
            {
                bool down = pressed && inside;
                border.Background = down ? pressedFill : over ? shownHover : normal;
                double s = down ? TesseraPressSpec.SinkScale(border.Bounds.Width, border.Bounds.Height) : 1;
                TimeSpan length = TimeSpan.FromMilliseconds(down ? TesseraPressSpec.SinkMs : TesseraPressSpec.RecoverMs);
                sinkX.Duration = length;
                sinkY.Duration = length;
                sink.ScaleX = s;
                sink.ScaleY = s;
            }

            bool Inside(PointerEventArgs e)
            {
                Point p = e.GetPosition(border);
                return TesseraPressSpec.ReleasedInside(p.X, p.Y, border.Bounds.Width, border.Bounds.Height);
            }

            border.Background = normal;
            border.PointerEntered += (_, _) => { over = true; Sync(inside: true); };
            border.PointerExited += (_, _) => { over = false; Sync(inside: false); };
            border.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                if (!e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
                {
                    return;
                }

                Point p = e.GetPosition(border);
                (double ax, double ay) = TesseraPressSpec.Anchor(p.X, p.Y, border.Bounds.Width, border.Bounds.Height);
                border.RenderTransformOrigin = new RelativePoint(ax, ay, RelativeUnit.Relative);
                pressed = true;
                e.Pointer.Capture(border);
                Sync(inside: true);
            };
            border.PointerMoved += (_, e) =>
            {
                if (pressed)
                {
                    Sync(Inside(e));
                }
            };
            border.PointerReleased += (_, e) =>
            {
                if (!pressed)
                {
                    return;
                }

                e.Handled = true;
                bool acts = Inside(e);
                pressed = false;
                over = acts;
                e.Pointer.Capture(null);
                Sync(inside: acts);
                if (acts)
                {
                    act();
                }
            };
            border.PointerCaptureLost += (_, _) =>
            {
                if (pressed)
                {
                    pressed = false;
                    Sync(inside: false);
                }
            };
        }

        private static IBrush VisibleHover(IBrush normal, IBrush hover)
        {
            return normal is ISolidColorBrush n && hover is ISolidColorBrush h
                ? new SolidColorBrush(Color.FromUInt32(TesseraPressSpec.VisibleHover(Argb(n), Argb(h))))
                : hover;
        }

        private static IBrush PressedFill(IBrush normal, IBrush hover)
        {
            return normal is ISolidColorBrush n && hover is ISolidColorBrush h
                ? new SolidColorBrush(Color.FromUInt32(TesseraPressSpec.PressedFill(Argb(n), Argb(h))))
                : hover;
        }

        /// <summary>A brush's colour with its brush opacity folded into alpha.</summary>
        private static uint Argb(ISolidColorBrush brush)
        {
            Color c = brush.Color;
            byte a = (byte)Math.Round(c.A * Math.Clamp(brush.Opacity, 0, 1));
            return Color.FromArgb(a, c.R, c.G, c.B).ToUInt32();
        }

        /// <summary>Transport glyph with hover, circular for icons, rounded rect for play/pause.</summary>
        public static Border IconButton(Control child, Action act, double size, bool circularHighlight = true)
        {
            double corner = circularHighlight ? size / 2 : Math.Min(10, size * 0.36);
            Border b = new()
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(corner),
                ClipToBounds = true,
                Background = Brushes.Transparent,
                Child = child
            };
            WirePress(b, Brushes.Transparent, TileFaceHi, act);
            return b;
        }
    }

    /// <summary>The volume as a ring around the playing track's cover, with the level in the middle.</summary>
    public sealed partial class TesseraRingVolume : Panel
    {
        public static readonly StyledProperty<double> ValueProperty =
            AvaloniaProperty.Register<TesseraRingVolume, double>(nameof(Value), 0.5);

        private const double Stroke = 10;
        private const double CoverGap = 7;

        private readonly double _size;
        private readonly Avalonia.Controls.Shapes.Ellipse _dim = new() { Fill = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), IsHitTestVisible = false };
        private readonly Arc _halo = new() { IsHitTestVisible = false, StartAngle = -90, StrokeThickness = Stroke + 8 };
        private readonly Arc _back = new() { IsHitTestVisible = false, StartAngle = -90, SweepAngle = 360, StrokeThickness = Stroke, Stroke = TesseraPalette.TrackBackBrush };
        private readonly Arc _fill = new() { IsHitTestVisible = false, StartAngle = -90, StrokeThickness = Stroke };
        private bool _dragging;
        private bool _suppress;
        private DateTime _userUntil = DateTime.MinValue;

        public TesseraRingVolume(double size)
        {
            _size = size;
            Width = size;
            Height = size;
            Background = Brushes.Transparent;
            double cover = size - ((Stroke + CoverGap) * 2);
            Cover = new Border
            {
                Name = "TesseraMediaArt",
                Width = cover,
                Height = cover,
                CornerRadius = new CornerRadius(cover / 2),
                ClipToBounds = true,
                Background = TesseraChrome.TileFace,
                IsHitTestVisible = false,
            };
            Color accent = TesseraPalette.Accent;
            _fill.Stroke = new ConicGradientBrush
            {
                Angle = 0,
                GradientStops =
                [
                    new GradientStop(accent, 0),
                    new GradientStop(TesseraPalette.LightenAccent(0.45), 0.92),
                    new GradientStop(accent, 1),
                ],
            };
            _halo.Stroke = new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B));
            Children.AddRange([Cover, _dim, _halo, _back, _fill, PercentLabel]);
            PointerPressed += (_, e) => { _dragging = true; Mark(); e.Pointer.Capture(this); Apply(e.GetPosition(this)); e.Handled = true; };
            PointerMoved += (_, e) => { if (!_dragging) { return; } Mark(); Apply(e.GetPosition(this)); e.Handled = true; };
            PointerReleased += (_, e) => { _dragging = false; Mark(); e.Pointer.Capture(null); };
            PointerCaptureLost += (_, _) =>
            {
                if (!_dragging)
                {
                    return;
                }

                _dragging = false;
                InvalidateArrange();
            };
            PointerWheelChanged += (_, e) =>
            {
                Mark();
                Value = VolumePercent.Step(Value, e.Delta.Y > 0 ? 2 : -2);
                InvalidateArrange();
                e.Handled = true;
            };
            SyncLabel();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(_size, _size);
        }

        public double Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, Math.Clamp(value, 0, 1));
        }

        /// <summary>The playing track's cover; empty when nothing plays.</summary>
        public Border Cover { get; }

        /// <summary>
        /// Fancy phase-2 entrance: scales the fill arc so it sweeps up from nothing to the live
        /// level. 1 = the ring's own Value owns the arc (rest pose).
        /// </summary>
        [GeneratedStyledProperty(DefaultValue = 1d)]
        public partial double SweepFactor { get; set; }

        public event EventHandler<double>? ValueChanged;
        public bool IsUserAdjusting => _dragging || DateTime.UtcNow < _userUntil;
        public TextBlock PercentLabel { get; } = new()
        {
            FontSize = 26,
            FontWeight = FontWeight.SemiBold,
            Foreground = TesseraPalette.FontBrush,
            FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Name = "TesseraPercent"
        };

        private void Mark()
        {
            _userUntil = DateTime.UtcNow.Add(TesseraVolumeAdjustPolicy.UserAdjustGracePeriod);
        }

        public void SetValueSilent(double v)
        {
            if (IsUserAdjusting)
            {
                return;
            }

            _suppress = true;
            try { Value = VolumePercent.Quantize(v); }
            finally { _suppress = false; }
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == ValueProperty)
            {
                SyncLabel();
                InvalidateArrange();
                if (!_suppress && change.NewValue is double nv)
                {
                    ValueChanged?.Invoke(this, nv);
                }

                return;
            }

            if (change.Property == SweepFactorProperty)
            {
                InvalidateArrange();
            }
        }

        private void SyncLabel()
        {
            PercentLabel.Text = $"{VolumePercent.ToPercent(Value)}%";
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Rect ring = new(4, 4, _size - 8, _size - 8);
            Rect cover = new Rect(0, 0, _size, _size).Deflate(Stroke + CoverGap);
            double sweep = 360 * Math.Clamp(Value, 0, 1) * Math.Clamp(SweepFactor, 0, 1);
            _halo.SweepAngle = sweep;
            _fill.SweepAngle = sweep;
            Cover.Arrange(cover);
            _dim.Opacity = Cover.Child is null ? 0 : 1; // only there to keep the number readable on a picture
            _dim.Arrange(cover);
            _halo.Arrange(new Rect(0, 0, _size, _size));
            _back.Arrange(ring);
            _fill.Arrange(ring);
            PercentLabel.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
            return finalSize;
        }

        private void Apply(Point p)
        {
            double cx = Bounds.Width / 2;
            double cy = Bounds.Height / 2;
            double ang = Math.Atan2(p.Y - cy, p.X - cx); // -pi.pi, 0 = east
            // Convert so -90° (north) = 0
            double deg = (ang * 180 / Math.PI) + 90;
            if (deg < 0)
            {
                deg += 360;
            }

            Value = VolumePercent.Quantize(deg / 360.0);
        }
    }

    /// <summary>Arc shape used by <see cref="TesseraRingVolume"/>.</summary>
    internal sealed class Arc : Control
    {
        public double StartAngle
        {
            get; set
            {
                if (Math.Abs(field - value) < 1e-6)
                {
                    return;
                }

                field = value;
                // Radial Arc sweep is assigned in arrange; Host must invalidate the visual when sweep changes or the
                // progress stroke appears frozen while the percent label updates.
                InvalidateVisual();
            }
        }

        public double SweepAngle
        {
            get; set
            {
                if (Math.Abs(field - value) < 1e-6)
                {
                    return;
                }

                field = value;
                InvalidateVisual();
            }
        }

        public double StrokeThickness
        {
            get; set
            {
                if (Math.Abs(field - value) < 1e-6)
                {
                    return;
                }

                field = value;
                InvalidateVisual();
            }
        } = 8;

        public IBrush? Stroke
        {
            get; set
            {
                if (ReferenceEquals(field, value))
                {
                    return;
                }

                field = value;
                InvalidateVisual();
            }
        }

        public override void Render(DrawingContext context)
        {
            if (Stroke is null || Bounds.Width < 2 || Math.Abs(SweepAngle) < 0.1)
            {
                return;
            }

            Pen pen = new(Stroke, StrokeThickness) { LineCap = PenLineCap.Round };
            Rect r = new(
                StrokeThickness / 2,
                StrokeThickness / 2,
                Math.Max(1, Bounds.Width - StrokeThickness),
                Math.Max(1, Bounds.Height - StrokeThickness));
            StreamGeometry geo = new();
            using (StreamGeometryContext ctx = geo.Open())
            {
                Point start = PointOn(r, StartAngle);
                ctx.BeginFigure(start, false);
                // Approximate arc with line segments
                int steps = Math.Max(8, (int)(Math.Abs(SweepAngle) / 4));
                for (int i = 1; i <= steps; i++)
                {
                    double a = StartAngle + (SweepAngle * i / steps);
                    ctx.LineTo(PointOn(r, a));
                }
            }
            context.DrawGeometry(null, pen, geo);
        }

        private static Point PointOn(Rect r, double deg)
        {
            double rad = deg * Math.PI / 180;
            double cx = r.X + (r.Width / 2);
            double cy = r.Y + (r.Height / 2);
            return new Point(cx + (Math.Cos(rad) * r.Width / 2), cy + (Math.Sin(rad) * r.Height / 2));
        }
    }
}
