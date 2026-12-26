namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>
    /// DIP metrics for H3 stacked panel placement. Mirrors single-HWND Tessera layout spacing
    /// from signed reference shots under <c>.github/res/Tessera</c>.
    /// </summary>
    public static class TesseraStackedPlacementSpec
    {
        public const double MeterMediaWidthDip = 220;
        public const double MeterVolumeWidthDip = 28;
        /// <summary>Volume pill height; media card is taller per reference.</summary>
        public const double MeterVolumeHeightDip = 200;
        /// <summary>
        /// Tall enough for the card's content, so transport glyphs are not clipped.
        /// </summary>
        public const double MeterMediaHeightDip = 236;
        public const float MeterVolumeCornerRadiusDip = 14f;
        public const float MeterMediaCornerRadiusDip = 16f;
        public const double MeterMediaArtDip = 120;
        public const double MeterMediaArtBottomMarginDip = 4;
        public const double MeterMediaHeaderSpacingDip = 2;
        public const double MeterMediaTitleLineDip = 20;
        public const double MeterMediaArtistLineDip = 16;
        public const double MeterMediaTransportBtnDip = 28;
        public const double MeterMediaTransportTopMarginDip = 8;
        public const double MeterMediaBodyWidthDip = 192;
        public const double MeterMediaPadHorizontalDip = 14;
        public const double MeterMediaPadTopDip = 10;
        public const double MeterMediaPadBottomDip = 14;

        public const float GnomePillCornerRadiusDip = 28f;

        public const double GnomeGapDip = 10;
        public const double GnomeMediaWidthDip = 340;
        public const double GnomeVolumeWidthDip = 240;
        public const double GnomeMediaHeightDip = 64;
        public const double GnomeVolumeHeightDip = 48;

        public const double PlainTextWidthDip = 340;
        public const double PlainTextGapDip = 4;
        public const double PlainTextVolumeHeightDip = 116;
        public const double PlainTextMediaHeightDip = 110;

        /// <summary>Fluent and Meter as two cards.</summary>
        public const double SplitGapDip = 12;

        public const double MeterWideWidthDip = 64;
        public const double MeterTileSizeDip = 160;

        /// <summary>What Fluent's player loses in height without its progress bar and times.</summary>
        public const double FluentTopProgressHeightDip = 44;

        public const double FluentTopSplitVolumeWidthDip = 320;
        public const double FluentTopSplitMediaWidthDip = 320;
        public const double FluentTopSplitVolumeHeightDip = 52;
        /// <summary>Room for the whole card; 120 clipped the transport row.</summary>
        public const double FluentTopSplitMediaHeightDip = 190;

        public const double FluentTopWidthDip = 320;
        public const double FluentTopGapDip = 0;
        public const double FluentTopVolumeHeightDip = 50;
        /// <summary>Header + title/artist row, scrubber, and transport row need slightly more than
        /// 175 to avoid clipping the position/duration line under the scrubber; 195 gives headroom.</summary>
        public const double FluentTopMediaHeightDip = 195;
        public const double FluentTopPadDip = 15;
        public const double FluentTopCornerRadiusDip = 12;

        /// <summary>
        /// Outer card radius of the single-shell styles whose card is not the generic 12 dip. The
        /// Host layouts draw with these and the HWND region clips with them, so the two cannot
        /// disagree (a region radius smaller than the card left acrylic visible in the corners;
        /// a larger one cut CoreUI's card edge into a faint outline).
        /// </summary>
        public const double CoreUiShellCornerRadiusDip = 20;

        public const double RadialShellCornerRadiusDip = 24;

        public const double PlainTextShellCornerRadiusDip = 16;

        public const double RadialClusterWidthDip = RadialVolumeWidthDip + RadialColumnGapDip + RadialMediaWidthDip;
        public const double RadialColumnGapDip = 4;
        public const double RadialVolumeWidthDip = RadialPanelHeightDip;
        public const double RadialMediaWidthDip = 240;
        /// <summary>The player beside the ring; the rest is its right margin.</summary>
        public const double RadialMediaBodyWidthDip = 218;
        public const double RadialPanelHeightDip = 162;
    }
}
