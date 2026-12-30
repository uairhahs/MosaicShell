using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Slate
{
    /// <summary>
    /// The look a Slate style starts with. Choosing a style fills these settings in; each can then be changed. The styles
    /// follow the original's (see the credit in <c>Tiles/Slate/README.md</c>).
    /// </summary>
    public sealed record SlatePreset(
        string Style,
        string FirstLine,
        string SecondLine,
        string AccentColor,
        string BackgroundColor,
        int BackgroundStrength)
    {
        internal static readonly SlatePreset[] All =
        [
            new(SlateStyles.Base, SlateLines.Date, SlateLines.None, "#FFFFFF", "#121212", 78),
            new(SlateStyles.String, SlateLines.Idle, SlateLines.None, "#FFFFFF", "#101014", 94),
            new(SlateStyles.CoreUI, SlateLines.Greeting, SlateLines.Time, "#67B8E7", "#11111B", 92),
            new(SlateStyles.Picture, SlateLines.Time, SlateLines.Date, "#FFFFFF", "#000000", 35),
        ];

        /// <summary>The preset of <paramref name="style"/>; Base for a style Slate does not have.</summary>
        public static SlatePreset For(string style)
        {
            return All.FirstOrDefault(p => p.Style.Equals(style, StringComparison.OrdinalIgnoreCase)) ?? All[0];
        }

        public void ApplyTo(SlateSettings settings)
        {
            settings.Style = Style;
            settings.FirstLine = FirstLine;
            settings.SecondLine = SecondLine;
            settings.AccentColor = AccentColor;
            settings.TextColor = SlateSettings.DefaultTextColor;
            settings.BackgroundColor = BackgroundColor;
            settings.BackgroundStrength = BackgroundStrength;
        }
    }

    public static class SlateStyles
    {
        public const string Base = Styles.StyleIds.Base;
        public const string String = "String";
        public const string CoreUI = Styles.StyleIds.CoreUI;
        public const string Picture = "Picture";

        /// <summary>The saved name before this version for <see cref="Picture"/>.</summary>
        internal const string LegacyPicture = "CustomPaper";

        /// <summary>A style that is now Base with the time on one line.</summary>
        internal const string DroppedNinety = "Ninety";

        /// <summary>True for the styles whose main drawing is the time itself.</summary>
        public static bool IsClock(string style)
        {
            return style is Base or String;
        }

        /// <summary>True for the styles that show the user's picture.</summary>
        public static bool ShowsPicture(string style)
        {
            return style is Picture or CoreUI or String;
        }
    }

    public static class SlateClockLayouts
    {
        public const string Stacked = "Stacked";
        public const string OneLine = "OneLine";
    }

    public static class SlateClockWeights
    {
        /// <summary>A bold hour and light minutes.</summary>
        public const string Mixed = "Mixed";
        public const string Light = "Light";
        public const string Bold = "Bold";
    }

    public static class SlateClockPlaces
    {
        public const string Centre = "Centre";
        public const string TopLeft = "TopLeft";
        public const string TopRight = "TopRight";
        public const string BottomLeft = "BottomLeft";
        public const string BottomRight = "BottomRight";
    }
}
