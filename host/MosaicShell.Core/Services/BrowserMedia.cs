namespace MosaicShell.Core.Services
{
    public enum BrowserPlaybackState
    {
        Playing = 0,
        Paused = 1,
        Stopped = 2,
    }

    /// <summary>Like and dislike are one state, so a track is never both.</summary>
    public enum BrowserRating
    {
        None = 0,
        Liked = 1,
        Disliked = 2,
    }

    /// <summary>What the player behind a browser source can be asked to do. Declared per player, not per source.</summary>
    [Flags]
    public enum BrowserMediaCapabilities
    {
        None = 0,
        Rating = 1,
        Dislike = 2,
        Shuffle = 4,
        Repeat = 8,
    }

    /// <summary>The media a browser reports, independent of how it got to the Host.</summary>
    public sealed class BrowserPlayerSnapshot
    {
        public string Name { get; init; } = "";
        public string Title { get; init; } = "";
        public string Artist { get; init; } = "";
        public string Album { get; init; } = "";
        public BrowserPlaybackState State { get; init; }
        public double PositionSeconds { get; init; }
        public double DurationSeconds { get; init; }
        public byte[]? CoverPng { get; init; }
        public BrowserRating Rating { get; init; }
        public BrowserMediaCapabilities Capabilities { get; init; }

        public bool IsPlaying => State == BrowserPlaybackState.Playing;
    }

    /// <summary>
    /// A provider of browser media: title, artist, album and cover for whatever the browser is playing, plus the
    /// commands its capabilities allow. The composite media service depends on this and on nothing behind it.
    /// </summary>
    public interface IBrowserMediaSource : IDisposable
    {
        /// <summary>The player the source considers active, or null when nothing is playing.</summary>
        BrowserPlayerSnapshot? Active { get; }

        event EventHandler? Changed;

        /// <summary>Like or clear the like. Only called when the active player declares <see cref="BrowserMediaCapabilities.Rating"/>.</summary>
        Task SetLikedAsync(bool liked);

        /// <summary>Dislike or clear the dislike. Only called when the active player declares <see cref="BrowserMediaCapabilities.Dislike"/>.</summary>
        Task SetDislikedAsync(bool disliked);

        Task ToggleShuffleAsync();

        Task ToggleRepeatAsync();
    }

    /// <summary>How many browsers the Grout extension is connected from now, for Settings.</summary>
    public interface IBrowserConnectionStatus
    {
        int BrowserConnections { get; }
    }

    /// <summary>A browser paired with Grout, for Settings.</summary>
    public sealed record PairedBrowserInfo(string Id, string Browser, DateTimeOffset PairedAt, bool Connected)
    {
        public string PairedText => "Paired " + PairedAt.ToLocalTime().ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Where pairing stands, for Settings.</summary>
    /// <param name="Step">How far the attempt is.</param>
    /// <param name="Code">The code on show, in the steps that have one.</param>
    /// <param name="PortsBusy">Every port Grout looks on is taken by other programs.</param>
    /// <param name="NeedsPairingAgain">The browser of a Grout that connected just now with a pairing this copy does not have.</param>
    /// <param name="Browsers">Every paired browser.</param>
    public sealed record BrowserPairingState(
        BrowserBridge.BrowserPairingStep Step,
        string? Code,
        bool PortsBusy,
        string? NeedsPairingAgain,
        IReadOnlyList<PairedBrowserInfo> Browsers);

    /// <summary>Pairing with Grout, for a copy it reaches over the local connection. The person drives it from Settings.</summary>
    public interface IBrowserPairing
    {
        BrowserPairingState Pairing { get; }

        /// <summary>May come from any thread.</summary>
        event EventHandler? PairingChanged;

        void OpenPairing();

        void ConfirmPairing();

        void CancelPairing();

        void Forget(string id);
    }

    /// <summary>A media stack that may need pairing; null where Grout uses native messaging.</summary>
    public interface IBrowserPairingSource
    {
        IBrowserPairing? Pairing { get; }
    }

    /// <summary>One browser tab's player, with a key that stays the same for that tab.</summary>
    public sealed record BrowserTabPlayer(string Key, BrowserPlayerSnapshot Snapshot);

    /// <summary>A browser source that can list every tab it hears from, not only the one it considers active.</summary>
    public interface IBrowserPlayerList
    {
        IReadOnlyList<BrowserTabPlayer> Players { get; }
    }
}
