using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>Host Fluent metrics: compact HUD (not full YourFlyouts media width).</summary>
    public static class TesseraFluentMetrics
    {
        public const double VolumeWidth = TesseraFluentLayoutSpec.VolumeWidthDip;
        public const double Height = TesseraFluentLayoutSpec.HeightDip;
        public const double MediaWidth = TesseraFluentLayoutSpec.MediaWidthDip;
        public const double Pad = TesseraFluentLayoutSpec.PadDip;
        /// <summary>Hard cap so media strip stays a small fraction of a typical display.</summary>
        public const double MaxShellWidth = TesseraFluentLayoutSpec.MaxShellWidthDip;
    }

}
