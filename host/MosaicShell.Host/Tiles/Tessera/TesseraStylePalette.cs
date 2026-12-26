using Avalonia.Media;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>Per-style shell/muted colors; accent comes from <see cref="TesseraPalette"/> (settings or system).</summary>
    internal static class TesseraStylePalette
    {
        public static class MaterialYou
        {
            public static Color Shell => Color.FromRgb(27, 27, 30);
            public static Color Secondary => Color.FromRgb(164, 171, 192);
            public static Color TrackInactive => Color.FromRgb(55, 55, 62);
            public static IBrush ShellBrush => new SolidColorBrush(Shell);
            public static IBrush AccentBrush => TesseraPalette.AccentBrush;
            public static IBrush SecondaryBrush => new SolidColorBrush(Secondary);
            public static IBrush TrackInactiveBrush => new SolidColorBrush(TrackInactive);
            public static IBrush OnAccentBrush => TesseraPalette.OnAccentBrush;
        }

        public static class CoreUi
        {
            /// <summary>A step up from the card, on glass and on a solid panel.</summary>
            public static IBrush TileBrush => new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
        }
    }

    /// <summary>M3 Expressive helpers for Pixel flyout.</summary>
    internal static class TesseraMaterialYouM3
    {
        public static void ApplyVolumeGlyphTone(MaterialIcon glyph, double volume, bool muted, double trackHeight = 0)
        {
            if (muted || volume <= 0.001)
            {
                glyph.Foreground = TesseraStylePalette.MaterialYou.SecondaryBrush;
                return;
            }

            double iconCenterFromBottom =
                TesseraStyleMetrics.MaterialYouTrackIconBottom + (TesseraStyleMetrics.MaterialYouTrackIconSize / 2.0);
            double trackH = trackHeight > 1 ? trackHeight : 160.0;
            double fillH = trackH * volume;
            glyph.Foreground = fillH >= iconCenterFromBottom - 2
                ? TesseraStylePalette.MaterialYou.OnAccentBrush
                : TesseraStylePalette.MaterialYou.SecondaryBrush;
        }
    }

    internal static class TesseraStyleMetrics
    {
        public const double MaterialYouColumnW = TesseraFlyoutAnimatedTargetSpec.MaterialYouColumnWidthDip;
        public const double MaterialYouColH = 154;
        public const double MaterialYouGap = 10;
        /// <summary>M3 icon button: 24dp icon, 40dp touch target (compact column).</summary>
        public const double MaterialYouIconSize = 24;
        public const double MaterialYouHitTarget = 40;
        public const double MaterialYouPlayW = 40;
        public const double MaterialYouPlayH = 48;
        /// <summary>M3 expressive inset track icon (m/l/xl scale).</summary>
        public const double MaterialYouTrackIconSize = 24;
        public const double MaterialYouTrackIconBottom = 10;
    }
}
