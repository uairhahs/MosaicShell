using Avalonia.Media;
using Avalonia.Media.Imaging;
using Material.Icons;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>A player's buttons, for a tile to place where it likes.</summary>
    internal sealed class PlayerButtons
    {
        private readonly IMediaSessionService _media;
        private IBrush _accent = Brushes.White;
        private IBrush _ink = Brushes.White;
        private int _rating;

        public PlayerButtons(IMediaSessionService media)
        {
            _media = media;
            Previous = new PhonoButton("Previous", MaterialIconKind.SkipPrevious, () => _ = media.PreviousAsync());
            Play = new PhonoButton("Play", MaterialIconKind.Play, () => _ = media.PlayPauseAsync());
            Next = new PhonoButton("Next", MaterialIconKind.SkipNext, () => _ = media.NextAsync());
            Like = new PhonoButton("Like", MaterialIconKind.HeartOutline, ToggleLike);
            Dislike = new PhonoButton("Dislike", MaterialIconKind.ThumbDownOutline, ToggleDislike);
            All = [Previous, Play, Next, Like, Dislike];
        }

        public PhonoButton Previous { get; }

        public PhonoButton Play { get; }

        public PhonoButton Next { get; }

        public PhonoButton Like { get; }

        public PhonoButton Dislike { get; }

        public IReadOnlyList<PhonoButton> All { get; }

        /// <summary>Shows how things are with <paramref name="now"/>, or that nothing plays.</summary>
        /// <param name="now">What is playing, or null.</param>
        /// <param name="accent">For a chosen rating.</param>
        /// <param name="ink">For the rest.</param>
        /// <param name="play">For the play button, which may be on a fill of its own.</param>
        public void Show(MediaSessionInfo? now, IBrush accent, IBrush ink, IBrush play)
        {
            (_accent, _ink) = (accent, ink);
            bool isPlaying = now?.IsPlaying == true;
            Previous.Show("Previous", MaterialIconKind.SkipPrevious, ink);
            Next.Show("Next", MaterialIconKind.SkipNext, ink);
            Play.Show(isPlaying ? "Pause" : "Play", isPlaying ? MaterialIconKind.Pause : MaterialIconKind.Play, play);
            foreach (PhonoButton button in new[] { Previous, Play, Next })
            {
                button.IsEnabled = now is not null;
                button.Opacity = now is not null ? 1 : 0.6;
            }

            // Only where the player has them to press.
            Like.IsVisible = now?.Capabilities.HasFlag(BrowserMediaCapabilities.Rating) == true;
            Dislike.IsVisible = now?.Capabilities.HasFlag(BrowserMediaCapabilities.Dislike) == true;
            ShowRating(now?.LikeRating ?? MediaLikePolicy.Unrated);
        }

        private void ToggleLike()
        {
            bool liked = !MediaLikePolicy.ShouldShowLikedHeart(_rating);
            // At once: the player's answer takes a moment.
            ShowRating(liked ? MediaLikePolicy.Liked : MediaLikePolicy.Unrated);
            _ = _media.ToggleLikeAsync(liked);
        }

        private void ToggleDislike()
        {
            bool disliked = !MediaLikePolicy.ShouldShowDislikedThumb(_rating);
            ShowRating(disliked ? MediaLikePolicy.Disliked : MediaLikePolicy.Unrated);
            _ = _media.ToggleDislikeAsync(disliked);
        }

        /// <summary>One rating for both buttons, so choosing one lets go of the other, as the player does.</summary>
        private void ShowRating(int rating)
        {
            _rating = rating;
            bool liked = MediaLikePolicy.ShouldShowLikedHeart(rating);
            bool disliked = MediaLikePolicy.ShouldShowDislikedThumb(rating);
            Dislike.Show(disliked ? "Remove dislike" : "Dislike", disliked ? MaterialIconKind.ThumbDown : MaterialIconKind.ThumbDownOutline, disliked ? _accent : _ink);
            Like.Show(liked ? "Remove like" : "Like", liked ? MaterialIconKind.Heart : MaterialIconKind.HeartOutline, liked ? _accent : _ink);
        }
    }

    /// <summary>The playing track's cover, read again only when it is another one.</summary>
    internal sealed class CoverArt
    {
        private const int Side = 640;
        private byte[]? _source;

        /// <summary>Null when there is none, or it is not a picture.</summary>
        public Bitmap? Picture { get; private set; }

        /// <summary>Takes the cover as it is now. True when it is another one; <paramref name="letGo"/> then runs before the old one goes.</summary>
        public bool Take(byte[]? source, Action letGo)
        {
            bool same = ReferenceEquals(source, _source) || (source is not null && _source is not null && source.AsSpan().SequenceEqual(_source));
            _source = source;
            if (same)
            {
                return false;
            }

            letGo();
            Picture?.Dispose();
            Picture = TesseraMediaPanel.TryCreateBitmap(source, Side);
            return true;
        }
    }
}
