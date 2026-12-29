namespace MosaicShell.Core.Modules.Widgets
{
    public static class WidgetScale
    {
        /// <summary>The limits of the widgets on cards, whose text has to stay readable.</summary>
        public const int CardMin = 50;
        public const int CardMax = 400;
        public const int CardMaxCorner = 40;

        /// <summary>The scale in percent, within its limits, at which a drawing of <paramref name="full"/> just fits <paramref name="room"/>.</summary>
        public static int ToFit((double Width, double Height) full, (double Width, double Height) room, int min, int max)
        {
            double fit = Math.Min(room.Width / full.Width, room.Height / full.Height);
            return (int)Math.Clamp(Math.Round(fit * 100), min, max);
        }
    }
}
