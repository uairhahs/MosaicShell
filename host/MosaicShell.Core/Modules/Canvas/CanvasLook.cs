using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Canvas
{
    /// <summary>Canvas's three styles.</summary>
    public static class CanvasLook
    {
        /// <summary>The last minute of the processor and the memory as fine lines.</summary>
        public const string Trend = "Trend";

        /// <summary>A quiet list of figures.</summary>
        public const string Text = "Text";

        /// <summary>Monospaced text on the wallpaper, with bars made of slashes.</summary>
        public const string Plain = "Plain";

        /// <summary>Chooses <paramref name="style"/> and the background it is drawn for. Trend for one Canvas does not have.</summary>
        public static void Choose(CanvasSettings settings, string style)
        {
            settings.Style = style is Text or Plain ? style : Trend;
            if (settings.Style == Plain)
            {
                settings.Background = WidgetBackgrounds.None;
            }
            else if (settings.Background == WidgetBackgrounds.None)
            {
                settings.Background = WidgetBackgrounds.Native;
            }
        }

        /// <summary>Gives a style Canvas no longer has Trend in its place, small if it was the small one.</summary>
        public static void Replace(CanvasSettings settings)
        {
            settings.Compact |= settings.Style == "Compact";
            settings.Style = Trend;
        }
    }
}
