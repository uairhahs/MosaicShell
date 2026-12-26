using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Chrono
{
    /// <summary>Where a clock's hands point, in degrees clockwise from twelve.</summary>
    public readonly record struct ChronoHands(double Hour, double Minute, double Second);

    /// <summary>The size of Chrono's drawing, how far its moving parts are, and when it has to be drawn again.</summary>
    public static class ChronoLayout
    {
        /// <summary>The size on screen of one unit of a style's drawing at a scale of 100%.</summary>
        public const double PixelsPerUnit = 0.6;

        private const int FrameMs = 33;
        private const int SecondMs = 1000;

        /// <summary>The drawing's size in its own units.</summary>
        public static (double Width, double Height) Units(ChronoSettings settings)
        {
            const double RoomForDigits = 90;
            const double ArcOverDateHeight = 545;
            ChronoPreset preset = ChronoPreset.For(settings.Style);
            double height = preset.Id switch
            {
                "Arc" when settings.RingAround == ChronoRings.Date => ArcOverDateHeight,
                "Graph" when settings.Digits == ChronoDigits.Below => preset.Height + RoomForDigits,
                _ => preset.Height,
            };
            return preset.Turns && !settings.Upright
                ? (preset.Height, preset.Width)
                : (preset.Width
                    + (preset.HasSeconds && settings.ShowSeconds ? preset.SecondsWidth : 0), height);
        }

        /// <summary>The drawing's size at a scale of 100%.</summary>
        public static (double Width, double Height) Size(ChronoSettings settings)
        {
            (double width, double height) = Units(settings);
            return (width * PixelsPerUnit, height * PixelsPerUnit);
        }

        /// <summary>The <see cref="ChronoSettings.Scale"/> at which the drawing just fits a box of this size.</summary>
        public static int ScaleToFit(ChronoSettings settings, double width, double height)
        {
            return WidgetScale.ToFit(Size(settings), (width, height), ChronoSettings.MinScale, ChronoSettings.MaxScale);
        }

        /// <summary>How much of the current minute has passed, from 0 to 1.</summary>
        public static double MinutePassed(DateTime now, bool smooth)
        {
            return (now.Second + (smooth ? now.Millisecond / 1000.0 : 0)) / 60;
        }

        /// <summary>How much of the current hour has passed, from 0 to 1, in whole minutes.</summary>
        public static double HourPassed(DateTime now)
        {
            return now.Minute / 60.0;
        }

        public static ChronoHands Hands(DateTime now, bool smooth)
        {
            return new((now.Hour % 12 * 30) + (now.Minute / 2.0), now.Minute * 6, MinutePassed(now, smooth) * 360);
        }

        public static bool IsSmooth(ChronoSettings settings, bool reducedMotion)
        {
            return settings.SmoothMotion && !reducedMotion && Moves(settings);
        }

        /// <summary>A clock whose moving part is its seconds stands still without them.</summary>
        private static bool Moves(ChronoSettings settings)
        {
            ChronoPreset preset = ChronoPreset.For(settings.Style);
            return preset.Moves && (!preset.HasSeconds || settings.ShowSeconds);
        }

        /// <summary>How long until the clock should be looked at again: the next frame, or just after the next second.</summary>
        public static int WaitMs(ChronoSettings settings, DateTime now, bool reducedMotion)
        {
            const int PastTheSecond = 5;
            return IsSmooth(settings, reducedMotion) ? FrameMs : SecondMs - now.Millisecond + PastTheSecond;
        }

        /// <summary>Whether the clock drawn at <paramref name="before"/> would come out the same now.</summary>
        public static bool LooksTheSame(ChronoSettings settings, DateTime before, DateTime now)
        {
            ChronoPreset preset = ChronoPreset.For(settings.Style);
            return !Moves(settings)
                && before.Ticks / TimeSpan.TicksPerMinute == now.Ticks / TimeSpan.TicksPerMinute
                && (!preset.HasSeconds || !settings.ShowSeconds || before.Second == now.Second);
        }
    }
}
