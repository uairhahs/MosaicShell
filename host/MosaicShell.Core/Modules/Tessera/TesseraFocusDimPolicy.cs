using MosaicShell.Core.Capabilities.Platform;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>The OS mechanism that draws the focus dim layer (a translucent, click-through wash).</summary>
    public enum FocusDimRoute
    {
        /// <summary>No mechanism on this system; the dim stays off.</summary>
        None,

        /// <summary>Windows: opaque background, constant LWA_ALPHA and WS_EX_TRANSPARENT.</summary>
        Win32LayeredAlpha,

        /// <summary>X11 or XWayland with a compositor: ARGB background alpha and an empty input shape.</summary>
        X11ArgbInputShape,
    }

    /// <summary>How a flyout is put back above the focus dim layer when the layer was shown after it.</summary>
    public enum FlyoutRestack
    {
        None,

        /// <summary>Windows: SetWindowPos with the flyout inserted above the dim.</summary>
        Win32InsertAfter,

        /// <summary>X11: an EWMH _NET_RESTACK_WINDOW request, the flyout directly above the layer.</summary>
        X11RestackWindow,
    }

    /// <summary>
    /// Subtle desktop dim behind Tessera (Focus-plugin analogue). Extremely light, not a modal scrim, and never in the
    /// way: clicks always pass through it to the window underneath. It shows only
    /// when the user has the dim on.
    /// </summary>
    public static class TesseraFocusDimPolicy
    {
        /// <summary>Mocha crust dim alpha, quiet but readable (~27% opacity).</summary>
        public const byte OverlayAlpha = 68;

        public const byte CrustR = 0x11;
        public const byte CrustG = 0x11;
        public const byte CrustB = 0x1b;

        /// <summary>
        /// Whether an ingress must open or update the dim. Transient dismiss closes it, so every ingress that presents
        /// the session must open it again, a revived hidden window included (see
        /// <see cref="FlyoutIngressPolicy.PresentsSession"/>).
        /// </summary>
        public static bool MustSyncOnIngress(FlyoutIngressDecision decision)
        {
            return FlyoutIngressPolicy.PresentsSession(decision);
        }

        /// <summary>
        /// Invariant: the dim never outlives every Tessera flyout. Checked whenever a Tessera window reaches Hidden, so a
        /// dim re-opened by a request that raced an exit (the slots then hide anyway) is closed instead of staying over
        /// the desktop with no flyout above it.
        /// </summary>
        public static bool ShouldCloseOrphanedDim(bool dimOpen, bool anyTesseraFlyoutShowing)
        {
            return dimOpen && !anyTesseraFlyoutShowing;
        }

        /// <summary>
        /// How this system draws the layer: a translucent, click-through wash. Windows uses an
        /// opaque window with constant LWA_ALPHA. Linux on X11 or XWayland uses a Transparent (ARGB) window whose
        /// background carries the alpha; that needs
        /// a running compositor, because without one the alpha is ignored and the dim is an opaque full-screen sheet
        /// that hides the flyouts and swallows clicks. Anywhere else there is no route and the dim stays off.
        /// </summary>
        public static FocusDimRoute ResolveRoute(bool isWindows, bool isLinux, bool hasX11Display, bool x11Composited)
        {
            return isWindows
                ? FocusDimRoute.Win32LayeredAlpha
                : isLinux && hasX11Display && x11Composited ? FocusDimRoute.X11ArgbInputShape : FocusDimRoute.None;
        }

        /// <summary>Whether <paramref name="route"/> can draw the dim at all; pass the result to <see cref="ShouldShow"/>.</summary>
        public static bool CanDim(FocusDimRoute route)
        {
            return route != FocusDimRoute.None;
        }

        /// <summary>
        /// Whether the window's own background carries the dim alpha (a Transparent window). On Windows it does not:
        /// the background is opaque and LWA_ALPHA (<see cref="OverlayAlpha"/>) makes the window translucent.
        /// </summary>
        public static bool PaintsAlphaInWindow(FocusDimRoute route)
        {
            return route == FocusDimRoute.X11ArgbInputShape;
        }

        /// <summary>Alpha of the crust background brush on <paramref name="route"/>.</summary>
        public static byte ResolveBackgroundAlpha(FocusDimRoute route)
        {
            return PaintsAlphaInWindow(route) ? OverlayAlpha : (byte)255;
        }

        /// <summary>
        /// Host gate for showing the dim: the user's <c>focusDim</c> setting, where the platform can draw it. Pass
        /// <see cref="CanDim"/> of the resolved route; the parameter keeps every platform's answer testable on any OS.
        /// </summary>
        public static bool ShouldShow(IReadOnlyDictionary<string, string>? payload, bool platformCanDim)
        {
            return platformCanDim && EnabledFromPayload(payload);
        }

        /// <summary>
        /// How each platform restacks a flyout above the layer. A layer mapped after the flyout lands on top of it and
        /// would dim the flyout too.
        /// </summary>
        public static FlyoutRestack ResolveRestack(FocusDimRoute route)
        {
            return route switch
            {
                FocusDimRoute.Win32LayeredAlpha => FlyoutRestack.Win32InsertAfter,
                FocusDimRoute.X11ArgbInputShape => FlyoutRestack.X11RestackWindow,
                _ => FlyoutRestack.None,
            };
        }

        /// <summary>Payload <c>focusDim</c>: "0" off; missing or anything else is on.</summary>
        public static bool EnabledFromPayload(IReadOnlyDictionary<string, string>? payload)
        {
            return payload is null || !payload.TryGetValue("focusDim", out string? raw) || string.IsNullOrWhiteSpace(raw) || raw is not ("0" or "false" or "False" or "off" or "Off");
        }
    }
}
