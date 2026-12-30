using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>The colours of a card's drawing: light on a dark card, or dark on a light one.</summary>
    /// <param name="Text">What is read first.</param>
    /// <param name="Quiet">Labels and units.</param>
    /// <param name="Hair">A dividing line.</param>
    /// <param name="Rest">The part of a line that is not filled.</param>
    /// <param name="Accent">The system's accent.</param>
    internal sealed record CardInk(IBrush Text, IBrush Quiet, IBrush Hair, IBrush Rest, IBrush Accent)
    {
        /// <summary>For a figure that needs attention.</summary>
        public static readonly IBrush Warning = new SolidColorBrush(Color.FromRgb(0xF0, 0x88, 0x4A));

        /// <summary>What makes a card of any background a light one.</summary>
        public static readonly IBrush LightCard = new SolidColorBrush(Color.FromRgb(0xF0, 0xF3, 0xF8), 0.9);

        /// <summary>On a fill of the accent.</summary>
        public static readonly IBrush OnAccent = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x1B));

        /// <summary>A dark card where nothing is blurred behind it.</summary>
        public static readonly IBrush DarkCard = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x25), 0.9);

        private static readonly Color Dark = Color.FromRgb(0x14, 0x18, 0x28);

        public static CardInk For(ISystemAccent accent, bool light)
        {
            (byte _, byte r, byte g, byte b) = accent.Current;
            SolidColorBrush accentBrush = new(Color.FromRgb(r, g, b));
            return light
                ? new(new SolidColorBrush(Color.FromRgb(0x1C, 0x20, 0x30)), new SolidColorBrush(Color.FromRgb(0x5A, 0x61, 0x78)), new SolidColorBrush(Dark, 0.12), new SolidColorBrush(Dark, 0.2), accentBrush)
                : new(Brushes.White, new SolidColorBrush(Color.FromRgb(0xC3, 0xC8, 0xDC)), new SolidColorBrush(Colors.White, 0.12), new SolidColorBrush(Colors.White, 0.2), accentBrush);
        }

        /// <summary>What darkens the desktop behind something that covers it.</summary>
        public static IBrush Dim(double strength)
        {
            return new SolidColorBrush(Color.FromRgb(0x0E, 0x0F, 0x18), strength);
        }

        /// <summary>A part of the card that stands out a little, such as a search field.</summary>
        public IBrush Fill => new SolidColorBrush(((ISolidColorBrush)Hair).Color, 0.07);

        /// <summary>The accent as a fill that text can stand on.</summary>
        public IBrush AccentWash => new SolidColorBrush(((ISolidColorBrush)Accent).Color, 0.45);

        /// <summary>The accent running up through a whole card from its bottom edge, thin enough to read on.</summary>
        /// <param name="percent">From 0 to 100.</param>
        public IBrush Tint(int percent)
        {
            Color accent = ((ISolidColorBrush)Accent).Color;
            double strongest = percent / 100.0 * 0.55;
            return new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(new Color((byte)(strongest * 0.4 * 255), accent.R, accent.G, accent.B), 0),
                    new GradientStop(new Color((byte)(strongest * 255), accent.R, accent.G, accent.B), 1),
                },
            };
        }

        public static TextBlock Write(double size, IBrush colour, FontWeight weight = FontWeight.Normal, string text = "")
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                Foreground = colour,
                FontFeatures = FontFeatureCollection.Parse("tnum"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            };
        }

        public Border Line()
        {
            return new Border { Height = 1, Background = Hair };
        }
    }

    /// <summary>A fine line that shows a share, without a handle.</summary>
    internal sealed class ShareLine : Control
    {
        public const double Thickness = 2;

        public ShareLine()
        {
            Height = Thickness;
        }

        /// <summary>From 0 to 1.</summary>
        public double Share { get; private set; }

        public IBrush Rest { get; init; } = Brushes.Transparent;

        private IBrush _fill = Brushes.Transparent;

        public void Show(double share, IBrush fill)
        {
            (Share, _fill) = (share, fill);
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(Rest, null, new Rect(Bounds.Size), Thickness / 2, Thickness / 2);
            context.DrawRectangle(_fill, null, new Rect(0, 0, Bounds.Width * Share, Thickness), Thickness / 2, Thickness / 2);
        }
    }
}
