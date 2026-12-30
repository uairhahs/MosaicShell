using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles
{
    /// <summary>Makes a part of a player (its cover, its title) open the app that is playing.</summary>
    internal static class OpenAppOnClick
    {
        /// <param name="surface">The part to click.</param>
        /// <param name="media">Knows the app that is playing.</param>
        /// <param name="opened">What else a click does.</param>
        public static void Attach(Control surface, IMediaSessionService media, Action? opened = null)
        {
            // Without a background only the glyphs of a text would take the click.
            switch (surface)
            {
                case TextBlock { Background: null } text:
                    text.Background = Brushes.Transparent;
                    break;
                case Panel { Background: null } panel:
                    panel.Background = Brushes.Transparent;
                    break;
                case Border { Background: null } border:
                    border.Background = Brushes.Transparent;
                    break;
                default:
                    break;
            }

            surface.Cursor = new Cursor(StandardCursorType.Hand);
            surface.Tapped += (_, e) =>
            {
                e.Handled = true;
                _ = media.OpenAppAsync();
                opened?.Invoke();
            };
        }
    }
}
