using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>An app's mark: its icon, or the first letter of its name on a small tile until there is one.</summary>
    internal sealed class AppMark : Border
    {
        private static readonly Color[] Colours =
        [
            Color.FromRgb(0x3F, 0x7D, 0xDB), Color.FromRgb(0xC9, 0x50, 0x3F), Color.FromRgb(0x5B, 0x8C, 0x3E),
            Color.FromRgb(0x7A, 0x5B, 0xD0), Color.FromRgb(0xC4, 0x8A, 0x1F), Color.FromRgb(0x2F, 0x8F, 0x8A),
        ];

        /// <param name="name">The app's name.</param>
        /// <param name="side">In pixels.</param>
        /// <param name="colour">Whether it is in colour, or in shades of grey.</param>
        /// <param name="ink">The card's colours.</param>
        /// <param name="icons">The system's icons.</param>
        /// <param name="source">What to look the icon up by (<see cref="IAppIcons.Find"/>); its name when null.</param>
        public AppMark(string name, double side, bool colour, CardInk ink, IAppIcons icons, string? source)
        {
            (Width, Height, CornerRadius) = (side, side, new CornerRadius(side * 0.3));
            // The same colour each time, which a string's own hash is not.
            Background = colour ? new SolidColorBrush(Colours[name.Sum(c => c) % Colours.Length]) : ink.Rest;
            TextBlock letter = CardInk.Write(side * 0.54, colour ? Brushes.White : ink.Text, FontWeight.SemiBold, name.Trim() is { Length: > 0 } known ? known[..1].ToUpperInvariant() : "?");
            (letter.HorizontalAlignment, letter.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            Child = letter;

            AppIconLoader loader = AppIconLoader.For(icons);
            string key = source ?? name;
            if (loader.Known(key, colour) is { } icon)
            {
                Show(icon);
            }
            else
            {
                _ = LoadAsync(loader, key, colour);
            }
        }

        private async Task LoadAsync(AppIconLoader loader, string source, bool colour)
        {
            if (await loader.LoadAsync(source, colour) is { } icon)
            {
                Show(icon);
            }
        }

        private void Show(Bitmap icon)
        {
            Image image = new() { Source = icon };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
            (Background, Child) = (null, image);
        }
    }
}
