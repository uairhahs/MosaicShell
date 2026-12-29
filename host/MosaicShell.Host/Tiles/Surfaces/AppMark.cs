using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>An app's mark: the first letter of its name on a small tile.</summary>
    internal sealed class AppMark : Border
    {
        private static readonly Color[] Colours =
        [
            Color.FromRgb(0x3F, 0x7D, 0xDB), Color.FromRgb(0xC9, 0x50, 0x3F), Color.FromRgb(0x5B, 0x8C, 0x3E),
            Color.FromRgb(0x7A, 0x5B, 0xD0), Color.FromRgb(0xC4, 0x8A, 0x1F), Color.FromRgb(0x2F, 0x8F, 0x8A),
        ];

        public AppMark(string name, double side, bool colour, CardInk ink)
        {
            (Width, Height, CornerRadius) = (side, side, new CornerRadius(side * 0.3));
            // The same colour each time, which a string's own hash is not.
            Background = colour ? new SolidColorBrush(Colours[name.Sum(c => c) % Colours.Length]) : ink.Rest;
            TextBlock letter = CardInk.Write(side * 0.54, colour ? Brushes.White : ink.Text, FontWeight.SemiBold, name.Trim() is { Length: > 0 } known ? known[..1].ToUpperInvariant() : "?");
            (letter.HorizontalAlignment, letter.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            Child = letter;
        }
    }
}
