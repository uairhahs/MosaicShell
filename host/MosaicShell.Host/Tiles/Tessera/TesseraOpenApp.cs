using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using MosaicShell.Host.Capabilities;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>
    /// Clicking the cover, the title or the artist brings the playing app to the front and sends the flyout off, so it does
    /// not sit on top of the window it just opened.
    /// </summary>
    internal static class TesseraOpenApp
    {
        public static void OnClick(TesseraFlyoutViewModel vm, Border? art, TextBlock title, TextBlock artist)
        {
            if (art is not null)
            {
                Attach(vm, art);
            }

            // Without a background only the glyphs would take the click.
            artist.Background = Brushes.Transparent;
            Attach(vm, artist);

            // Some layouts wrap the title in its marquee after registering it, so look once it is in the window.
            bool attached = false;
            title.AttachedToVisualTree += (_, _) =>
            {
                if (attached)
                {
                    return;
                }

                attached = true;
                if (title.Parent is Panel viewport && TesseraMarqueeText.IsViewport(viewport))
                {
                    // The marquee swaps the text blocks inside its viewport; the viewport stays.
                    viewport.Background = Brushes.Transparent;
                    Attach(vm, viewport);
                    return;
                }

                title.Background = Brushes.Transparent;
                Attach(vm, title);
            };
        }

        private static void Attach(TesseraFlyoutViewModel vm, Control surface)
        {
            surface.Cursor = new Cursor(StandardCursorType.Hand);
            surface.Tapped += (_, e) =>
            {
                e.Handled = true;
                _ = vm.OpenAppAsync();
                (TopLevel.GetTopLevel(surface) as FlyoutWindow)?.RequestDismiss();
            };
        }
    }
}
