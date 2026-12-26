using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Modules.Tessera
{
    /// <summary>Where Fluent puts the volume slider.</summary>
    public static class TesseraVolumePlaces
    {
        public const string Beside = "Beside";
        public const string Above = "Above";
    }

    /// <summary>Which side of the title Fluent puts the cover on.</summary>
    public static class TesseraArtworkPlaces
    {
        public const string Left = "Left";
        public const string Right = "Right";
    }

    /// <summary>The shape of Meter's volume bar.</summary>
    public static class TesseraBarShapes
    {
        public const string Pill = "Pill";
        public const string Wide = "Wide";
        public const string Square = "Square";
        public const string Circle = "Circle";
    }

    /// <summary>
    /// The arrangement a style and its settings give. A flyout request names the arrangement, not the style, so sizes,
    /// motion and window regions follow the settings through <see cref="TesseraFlyoutTweenTargetCatalog"/>.
    /// </summary>
    public static class TesseraLook
    {
        public static string LayoutFor(TesseraSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            string style = StyleIds.Normalize(settings.Style);
            return style switch
            {
                StyleIds.Fluent when settings.VolumePlace == TesseraVolumePlaces.Above => (settings.SplitPanels, settings.ShowProgress) switch
                {
                    (false, true) => StyleIds.FluentTop,
                    (false, false) => StyleIds.FluentTopShort,
                    (true, true) => StyleIds.FluentTopSplit,
                    (true, false) => StyleIds.FluentTopSplitShort,
                },
                StyleIds.Fluent when settings.SplitPanels => StyleIds.FluentSplit,
                StyleIds.Meter => settings.BarShape switch
                {
                    TesseraBarShapes.Wide => StyleIds.MeterWide,
                    TesseraBarShapes.Square => StyleIds.MeterSquare,
                    TesseraBarShapes.Circle => StyleIds.MeterCircle,
                    _ => StyleIds.Meter,
                },
                _ => style,
            };
        }

        /// <summary>Gives <paramref name="settings"/> the style that replaced a dropped one, set up to look like it.</summary>
        internal static void Replace(TesseraSettings settings)
        {
            string saved = StyleIds.Normalize(settings.Style);
            switch (saved)
            {
                case StyleIds.Windows11:
                case StyleIds.ModernFlyouts:
                case StyleIds.Compact:
                    settings.Style = StyleIds.Fluent;
                    settings.VolumePlace = TesseraVolumePlaces.Above;
                    settings.SplitPanels = saved != StyleIds.Windows11;
                    settings.ShowProgress = saved != StyleIds.Compact;
                    settings.ArtworkPlace = saved == StyleIds.Compact ? TesseraArtworkPlaces.Left : TesseraArtworkPlaces.Right;
                    break;
                case StyleIds.Square:
                    settings.Style = StyleIds.Meter;
                    settings.BarShape = TesseraBarShapes.Square;
                    settings.ShowMediaStripOnVolume = false;
                    break;
                default:
                    settings.Style = StyleCatalog.IdsFor("Tessera").Contains(saved) ? saved : StyleIds.Fluent;
                    break;
            }
        }
    }
}
