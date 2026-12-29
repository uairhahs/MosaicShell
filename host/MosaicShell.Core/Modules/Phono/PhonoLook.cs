using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Modules.Phono
{
    /// <summary>Phono's two styles, and how large each is.</summary>
    public static class PhonoLook
    {
        /// <summary>A small row: the cover beside the names, the progress and the buttons.</summary>
        public const string Compact = StyleIds.Compact;

        /// <summary>The cover fills the widget; pointing at it brings out the buttons.</summary>
        public const string Square = StyleIds.Square;

        /// <summary>Chooses <paramref name="style"/> and the corners it is drawn with. Compact for one Phono does not have.</summary>
        public static void Choose(PhonoSettings settings, string style)
        {
            bool square = Square.Equals(style, StringComparison.OrdinalIgnoreCase);
            settings.Style = square ? Square : Compact;
            settings.Corner = square ? 20 : PhonoSettings.DefaultCorner;
        }

        /// <summary>
        /// Gives a style Phono no longer has the closest of the two, with the setting that made it different. The rest
        /// had come to look like Compact.
        /// </summary>
        public static void Replace(PhonoSettings settings)
        {
            string saved = settings.Style;
            Choose(settings, saved is "BigCirc" or "DoubleCirc" or "Card" or StyleIds.Windows11 ? Square : saved);
            settings.RoundCover |= saved is "BigCirc" or "DoubleCirc";
            settings.CoverColors |= saved == "Blur";
            settings.Corner = saved == StyleIds.Windows11 ? 8 : settings.Corner;
        }

        /// <summary>The size at a scale of 100%.</summary>
        public static (double Width, double Height) Size(PhonoSettings settings)
        {
            return settings.Style != Square ? (372, 128) : settings.RoundCover ? (256, 312) : (256, 256);
        }

        public static int ScaleToFit(PhonoSettings settings, double width, double height)
        {
            return WidgetScale.ToFit(Size(settings), (width, height), PhonoSettings.MinScale, PhonoSettings.MaxScale);
        }
    }
}
