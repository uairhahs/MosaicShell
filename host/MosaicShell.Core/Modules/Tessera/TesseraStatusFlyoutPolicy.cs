using MosaicShell.Core.Capabilities.Platform;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// Ephemeral status flyouts (caps/airplane). Warm toggles Patch in place (dismiss timer
    /// reset via TryApplyLive); cold/hidden sessions Present/revive via FlyoutResolver.
    /// Status must never share volume/media stacked HWNDs (H3 acrylic): one chip, one window.
    /// </summary>
    public static class TesseraStatusFlyoutPolicy
    {
        /// <summary>Content-sized chip height (DIP). Not volume/media shell height.</summary>
        public const double ChipHeightDip = 50;

        /// <summary>Status chip must never inherit media-shell width.</summary>
        public const double ChipMaxWidthDip = 280;

        /// <summary>Fallback width when media stale measure is cleared before chip layout.</summary>
        public const double ChipTypicalWidthDip = 168;

        /// <summary>Status chip must never inherit media-shell height.</summary>
        public const double ChipMaxHeightDip = 72;

        /// <summary>Default rounded clip for native translucency status HWNDs.</summary>
        public const float ChipCornerRadiusDip = 12f;

        /// <summary>
        /// Tessera-facing alias for <see cref="MediaFlyoutRouter.IsStatusKind"/> (platform owns the
        /// classification, so the media router and Tessera cannot disagree about what a chip is).
        /// </summary>
        public static bool IsStatusKind(string? kind)
        {
            return MediaFlyoutRouter.IsStatusKind(kind);
        }

        /// <summary>
        /// Caps/airplane replace any open volume+media session with a dedicated status HWND.
        /// Never route through <see cref="TesseraNativeTranslucencyStackedPolicy.UseMultiWindow"/>.
        /// </summary>
        public static bool MustUseDedicatedSingleWindow(string? kind)
        {
            return IsStatusKind(kind);
        }

        public static bool MustRecreateHwndAfterMediaShellKind(string? openKind, string? nextKind)
        {
            // A media or volume HWND must not take a status request in place: stale Bounds and a cleared Win32 region
            // leave a full-screen black acrylic plate.
            return IsStatusKind(nextKind)
            && openKind is not null
            && !IsStatusKind(openKind);
        }

        /// <summary>Measure looks like a volume/media shell, not a status chip.</summary>
        public static bool IsStaleMediaShellMeasure(double widthDip, double heightDip)
        {
            return widthDip > ChipMaxWidthDip || heightDip > ChipMaxHeightDip;
        }

        /// <summary>
        /// Status client DIP for placement + round clip. Ignores stale media Bounds/Desired.
        /// </summary>
        public static (double Width, double Height) ResolveStatusClientSizeDip(
            double boundsWidth,
            double boundsHeight,
            double desiredWidth,
            double desiredHeight)
        {
            if (IsStaleMediaShellMeasure(desiredWidth, desiredHeight))
            {
                desiredWidth = 0;
                desiredHeight = 0;
            }

            if (IsStaleMediaShellMeasure(boundsWidth, boundsHeight))
            {
                boundsWidth = 0;
                boundsHeight = 0;
            }

            double w = desiredWidth > 1 ? desiredWidth : boundsWidth;
            double h = desiredHeight > 1 ? desiredHeight : boundsHeight;
            if (w < 1)
            {
                w = ChipTypicalWidthDip;
            }

            if (h < 1)
            {
                h = ChipHeightDip;
            }

            return (Math.Clamp(w, TesseraFlyoutWindowPolicy.RelayoutMinWidthDip, ChipMaxWidthDip),
                    Math.Clamp(h, TesseraFlyoutWindowPolicy.RelayoutMinHeightDip, ChipMaxHeightDip));
        }

        /// <summary>Status chip radius per style, owned by the profile (ADR-0001).</summary>
        public static float ResolveChipCornerRadiusDip(string? styleId)
        {
            return TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).StatusChipCornerRadiusDip;
        }
    }
}
