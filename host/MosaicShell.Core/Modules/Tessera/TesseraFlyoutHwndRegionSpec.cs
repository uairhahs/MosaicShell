using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>How the layout's rest round clip reaches the HWND region.</summary>
    public enum TesseraBackdropClipWrite
    {
        /// <summary>The reveal owns this window's region; the layout clip writes nothing.</summary>
        None,

        /// <summary>Written at once (when the HWND exists), before the next frame.</summary>
        Synchronous,
    }

    /// <summary>
    /// Win32 region for Fancy media chrome without SetWindowPos.
    /// Physical conversion only; Host calls CreateRoundRectRgn / SetWindowRgn.
    /// </summary>
    public static class TesseraFlyoutHwndRegionSpec
    {
        /// <summary>
        /// Win32 CreateRoundRectRgn and the Host's ApplyRoundRectRegion do nothing below 2px, which would leave the
        /// rest-sized region in place and show a finished acrylic card. Collapsed media must be a renderable strip
        /// that can grow.
        /// </summary>
        public const int MinRenderableRegionPx = 2;

        public const double MinRenderableRegionDip = 2;

        public readonly record struct RevealRegionDip(double WidthDip, double HeightDip);

        public static bool IsRestRevealProgress(double progress)
        {
            return progress >= TesseraFlyoutRevealSpec.RestRevealProgress - 0.001;
        }

        public static bool ShouldForceRestRevealRegion(
            bool motionAnimating,
            bool phase2Animating,
            bool sessionShowing)
        {
            // A visible session that is not running motion must keep TweenNode1 and the HWND region at rest.
            // Cancelled/superseded Fancy must not leave a partial media clip (art column only, jumping scrubber).
            return sessionShowing
            && !motionAnimating
            && !phase2Animating;
        }

        /// <summary>
        /// HWND region progress. Idle showing sessions are rest; in-flight motion uses the
        /// max host so a stale 0 cannot shrink the clip.
        /// </summary>
        public static double ResolveRegionProgress(
            IReadOnlyList<double> hostProgresses,
            bool motionAnimating,
            bool phase2Animating,
            bool sessionShowing)
        {
            if (ShouldForceRestRevealRegion(motionAnimating, phase2Animating, sessionShowing))
            {
                return TesseraFlyoutRevealSpec.RestRevealProgress;
            }

            double max = TesseraFlyoutRevealSpec.FancyPhase2StartProgress;
            bool any = false;
            if (hostProgresses is not null)
            {
                foreach (double p in hostProgresses)
                {
                    any = true;
                    max = Math.Max(max, Math.Clamp(p, 0, 1));
                }
            }

            return any ? max : TesseraFlyoutRevealSpec.FancyPhase2StartProgress;
        }

        /// <summary>Signed placement wins over a clipped live Bounds sample.</summary>
        public static double ResolveRestExtentDip(double signedRestDip, double liveBoundsDip)
        {
            return signedRestDip > 1 ? signedRestDip : liveBoundsDip > 1 ? liveBoundsDip : Math.Max(0, signedRestDip);
        }

        /// <summary>Only Fluent as one card with the volume above needs a dedicated StrokeB region, owned by the profile (ADR-0001).</summary>
        public static bool StyleNeedsStrokeBRegion(string? styleId, bool musicVisible)
        {
            return musicVisible && TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).NeedsStrokeBRegion;
        }

        /// <summary>
        /// A style needs an animated HWND reveal region exactly when it has phase-2 targets and
        /// those targets clip real chrome.
        /// Derived, not hand-listed (ADR-0001); pinned by
        /// <c>TesseraFlyoutStyleProfileConsistencyTests.Reveal_region_need_follows_phase2_support</c>.
        /// </summary>
        public static bool StyleNeedsRevealRegion(
            string? styleId,
            bool musicVisible,
            TesseraStackedPanelRole? stackedRole)
        {
            return StyleNeedsStrokeBRegion(styleId, musicVisible)
                || (musicVisible && (stackedRole != TesseraStackedPanelRole.Volume
                    || TesseraFlyoutTweenTargetCatalog.HasChannel(styleId, TesseraTweenChannel.VolumeFillOpacity))
                    && TesseraFlyoutTweenTargetCatalog.StyleSupportsPhase2(styleId));
        }

        /// <summary>
        /// The reveal writes this window's region (the same gate <c>SyncRevealRegion</c> uses), so no
        /// other writer may.
        /// </summary>
        public static bool RevealOwnsWindowRegion(
            string? styleId,
            bool musicVisible,
            TesseraStackedPanelRole? stackedRole)
        {
            return StyleNeedsRevealRegion(styleId, musicVisible, stackedRole)
                || StyleNeedsStrokeBRegion(styleId, musicVisible);
        }

        /// <summary>
        /// How the layout's rest round clip is written. One owner per window: where the reveal owns
        /// the region the clip writes nothing (a posted rest clip landing between reveal writes made
        /// the Modern media card flicker); elsewhere it writes synchronously, so a new window has its
        /// round clip before its first frame (a posted one left a square acrylic pane for a frame;
        /// on status chips, posting at the reveal's Loaded priority raced a black rectangular frame).
        /// Status chips always get theirs, since their reveal runs on opacity, not on the region.
        /// </summary>
        public static TesseraBackdropClipWrite ResolveBackdropClipWrite(
            string? styleId,
            bool musicVisible,
            TesseraStackedPanelRole? stackedRole,
            bool statusKind)
        {
            return !statusKind && RevealOwnsWindowRegion(styleId, musicVisible, stackedRole)
                ? TesseraBackdropClipWrite.None
                : TesseraBackdropClipWrite.Synchronous;
        }

        public static double ResolveRegionHeightDip(
            string? styleId,
            double progress,
            bool phase2Engaged,
            bool musicVisible)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId);
            double volume = profile.VolumeHeightDip;
            double media = profile.MediaHeightDip;
            return !musicVisible
                ? volume
                : !phase2Engaged
                ? volume
                : TesseraFlyoutAnimatedTargetSpec.ResolveFluentTopBorderHeightDip(
                volume, media, progress, musicVisible);
        }

        public static RevealRegionDip ResolveRevealRegionDip(
            string? styleId,
            TesseraStackedPanelRole? stackedRole,
            double progress,
            bool phase2Engaged,
            bool musicVisible,
            double restWidthDip,
            double restHeightDip)
        {
            string id = StyleIds.Normalize(styleId);
            double restW = restWidthDip > 1 ? restWidthDip : FallbackRestWidth(id, stackedRole);
            double restH = restHeightDip > 1 ? restHeightDip : FallbackRestHeight(id, stackedRole);
            double p = Math.Clamp(progress, 0, 1);

            // Reveal-kind identity is owned by the profile (ADR-0001); do not re-derive style
            // identity here via a second normalize-and-compare chain.
            switch (TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).RevealKind)
            {
                case TesseraFlyoutRevealKind.FluentTop:
                    return ResolveFluentTopRegion(styleId, stackedRole, p, phase2Engaged, musicVisible, restW);

                case TesseraFlyoutRevealKind.Fluent:
                    return ResolveFluentRegion(stackedRole, p, musicVisible, restW, restH);

                case TesseraFlyoutRevealKind.FluentTopSplit:
                    return ResolveClipHeightRegion(
                        stackedRole,
                        TesseraFlyoutAnimatedTargetSpec.ResolveFluentTopMediaClipHeightDip(
                            TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).MediaHeightDip, p, musicVisible),
                        restW,
                        TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).VolumeHeightDip);

                case TesseraFlyoutRevealKind.CoreUi:
                    if (stackedRole == TesseraStackedPanelRole.Media)
                    {
                        double clipW = TesseraFlyoutAnimatedTargetSpec.ResolveCoreUiMediaClipWidthDip(
                            TesseraCoreUiLayoutSpec.InnerRowWidthDip, p, musicVisible);
                        return HorizontalMediaRegion(clipW, restH);
                    }

                    return new RevealRegionDip(restW, restH);

                default:
                    return stackedRole == TesseraStackedPanelRole.Volume
                        ? new RevealRegionDip(restW, restH)
                        : stackedRole is TesseraStackedPanelRole.Media or null
                        ? ResolveScaledMediaRegion(p, musicVisible, restW, restH)
                        : new RevealRegionDip(restW, restH);
            }
        }

        public static (int WidthPx, int HeightPx, int CornerRadiusPx) ResolveRoundRectPhysical(
            double widthDip,
            double heightDip,
            double cornerRadiusDip,
            double monitorScale)
        {
            double scale = monitorScale > 0.1 ? monitorScale : 1.0;
            int widthPx = Math.Max(1, (int)Math.Ceiling(Math.Max(0, widthDip) * scale));
            int heightPx = Math.Max(1, (int)Math.Ceiling(Math.Max(0, heightDip) * scale));
            int radiusPx = Math.Max(1, (int)Math.Round(Math.Max(0, cornerRadiusDip) * scale));
            int cap = Math.Max(1, Math.Min(widthPx, heightPx) / 2);
            radiusPx = Math.Clamp(radiusPx, 1, cap);
            return (widthPx, heightPx, radiusPx);
        }

        /// <summary>Never return a region Win32 will ignore. Grow from this floor, do not skip SetWindowRgn.</summary>
        public static (int WidthPx, int HeightPx, int CornerRadiusPx) ResolveRenderableRoundRectPhysical(
            double widthDip,
            double heightDip,
            double cornerRadiusDip,
            double monitorScale)
        {
            (int WidthPx, int HeightPx, int CornerRadiusPx) = ResolveRoundRectPhysical(widthDip, heightDip, cornerRadiusDip, monitorScale);
            int w = Math.Max(WidthPx, MinRenderableRegionPx);
            int h = Math.Max(HeightPx, MinRenderableRegionPx);
            int cap = Math.Max(1, Math.Min(w, h) / 2);
            int r = Math.Clamp(CornerRadiusPx, 1, cap);
            return (w, h, r);
        }

        /// <summary>
        /// The radius a single-shell window's region must use: the card's own outer radius from the
        /// style profile, not a generic value, so the region and the drawn card corners coincide.
        /// </summary>
        public static double ResolveSingleShellCornerRadiusDip(string? styleId)
        {
            return TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId).VolumeCornerRadiusDip;
        }

        /// <summary>
        /// The physical HWND region for a flyout whose content is scaled by the user's flyout scale.
        /// <para>
        /// Window extents (<paramref name="restWidthWindowDip"/>, <paramref name="restHeightWindowDip"/>)
        /// are measured, so they already include the flyout scale, while the reveal math uses style
        /// constants in layout units. Mixing the two cut the bottom off scaled flyouts (Windows 11,
        /// Modern media). So: convert the window extents to layout units, resolve the reveal region
        /// there, then scale the region and the radius back by the flyout scale and the monitor scale.
        /// </para>
        /// </summary>
        public static (int WidthPx, int HeightPx, int CornerRadiusPx) ResolveWindowRegionPhysical(
            string? styleId,
            TesseraStackedPanelRole? stackedRole,
            double progress,
            bool phase2Engaged,
            bool musicVisible,
            double restWidthWindowDip,
            double restHeightWindowDip,
            double cornerRadiusDip,
            double contentScale,
            double monitorScale)
        {
            double s = NormalizeScale(contentScale);
            RevealRegionDip layout = ResolveRevealRegionDip(
                styleId,
                stackedRole,
                progress,
                phase2Engaged,
                musicVisible,
                restWidthWindowDip / s,
                restHeightWindowDip / s);
            return ResolveRenderableRoundRectPhysical(layout.WidthDip * s, layout.HeightDip * s, cornerRadiusDip * s, monitorScale);
        }

        /// <summary>
        /// True when the reveal has the window fully collapsed: the region must then be empty, not
        /// the 2 px renderable floor, which left a thin acrylic bar on screen through the exit fade
        /// (and before phase 2 on entrance). Host applies an explicit empty region, never a no-op,
        /// so the old failure the floor guarded against (a skipped write leaving the rest region in
        /// place) cannot come back.
        /// </summary>
        public static bool IsCollapsedWindowRegion(
            string? styleId,
            TesseraStackedPanelRole? stackedRole,
            double progress,
            bool phase2Engaged,
            bool musicVisible,
            double restWidthWindowDip,
            double restHeightWindowDip,
            double contentScale)
        {
            double s = NormalizeScale(contentScale);
            RevealRegionDip layout = ResolveRevealRegionDip(
                styleId,
                stackedRole,
                progress,
                phase2Engaged,
                musicVisible,
                restWidthWindowDip / s,
                restHeightWindowDip / s);
            return layout.WidthDip <= MinRenderableRegionDip || layout.HeightDip <= MinRenderableRegionDip;
        }

        /// <summary>A layout-unit corner radius in physical pixels, after the flyout and monitor scales.</summary>
        public static int ResolveCornerRadiusPx(double cornerRadiusDip, double contentScale, double monitorScale)
        {
            double monitor = monitorScale > 0.1 ? monitorScale : 1.0;
            return Math.Max(1, (int)Math.Round(Math.Max(0, cornerRadiusDip) * NormalizeScale(contentScale) * monitor));
        }

        private static double NormalizeScale(double contentScale)
        {
            return double.IsFinite(contentScale) && contentScale > 0.1 ? contentScale : 1.0;
        }

        private static RevealRegionDip HorizontalMediaRegion(double widthDip, double restHeightDip)
        {
            double h = restHeightDip > 1 ? restHeightDip : MinRenderableRegionDip;
            double w = widthDip < MinRenderableRegionDip ? MinRenderableRegionDip : widthDip;
            return new RevealRegionDip(w, h);
        }

        private static RevealRegionDip VerticalMediaRegion(double restWidthDip, double heightDip)
        {
            double w = restWidthDip > 1 ? restWidthDip : MinRenderableRegionDip;
            double h = heightDip < MinRenderableRegionDip ? MinRenderableRegionDip : heightDip;
            return new RevealRegionDip(w, h);
        }

        private static RevealRegionDip ResolveFluentTopRegion(
            string? styleId,
            TesseraStackedPanelRole? role,
            double progress,
            bool phase2Engaged,
            bool musicVisible,
            double restWidthDip)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId);
            double volume = profile.VolumeHeightDip;
            double media = profile.MediaHeightDip;
            if (role == TesseraStackedPanelRole.Volume)
            {
                return new RevealRegionDip(restWidthDip, volume);
            }

            if (role == TesseraStackedPanelRole.Media)
            {
                double h = TesseraFlyoutAnimatedTargetSpec.ResolveFluentTopMediaClipHeightDip(
                    media, progress, musicVisible);
                return VerticalMediaRegion(restWidthDip, h);
            }

            double shellH = ResolveRegionHeightDip(styleId, progress, phase2Engaged, musicVisible);
            return new RevealRegionDip(restWidthDip, shellH);
        }

        private static RevealRegionDip ResolveFluentRegion(
            TesseraStackedPanelRole? role,
            double progress,
            bool musicVisible,
            double restWidthDip,
            double restHeightDip)
        {
            double h = restHeightDip > 1 ? restHeightDip : TesseraFluentLayoutSpec.HeightDip;
            if (role == TesseraStackedPanelRole.Volume)
            {
                return new RevealRegionDip(
                    restWidthDip > 1 ? restWidthDip : TesseraFluentLayoutSpec.VolumeWidthDip,
                    h);
            }

            if (role == TesseraStackedPanelRole.Media)
            {
                double mediaRest = restWidthDip > 1 ? restWidthDip : TesseraFluentLayoutSpec.MediaWidthDip;
                double w = mediaRest * progress;
                return HorizontalMediaRegion(w, h);
            }

            double collapsed = TesseraFlyoutAnimatedTargetSpec.ResolveFluentVisibleShellWidthDip(0, musicVisible);
            double rest = restWidthDip > 1
                ? restWidthDip
                : TesseraFlyoutAnimatedTargetSpec.ResolveFluentVisibleShellWidthDip(1, musicVisible);
            double shellW = collapsed + ((rest - collapsed) * progress);
            return new RevealRegionDip(shellW, h);
        }

        private static RevealRegionDip ResolveClipHeightRegion(
            TesseraStackedPanelRole? role,
            double mediaClipHeightDip,
            double restWidthDip,
            double volumeHeightDip)
        {
            if (role == TesseraStackedPanelRole.Volume)
            {
                return new RevealRegionDip(restWidthDip, volumeHeightDip);
            }

            if (role == TesseraStackedPanelRole.Media)
            {
                return VerticalMediaRegion(restWidthDip, mediaClipHeightDip);
            }

            double h = volumeHeightDip + mediaClipHeightDip;
            return new RevealRegionDip(restWidthDip, h);
        }

        private static RevealRegionDip ResolveScaledMediaRegion(
            double progress,
            bool musicVisible,
            double restWidthDip,
            double restHeightDip)
        {
            return !musicVisible ? HorizontalMediaRegion(0, restHeightDip) : HorizontalMediaRegion(restWidthDip * progress, restHeightDip);
        }

        private static double FallbackRestWidth(string styleId, TesseraStackedPanelRole? role)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId);
            return role == TesseraStackedPanelRole.Volume
                ? profile.VolumeWidthDip > 1 ? profile.VolumeWidthDip : TesseraFluentLayoutSpec.VolumeWidthDip
                : profile.MediaWidthDip > 1 ? profile.MediaWidthDip : TesseraFluentLayoutSpec.MediaWidthDip;
        }

        private static double FallbackRestHeight(string styleId, TesseraStackedPanelRole? role)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId);
            return role == TesseraStackedPanelRole.Volume
                ? profile.VolumeHeightDip > 1 ? profile.VolumeHeightDip : TesseraFluentLayoutSpec.HeightDip
                : profile.MediaHeightDip > 1 ? profile.MediaHeightDip : TesseraFluentLayoutSpec.HeightDip;
        }
    }
}
