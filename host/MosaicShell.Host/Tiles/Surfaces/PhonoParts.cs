using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules.Phono;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A button that is only what it shows, with a round veil under the pointer, instead of the theme's.</summary>
    internal class QuietButton : Button
    {
        private const string Veil = "Veil";

        public QuietButton(Control content, Action press)
        {
            Background = Brushes.Transparent;
            Padding = new Thickness(2);
            CornerRadius = new CornerRadius(9);
            HorizontalAlignment = HorizontalAlignment.Center;
            Template = new FuncControlTemplate<QuietButton>((button, _) => new Panel
            {
                Children =
                {
                    new Border { [!Border.CornerRadiusProperty] = button[!CornerRadiusProperty], [!Border.BackgroundProperty] = button[!BackgroundProperty] },
                    new Border { Name = Veil, [!Border.CornerRadiusProperty] = button[!CornerRadiusProperty], BorderThickness = new Thickness(2) },
                    new ContentPresenter { [!ContentPresenter.ContentProperty] = button[!ContentProperty], [!ContentPresenter.PaddingProperty] = button[!PaddingProperty] },
                },
            });
            AddLook(":pointerover", Border.BackgroundProperty, new SolidColorBrush(Colors.White, 0.14));
            AddLook(":pressed", Border.BackgroundProperty, new SolidColorBrush(Colors.White, 0.26));
            AddLook(":focus-visible", Border.BorderBrushProperty, Brushes.White);
            Content = content;
            Click += (_, _) => press();
        }

        private void AddLook(string state, AvaloniaProperty property, IBrush brush)
        {
            Styles.Add(new Style(x => x.Is<QuietButton>().Class(state).Template().Name(Veil)) { Setters = { new Setter(property, brush) } });
        }
    }

    /// <summary>A round button with only a symbol.</summary>
    internal sealed class PhonoButton : QuietButton
    {
        private readonly MaterialIcon _icon;

        public PhonoButton(string name, MaterialIconKind symbol, Action press)
            : this(new MaterialIcon { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, press)
        {
            Show(name, symbol, Brushes.White);
        }

        private PhonoButton(MaterialIcon icon, Action press)
            : base(icon, press)
        {
            _icon = icon;
            Padding = default;
        }

        public void Resize(Size size, double symbol)
        {
            (Width, Height) = (size.Width, size.Height);
            CornerRadius = new CornerRadius(size.Height / 2);
            (_icon.Width, _icon.Height) = (symbol, symbol);
        }

        public void Show(string name, MaterialIconKind symbol, IBrush colour)
        {
            AutomationProperties.SetName(this, name);
            _icon.Kind = symbol;
            _icon.Foreground = colour;
        }
    }

    /// <summary>How far the track is: a line, or a ring around the cover.</summary>
    internal sealed class PhonoProgress(bool ring) : Control
    {
        private const double Thickness = 4;
        private static readonly IBrush Track = new SolidColorBrush(Colors.White, 0.22);

        /// <summary>From 0 to 1.</summary>
        public double Passed
        {
            get;
            set
            {
                if (value != field)
                {
                    field = value;
                    InvalidateVisual();
                }
            }
        }

        public IBrush Accent
        {
            get;
            set
            {
                field = value;
                InvalidateVisual();
            }
        } = Brushes.White;

        public override void Render(DrawingContext context)
        {
            if (!ring)
            {
                context.DrawRectangle(Track, null, new Rect(0, 0, Bounds.Width, Thickness), Thickness / 2, Thickness / 2);
                context.DrawRectangle(Accent, null, new Rect(0, 0, Bounds.Width * Passed, Thickness), Thickness / 2, Thickness / 2);
                return;
            }

            Point middle = new(Bounds.Width / 2, Bounds.Height / 2);
            double radius = (Math.Min(Bounds.Width, Bounds.Height) - Thickness) / 2;
            context.DrawEllipse(null, new Pen(Track, Thickness), middle, radius, radius);
            Pen pen = new(Accent, Thickness, lineCap: PenLineCap.Round);
            if (Passed >= 0.999)
            {
                // An arc that ends where it starts is nothing.
                context.DrawEllipse(null, pen, middle, radius, radius);
            }
            else if (Passed > 0)
            {
                double angle = Passed * 2 * Math.PI;
                StreamGeometry arc = new();
                using (StreamGeometryContext line = arc.Open())
                {
                    line.BeginFigure(middle - new Point(0, radius), isFilled: false);
                    line.ArcTo(
                        middle + new Point(radius * Math.Sin(angle), -radius * Math.Cos(angle)),
                        new Size(radius, radius),
                        0,
                        isLargeArc: Passed > 0.5,
                        SweepDirection.Clockwise);
                    line.EndFigure(false);
                }

                context.DrawGeometry(null, pen, arc);
            }
        }
    }

    /// <summary>A cover's colours, read from a small copy of it.</summary>
    internal static class PhonoCover
    {
        private const int Side = 40;

        public static CoverPalette? ReadPalette(byte[] picture)
        {
            try
            {
                using MemoryStream stream = new(picture, writable: false);
                using WriteableBitmap small = WriteableBitmap.DecodeToWidth(stream, Side, BitmapInterpolationMode.MediumQuality);
                using ILockedFramebuffer pixels = small.Lock();
                bool redFirst = pixels.Format == PixelFormats.Rgba8888;
                if (!redFirst && pixels.Format != PixelFormats.Bgra8888)
                {
                    return null;
                }

                byte[] row = new byte[pixels.Size.Width * 4];
                List<CoverColor> colours = [];
                for (int y = 0; y < pixels.Size.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(pixels.Address + (y * pixels.RowBytes), row, 0, row.Length);
                    for (int x = 0; x < row.Length; x += 4)
                    {
                        colours.Add(new CoverColor(row[x + (redFirst ? 0 : 2)], row[x + 1], row[x + (redFirst ? 2 : 0)]));
                    }
                }

                return CoverPalette.From(colours);
            }
            catch (Exception)
            {
                // Not a picture, or a damaged one: the widget keeps its own colours.
                return null;
            }
        }
    }
}
