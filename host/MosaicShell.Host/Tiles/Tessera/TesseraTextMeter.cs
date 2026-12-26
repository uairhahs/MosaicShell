using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>A level written as text: slashes up to it and dots for the rest, as many as fit the width.</summary>
    public sealed class TesseraTextMeter : Control
    {
        public static readonly StyledProperty<double> ValueProperty =
            AvaloniaProperty.Register<TesseraTextMeter, double>(nameof(Value));

        static TesseraTextMeter()
        {
            AffectsRender<TesseraTextMeter>(ValueProperty);
        }

        public double Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        /// <summary>How many of <paramref name="places"/> are slashes: none only at zero, all only when full.</summary>
        internal static int Slashes(double value, int places)
        {
            return value <= 0 || places <= 0
                ? 0
                : value >= 1 ? places : Math.Clamp((int)Math.Round(value * places), Math.Min(1, places - 1), places - 1);
        }

        public override void Render(DrawingContext context)
        {
            FormattedText slash = Character("/", TesseraPalette.AccentBrush);
            FormattedText dot = Character("·", TesseraPalette.FontMutedBrush);
            int places = (int)(Bounds.Width / slash.WidthIncludingTrailingWhitespace);
            int slashes = Slashes(Value, places);
            // The leftover is shared out, so the first and last characters meet the edges of the text around them.
            double step = Bounds.Width / Math.Max(1, places);
            double top = (Bounds.Height - slash.Height) / 2;
            for (int i = 0; i < places; i++)
            {
                context.DrawText(i < slashes ? slash : dot, new Point(i * step, top));
            }
        }

        private static FormattedText Character(string text, IBrush brush)
        {
            return new(
                text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TesseraChrome.MonoFont, weight: FontWeight.Bold), TesseraChrome.MonoSize, brush);
        }
    }
}
