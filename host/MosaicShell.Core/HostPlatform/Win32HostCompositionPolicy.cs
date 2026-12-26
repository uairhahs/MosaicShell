using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.HostPlatform
{
    /// <summary>
    /// Process-wide Win32 Avalonia composition hints. App bootstrap (<c>Program</c>) reads only this,
    /// not Tessera types, so tiles and the main window are not owned by the flyout's needs.
    /// </summary>
    public static class Win32HostCompositionPolicy
    {
        /// <summary>String hints for Host bootstrap; mirrors Avalonia Win32RenderingMode order.</summary>
        public static IReadOnlyList<string> RenderingModeHints =>
            HostLaunchOptions.TesseraForceSoftwareRender
                ? ["Software"]
                : ["AngleEgl", "Software"];

        /// <summary>NativeTranslucency needs AngleEgl; Software-only forces frost fallback (H2 row).</summary>
        public static bool NativeTranslucencyRenderingAvailable =>
            !HostLaunchOptions.TesseraForceSoftwareRender;

        /// <summary>Runtime opt-in from launch flag or persisted Tessera hub setting.</summary>
        public static bool NativeTranslucencyTrialRequested =>
            TesseraNativeTranslucencyPolicy.Available
            && TesseraNativeTranslucencyPolicy.IsTrialRequested()
            && NativeTranslucencyRenderingAvailable;

        /// <summary>
        /// Process-wide rounded acrylic brushes. Null while trial is off so alpha keeps Skia frost.
        /// </summary>
        public static float? WinUiCompositionBackdropCornerRadius =>
            NativeTranslucencyTrialRequested ? TesseraNativeTranslucencyPolicy.SpikeCornerRadius : null;
    }
}
