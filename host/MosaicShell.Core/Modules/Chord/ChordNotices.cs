using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Chord
{
    /// <summary>Where a shortcut says what it opened, as saved in <see cref="ChordSettings.Notice"/>.</summary>
    public static class ChordNotices
    {
        /// <summary>A card that rises from the bottom edge.</summary>
        public const string Bottom = "Bottom";

        /// <summary>A large name in the middle of the dimmed screen.</summary>
        public const string Centre = "Centre";

        /// <summary>A tab that slides in from the left edge.</summary>
        public const string Side = "Side";

        /// <summary>Only when something could not be opened.</summary>
        public const string None = "None";
    }

    /// <summary>What a shortcut opened.</summary>
    /// <param name="Name">The action's name.</param>
    /// <param name="Target">What it opens, for its icon.</param>
    /// <param name="Place">One of <see cref="ChordNotices"/>.</param>
    /// <param name="Opened">False when it did not start.</param>
    public sealed record LaunchNotice(string Name, string Target, string Place, bool Opened);
}
