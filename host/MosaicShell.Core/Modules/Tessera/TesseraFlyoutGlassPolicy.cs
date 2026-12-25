namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>How a live flyout paints its glass.</summary>
    public enum TesseraFlyoutGlassMode
    {
        /// <summary>OS blur behind a Transparent window (Windows acrylic, KWin blur).</summary>
        NativeTranslucency,

        /// <summary>
        /// Skia frost (tint, noise, edge) on a Transparent window. It does not sample what is behind: a screen capture
        /// also captures the flyout itself, which then paints as opaque black.
        /// </summary>
        SkiaFallback,
    }

    public static class TesseraFlyoutGlassPolicy
    {
        public static TesseraFlyoutGlassMode ResolveLiveMode(bool nativeTranslucencyEligible)
        {
            return nativeTranslucencyEligible
                ? TesseraFlyoutGlassMode.NativeTranslucency
                : TesseraFlyoutGlassMode.SkiaFallback;
        }
    }
}
