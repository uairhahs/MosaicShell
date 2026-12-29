using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Modules.Mixdeck
{
    /// <summary>Mixdeck's styles.</summary>
    public static class MixdeckLook
    {
        /// <summary>Upright faders side by side, as on a mixing desk.</summary>
        public const string Faders = "Faders";

        /// <summary>A large figure for the main volume over a fine line for each app.</summary>
        public const string Lines = "Lines";

        /// <summary>Accent lines with upright handles and one-colour icons.</summary>
        public const string Fluent = StyleIds.Fluent;

        /// <summary>White lines on the dimmed screen, without a card.</summary>
        public const string FullScreen = "FullScreen";

        public static bool IsKnown(string style)
        {
            return style is Faders or Lines or Fluent or FullScreen;
        }

        /// <summary>Chooses <paramref name="style"/>, with the corners and icons it is drawn with. Faders for one Mixdeck does not have.</summary>
        public static void Choose(MixdeckSettings settings, string style)
        {
            settings.Style = IsKnown(style) ? style : Faders;
            settings.Corner = settings.Style == Fluent ? 12 : MixdeckSettings.DefaultCorner;
            settings.ColourIcons = settings.Style is not (Fluent or FullScreen);
        }

        /// <summary>
        /// Gives a style Mixdeck no longer has the closest one, with the settings that made it different. Fluent was what
        /// every new file said, so it is not a choice to keep.
        /// </summary>
        public static void Replace(MixdeckSettings settings)
        {
            string saved = settings.Style;
            Choose(settings, saved is "Fluent10" or "Fluent11" ? Fluent : Faders);
            settings.Corner = saved switch
            {
                "Fluent10" or "Solid" => 4,
                "Rounded" => 28,
                _ => settings.Corner,
            };
            settings.Background = saved == "Solid" ? WidgetBackgrounds.Solid : settings.Background;
            settings.Light = settings.ColorScheme is "Light" or "Frost";
            settings.ColorScheme = null;
        }
    }
}
