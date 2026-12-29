using Avalonia.Controls;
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
                    Attach(vm, viewport);
                    return;
                }

                Attach(vm, title);
            };
        }

        private static void Attach(TesseraFlyoutViewModel vm, Control surface)
        {
            OpenAppOnClick.Attach(surface, vm.Services.Media, () => (TopLevel.GetTopLevel(surface) as FlyoutWindow)?.RequestDismiss());
        }
    }
}
