using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>
    /// Applies <see cref="TesseraFlyoutGlassPolicy"/> to Host <see cref="TesseraGlass"/> statics
    /// so <see cref="AvaloniaFlyoutPresenter"/> BuildContent stays thin.
    /// </summary>
    internal static class TesseraFlyoutGlassBinder
    {
        public static TesseraFlyoutGlassMode ApplyForLiveFlyout(bool settingsWantBlur, bool nativeTranslucencyEligible)
        {
            TesseraFlyoutGlassMode mode = TesseraFlyoutGlassPolicy.ResolveLiveMode(nativeTranslucencyEligible);
            TesseraGlass.LighterFrost = settingsWantBlur;
            TesseraGlass.UseNativeTranslucencyChrome = mode == TesseraFlyoutGlassMode.NativeTranslucency;

            // Meter (Amber) wraps its pill and media card in inner Glass panels. On a live flyout those Skia layers stack on
            // the outer shell and shimmer until the compositor dies.
            TesseraGlass.SuppressInnerSkiaGlass = true;
            return mode;
        }
    }
}
