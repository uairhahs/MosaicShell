namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>Sizes of CoreUI: a volume tile over a square cover tile and the player's tile.</summary>
    public static class TesseraCoreUiLayoutSpec
    {
        public const double WidthDip = 400;
        public const double GapDip = 8;
        public const double VolumeHeightDip = 58;
        public const double MediaHeightDip = 144;
        public const double PadDip = GapDip;
        public const double TileCornerRadiusDip = 14;

        public static double InnerRowWidthDip => WidthDip - (2 * GapDip);

        public static double RestHeightDip =>
            PadDip + VolumeHeightDip + GapDip + MediaHeightDip + PadDip;
    }
}
