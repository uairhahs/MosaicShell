using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>YourFlyouts TweenNode1 property driven on an Animated meter.</summary>
    public enum TesseraTweenChannel
    {
        ClipWidth,
        ClipHeight,
        DividerHeight,
        ContentOpacity,
        VolumeFillOpacity,
        ContentScale,
        VolumeBarScale,
        SlideOffset,
        ShellHeight,

        /// <summary>Radial ring fill arc extent (0 = no arc, 1 = the live volume level).</summary>
        RingSweep
    }

    /// <summary>One Animated-group meter/channel pair from a YourFlyouts layout inc.</summary>
    public readonly record struct TesseraTweenTarget(string MeterId, TesseraTweenChannel Channel);

    public enum TesseraFlyoutRevealKind
    {
        None,
        Fluent,
        FluentTop,
        Gnome,
        CoreUi,
        PlainText,
        Meter,
        FluentTopSplit,
        MaterialYou,
        Radial,
    }

    /// <summary>
    /// Animated targets plus rest DIP for clip, HWND region, and stacked placement.
    /// <c>LayoutKind</c>, <c>SupportsStackedNativeTranslucency</c>, and <c>StackedGapDip</c> back
    /// <see cref="TesseraStackedPlacementPolicy"/>'s per-style switches; the consistency test
    /// suite in MosaicShell.Core.Tests asserts they never drift from that policy's own answers.
    /// </summary>
    public readonly record struct TesseraFlyoutStyleProfile(
        IReadOnlyList<TesseraTweenTarget> Targets,
        TesseraFlyoutRevealKind RevealKind,
        double VolumeWidthDip,
        double VolumeHeightDip,
        double MediaWidthDip,
        double MediaHeightDip,
        TesseraStackedLayoutKind LayoutKind,
        bool SupportsStackedNativeTranslucency,
        double StackedGapDip,
        float VolumeCornerRadiusDip,
        float MediaCornerRadiusDip,
        bool SupportsCoreUiMultiTile,
        bool PhaseTwoUsesInLayoutMedia,
        float StatusChipCornerRadiusDip,
        bool NeedsStrokeBRegion,
        bool RequiresMatteChrome);

    /// <summary>
    /// Fancy phase-2 addressable components per Tessera style. Source of truth is YourFlyouts
    /// <c>Group=Animated</c> meters. Nested MediaC children stay Standard and inherit the mask.
    /// </summary>
    public static class TesseraFlyoutTweenTargetCatalog
    {

        public static IReadOnlyList<TesseraTweenTarget> ResolveAnimated(string? styleId)
        {
            return ResolveProfile(styleId).Targets;
        }

        /// <summary>Host reveal appliers and rest sizes share this profile; do not fork literals.</summary>
        public static TesseraFlyoutStyleProfile ResolveProfile(string? styleId)
        {
            string id = StyleIds.Normalize(styleId);
            return id switch
            {
                StyleIds.Fluent => new(

                    [
                        new("MediaC", TesseraTweenChannel.ClipWidth),
                    new("MediaC", TesseraTweenChannel.ContentOpacity),
                    new("MediaB", TesseraTweenChannel.DividerHeight)
                    ],
                TesseraFlyoutRevealKind.Fluent,
                TesseraFluentLayoutSpec.VolumeWidthDip,
                TesseraFluentLayoutSpec.HeightDip,
                TesseraFluentLayoutSpec.MediaWidthDip,
                TesseraFluentLayoutSpec.HeightDip,
                TesseraStackedLayoutKind.HorizontalVolumeFirst,
                SupportsStackedNativeTranslucency: false,
                StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                VolumeCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                MediaCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                SupportsCoreUiMultiTile: false,
                PhaseTwoUsesInLayoutMedia: false,
                StatusChipCornerRadiusDip: TesseraStatusFlyoutPolicy.ChipCornerRadiusDip,
                NeedsStrokeBRegion: false,
                RequiresMatteChrome: false),
                StyleIds.FluentTop => new(
                    [
                        new("StrokeB", TesseraTweenChannel.ShellHeight),
                        new("MediaC", TesseraTweenChannel.ClipHeight),
                        new("MediaC", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.FluentTop,
                    TesseraStackedPlacementSpec.FluentTopWidthDip,
                    TesseraStackedPlacementSpec.FluentTopVolumeHeightDip,
                    TesseraStackedPlacementSpec.FluentTopWidthDip,
                    TesseraStackedPlacementSpec.FluentTopMediaHeightDip,
                    TesseraStackedLayoutKind.VerticalJoined,
                    SupportsStackedNativeTranslucency: false,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    MediaCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: TesseraStatusFlyoutPolicy.ChipCornerRadiusDip,
                    NeedsStrokeBRegion: true,
                    RequiresMatteChrome: false),
                StyleIds.Gnome => new(
                    [
                        new("MediaB", TesseraTweenChannel.ContentScale),
                        new("MediaC", TesseraTweenChannel.ContentOpacity),
                        new("VolumeC", TesseraTweenChannel.VolumeFillOpacity)
                    ],
                    TesseraFlyoutRevealKind.Gnome,
                    TesseraStackedPlacementSpec.GnomeVolumeWidthDip,
                    TesseraStackedPlacementSpec.GnomeVolumeHeightDip,
                    TesseraStackedPlacementSpec.GnomeMediaWidthDip,
                    TesseraStackedPlacementSpec.GnomeMediaHeightDip,
                    TesseraStackedLayoutKind.VerticalMediaFirst,
                    SupportsStackedNativeTranslucency: true,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: TesseraStackedPlacementSpec.GnomePillCornerRadiusDip,
                    MediaCornerRadiusDip: TesseraStackedPlacementSpec.GnomePillCornerRadiusDip,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: 24f,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
                StyleIds.CoreUI => new(
                    [
                        new("VolumeBar", TesseraTweenChannel.VolumeBarScale),
                        new("MediaC", TesseraTweenChannel.ClipWidth),
                        new("MediaC", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.CoreUi,
                    TesseraCoreUiLayoutSpec.WidthDip,
                    TesseraCoreUiLayoutSpec.VolumeHeightDip,
                    TesseraCoreUiLayoutSpec.InnerRowWidthDip,
                    TesseraCoreUiLayoutSpec.MediaHeightDip,
                    TesseraStackedLayoutKind.VerticalVolumeFirst,
                    SupportsStackedNativeTranslucency: false,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: (float)TesseraStackedPlacementSpec.CoreUiShellCornerRadiusDip,
                    MediaCornerRadiusDip: (float)TesseraStackedPlacementSpec.CoreUiShellCornerRadiusDip,
                    SupportsCoreUiMultiTile: true,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: 8f,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
                StyleIds.PlainText => new(
                    [
                        new("MediaB", TesseraTweenChannel.SlideOffset),
                        new("MediaB", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.PlainText,
                    TesseraStackedPlacementSpec.PlainTextWidthDip,
                    TesseraStackedPlacementSpec.PlainTextVolumeHeightDip,
                    TesseraStackedPlacementSpec.PlainTextWidthDip,
                    TesseraStackedPlacementSpec.PlainTextMediaHeightDip,
                    TesseraStackedLayoutKind.PlainTextColumn,
                    SupportsStackedNativeTranslucency: false,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: (float)TesseraStackedPlacementSpec.PlainTextShellCornerRadiusDip,
                    MediaCornerRadiusDip: (float)TesseraStackedPlacementSpec.PlainTextShellCornerRadiusDip,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: 4f,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
                StyleIds.Meter => new(
                    [
                        new("MediaB", TesseraTweenChannel.SlideOffset),
                        new("MediaC", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.Meter,
                    TesseraStackedPlacementSpec.MeterVolumeWidthDip,
                    TesseraStackedPlacementSpec.MeterVolumeHeightDip,
                    TesseraStackedPlacementSpec.MeterMediaWidthDip,
                    TesseraStackedPlacementSpec.MeterMediaHeightDip,
                    TesseraStackedLayoutKind.HorizontalMediaFirst,
                    SupportsStackedNativeTranslucency: true,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: TesseraStackedPlacementSpec.MeterVolumeCornerRadiusDip,
                    MediaCornerRadiusDip: TesseraStackedPlacementSpec.MeterMediaCornerRadiusDip,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: 16f,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
                StyleIds.FluentTopSplit => new(
                    [
                        new("MediaC", TesseraTweenChannel.ClipHeight),
                        new("MediaC", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.FluentTopSplit,
                    TesseraStackedPlacementSpec.FluentTopSplitVolumeWidthDip,
                    TesseraStackedPlacementSpec.FluentTopSplitVolumeHeightDip,
                    TesseraStackedPlacementSpec.FluentTopSplitMediaWidthDip,
                    TesseraStackedPlacementSpec.FluentTopSplitMediaHeightDip,
                    TesseraStackedLayoutKind.VerticalVolumeFirst,
                    SupportsStackedNativeTranslucency: true,
                    StackedGapDip: TesseraStackedPlacementSpec.SplitGapDip,
                    VolumeCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    MediaCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: TesseraStatusFlyoutPolicy.ChipCornerRadiusDip,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
                StyleIds.MaterialYou => new(
                    [
                        new("MediaB", TesseraTweenChannel.SlideOffset),
                        new("MediaC", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.MaterialYou,
                    TesseraFlyoutAnimatedTargetSpec.MaterialYouColumnWidthDip,
                    double.NaN,
                    TesseraFlyoutAnimatedTargetSpec.MaterialYouColumnWidthDip,
                    double.NaN,
                    TesseraStackedLayoutKind.VerticalVolumeFirst,
                    SupportsStackedNativeTranslucency: false,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    MediaCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: true,
                    StatusChipCornerRadiusDip: 24f,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: true),
                StyleIds.Radial => new(
                    [
                        new("VolumeC", TesseraTweenChannel.RingSweep),
                        new("MediaB", TesseraTweenChannel.SlideOffset),
                        new("MediaC", TesseraTweenChannel.ContentOpacity)
                    ],
                    TesseraFlyoutRevealKind.Radial,
                    TesseraStackedPlacementSpec.RadialVolumeWidthDip,
                    TesseraStackedPlacementSpec.RadialPanelHeightDip,
                    TesseraStackedPlacementSpec.RadialMediaWidthDip,
                    TesseraStackedPlacementSpec.RadialPanelHeightDip,
                    TesseraStackedLayoutKind.HorizontalRadial,
                    SupportsStackedNativeTranslucency: false,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: (float)TesseraStackedPlacementSpec.RadialShellCornerRadiusDip,
                    MediaCornerRadiusDip: (float)TesseraStackedPlacementSpec.RadialShellCornerRadiusDip,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: 10f,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
                StyleIds.FluentSplit => ResolveProfile(StyleIds.Meter) with
                {
                    VolumeWidthDip = TesseraFluentLayoutSpec.VolumeWidthDip,
                    VolumeHeightDip = TesseraFluentLayoutSpec.HeightDip,
                    MediaWidthDip = TesseraFluentLayoutSpec.MediaWidthDip,
                    MediaHeightDip = TesseraFluentLayoutSpec.HeightDip,
                    LayoutKind = TesseraStackedLayoutKind.HorizontalVolumeFirst,
                    StackedGapDip = TesseraStackedPlacementSpec.SplitGapDip,
                    VolumeCornerRadiusDip = TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    MediaCornerRadiusDip = TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    StatusChipCornerRadiusDip = TesseraStatusFlyoutPolicy.ChipCornerRadiusDip,
                },
                StyleIds.FluentTopShort => WithoutProgress(ResolveProfile(StyleIds.FluentTop)),
                StyleIds.FluentTopSplitShort => WithoutProgress(ResolveProfile(StyleIds.FluentTopSplit)),
                StyleIds.MeterWide => MeterBar(TesseraStackedPlacementSpec.MeterWideWidthDip, TesseraStackedPlacementSpec.MeterVolumeHeightDip, 18),
                StyleIds.MeterSquare => MeterBar(TesseraStackedPlacementSpec.MeterTileSizeDip, TesseraStackedPlacementSpec.MeterTileSizeDip, 24),
                StyleIds.MeterCircle => MeterBar(
                    TesseraStackedPlacementSpec.MeterTileSizeDip,
                    TesseraStackedPlacementSpec.MeterTileSizeDip,
                    (float)(TesseraStackedPlacementSpec.MeterTileSizeDip / 2)),
                _ => new(
                    [],
                    TesseraFlyoutRevealKind.None,
                    72,
                    TesseraFluentLayoutSpec.HeightDip,
                    double.NaN,
                    double.NaN,
                    TesseraStackedLayoutKind.VerticalVolumeFirst,
                    SupportsStackedNativeTranslucency: false,
                    StackedGapDip: TesseraStackedPlacementPolicy.VerticalGapDip,
                    VolumeCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    MediaCornerRadiusDip: TesseraNativeTranslucencyPolicy.SpikeCornerRadius,
                    SupportsCoreUiMultiTile: false,
                    PhaseTwoUsesInLayoutMedia: false,
                    StatusChipCornerRadiusDip: TesseraStatusFlyoutPolicy.ChipCornerRadiusDip,
                    NeedsStrokeBRegion: false,
                    RequiresMatteChrome: false),
            };
        }

        private static TesseraFlyoutStyleProfile WithoutProgress(TesseraFlyoutStyleProfile profile)
        {
            return profile with { MediaHeightDip = profile.MediaHeightDip - TesseraStackedPlacementSpec.FluentTopProgressHeightDip };
        }

        private static TesseraFlyoutStyleProfile MeterBar(double width, double height, float cornerRadius)
        {
            return ResolveProfile(StyleIds.Meter) with { VolumeWidthDip = width, VolumeHeightDip = height, VolumeCornerRadiusDip = cornerRadius };
        }

        public static bool HasChannel(string? styleId, TesseraTweenChannel channel)
        {
            foreach (TesseraTweenTarget target in ResolveAnimated(styleId))
            {
                if (target.Channel == channel)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool StyleSupportsPhase2(string? styleId)
        {
            return ResolveAnimated(styleId).Count > 0;
        }

        /// <summary>Pixel.inc media column lives in the volume HWND (Host does not stack Material You).</summary>
        public static bool StylePhase2UsesInLayoutMedia(string? styleId)
        {
            return ResolveProfile(styleId).PhaseTwoUsesInLayoutMedia;
        }

        /// <summary>
        /// Volume flyout may show media chrome (stacked HWND or in-layout column) exactly when the
        /// style animates a media meter. Derived, not restated (ADR-0001).
        /// </summary>
        public static bool StyleRequestsVolumeMediaChrome(string? styleId)
        {
            foreach (TesseraTweenTarget target in ResolveAnimated(styleId))
            {
                if (target.MeterId.StartsWith("Media", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
