using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Phono;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tiles.Surfaces
{
    /// <summary>What is playing, as a small row or as the cover itself (<see cref="PhonoLook"/>).</summary>
    public sealed class PhonoTileView : Decorator, ICardTile
    {
        private const double Edge = 12;
        private const double CoverSide = 104;
        private const double RingSide = 228;

        private static readonly IBrush NoCoverFill = new SolidColorBrush(Colors.White, 0.09);

        /// <summary>Light enough for a cover's colours and for glass over a light desktop.</summary>
        private static readonly IBrush Muted = new SolidColorBrush(Color.FromRgb(0xDC, 0xD8, 0xEA));

        private readonly IMediaSessionService _media;
        private readonly ISystemAccent _systemAccent;
        private readonly Func<bool> _reducedMotion;
        private readonly EventHandler _onChanged;
        private PhonoSettings _settings;

        private readonly PhonoButton _previous;
        private readonly PhonoButton _play;
        private readonly PhonoButton _next;
        private readonly PhonoButton _like;
        private readonly PhonoButton _dislike;

        // Made again by Build for each look.
        private TextBlock _title = new();
        private TextBlock _artist = new();
        private Border _cover = new();
        private PhonoProgress _progress = new(ring: false);
        private Border? _card;
        private Control? _onPointing;
        private Control? _playing;
        private Control? _idle;
        private Control[] _opensApp = [];

        private byte[]? _picture;
        private Bitmap? _bitmap;
        private CoverPalette? _palette;
        private int _rating;

        public PhonoTileView(IMediaSessionService media, ISystemAccent systemAccent, Func<bool> reducedMotion)
        {
            _media = media;
            _systemAccent = systemAccent;
            _reducedMotion = reducedMotion;
            _settings = Load();
            // On glass, text smoothed for one background colour gets coloured edges.
            RenderOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
            _previous = new PhonoButton("Previous", MaterialIconKind.SkipPrevious, () => _ = _media.PreviousAsync());
            _play = new PhonoButton("Play", MaterialIconKind.Play, () => _ = _media.PlayPauseAsync());
            _next = new PhonoButton("Next", MaterialIconKind.SkipNext, () => _ = _media.NextAsync());
            _like = new PhonoButton("Like", MaterialIconKind.HeartOutline, Like);
            _dislike = new PhonoButton("Dislike", MaterialIconKind.ThumbDownOutline, Dislike);
            _onChanged = (_, _) => Dispatcher.UIThread.Post(Update);
            Build();
        }

        public double Corner => _settings.Corner * Scale;

        public event EventHandler? CornerChanged;

        public Size FullSize => NaturalSize * (_settings.Scale / 100.0);

        /// <summary>Phono never fades.</summary>
        public double Presence => 1;

        public event EventHandler? PresenceChanged
        {
            add { }
            remove { }
        }

        private bool IsSquare => _settings.Style == PhonoLook.Square;

        private Size NaturalSize
        {
            get
            {
                (double width, double height) = PhonoLook.Size(_settings);
                return new Size(width, height);
            }
        }

        /// <summary>The scale on screen, which is less than the chosen one where there is no room for it.</summary>
        private double Scale => DesiredSize.Width > 0 ? DesiredSize.Width / NaturalSize.Width : _settings.Scale / 100.0;

        public void FitTo(Size room)
        {
            _settings = Load();
            _settings.Scale = PhonoLook.ScaleToFit(_settings, room.Width, room.Height);
            InvalidateMeasure();
            ModuleSettingsStore.Save(ModuleIds.Phono, _settings);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            ModuleSettingsStore.Saved += OnSettingsSaved;
            _media.Changed += _onChanged;
            _media.ProgressChanged += _onChanged;
            Reload();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ModuleSettingsStore.Saved -= OnSettingsSaved;
            _media.Changed -= _onChanged;
            _media.ProgressChanged -= _onChanged;
            base.OnDetachedFromVisualTree(e);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            Size natural = NaturalSize;
            Size size = natural * Math.Min(
                _settings.Scale / 100.0,
                Math.Min(availableSize.Width / natural.Width, availableSize.Height / natural.Height));
            Child?.Measure(size);
            return size;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == IsPointerOverProperty || change.Property == IsKeyboardFocusWithinProperty)
            {
                Point();
            }
            else if (change.Property == BoundsProperty)
            {
                CornerChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private bool IsPlayingSomething => _media.Current?.Title is { Length: > 0 };

        private static PhonoSettings Load()
        {
            return ModuleSettingsStore.Load(ModuleIds.Phono, () => new PhonoSettings());
        }

        private void OnSettingsSaved(string moduleId)
        {
            if (moduleId == ModuleIds.Phono)
            {
                Dispatcher.UIThread.Post(Reload);
            }
        }

        private void Reload()
        {
            _settings = Load();
            Build();
            InvalidateMeasure();
            CornerChanged?.Invoke(this, EventArgs.Empty);
        }

        private void Build()
        {
            foreach (PhonoButton button in new[] { _previous, _play, _next, _like, _dislike })
            {
                _ = (button.Parent as Panel)?.Children.Remove(button);
            }

            _title = Text(IsSquare ? 18 : 16, FontWeight.SemiBold, Brushes.White);
            _artist = Text(13, FontWeight.Normal, Muted);
            _progress = new PhonoProgress(ring: IsSquare && _settings.RoundCover);
            (_card, _onPointing, _playing, _idle, _opensApp) = (null, null, null, null, []);
            Control drawing = !IsSquare ? CompactRow() : _settings.RoundCover ? RoundCard() : CoverCard();
            (drawing.Width, drawing.Height) = (NaturalSize.Width, NaturalSize.Height);
            foreach (Control part in _opensApp = [_title, _artist, .. _opensApp])
            {
                OpenAppOnClick.Attach(part, _media);
            }

            Child = new Viewbox { Stretch = Stretch.Uniform, Child = drawing };
            Point();
            Update();
        }

        private Border CompactRow()
        {
            _cover = CoverFrame(CoverSide, _settings.RoundCover ? CoverSide / 2 : Math.Max(_settings.Corner - 6, 2));
            _opensApp = [_cover];
            _previous.Resize(new Size(36, 36), 22);
            _next.Resize(new Size(36, 36), 22);
            _play.Resize(new Size(52, 36), 22);
            _like.Resize(new Size(36, 36), 20);
            _dislike.Resize(new Size(36, 36), 20);
            _like.HorizontalAlignment = _dislike.HorizontalAlignment = HorizontalAlignment.Stretch;
            _like.VerticalAlignment = _dislike.VerticalAlignment = VerticalAlignment.Center;
            _progress.Height = 4;
            _progress.VerticalAlignment = VerticalAlignment.Bottom;
            _progress.Margin = new Thickness(0, 0, 0, 44);
            StackPanel rating = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { _like, _dislike } };
            Panel side = new()
            {
                Margin = new Thickness(14, 0, 0, 0),
                Children =
                {
                    new StackPanel { VerticalAlignment = VerticalAlignment.Top, Children = { _title, _artist } },
                    _progress,
                    new Panel
                    {
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _play, _previous, _next } }, rating },
                    },
                },
            };
            Grid.SetColumn(side, 1);
            _card = new Border
            {
                Padding = new Thickness(Edge),
                Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { _cover, side } },
            };
            return _card;
        }

        /// <summary>The cover from edge to edge, with the names over its lower part.</summary>
        private Panel CoverCard()
        {
            _cover = CoverFrame(double.NaN, 0);
            // Short of the edges, which keep the pointer that shows they resize.
            Border middle = new() { Name = "Middle", Margin = new Thickness(Edge) };
            _opensApp = [middle];
            _progress.Height = 4;
            _progress.Margin = new Thickness(0, 10, 0, 0);
            _playing = new Panel
            {
                Children =
                {
                    _cover,
                    middle,
                    new Border { IsHitTestVisible = false, Background = Downward((0.42, 0), (0.88, 0.88)) },
                    ShownOnPointing(new Border { Background = Downward((0, 0.35), (0.45, 0.55), (1, 0.6)) }, buttonsAt: 88, NaturalSize),
                    new StackPanel
                    {
                        Margin = new Thickness(16),
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Children = { _title, _artist, _progress },
                    },
                },
            };
            _idle = NothingPlaying();
            return new Panel { Children = { _playing, _idle } };
        }

        /// <summary>A round cover inside a ring that shows the progress, over the names.</summary>
        private Border RoundCard()
        {
            const double cover = RingSide - 20;
            _cover = CoverFrame(cover, cover / 2);
            _opensApp = [_cover];
            _title.TextAlignment = TextAlignment.Center;
            _artist.TextAlignment = TextAlignment.Center;
            Panel disc = new()
            {
                Height = RingSide,
                Children = { _progress, _cover },
            };
            _playing = new Panel
            {
                Children =
                {
                    new StackPanel
                    {
                        Margin = new Thickness(14),
                        Children = { disc, new Border { Height = 12 }, _title, _artist },
                    },
                    ShownOnPointing(
                        new Border
                        {
                            Width = cover,
                            Height = cover,
                            CornerRadius = new CornerRadius(cover / 2),
                            Margin = new Thickness(0, 24, 0, 0),
                            VerticalAlignment = VerticalAlignment.Top,
                            Background = new SolidColorBrush(Color.FromRgb(12, 10, 24), 0.55),
                        },
                        buttonsAt: 98,
                        NaturalSize),
                },
            };
            _idle = NothingPlaying();
            _card = new Border { Child = new Panel { Children = { _playing, _idle } } };
            return _card;
        }

        /// <summary>The buttons over a cover, which appear with the pointer or the keyboard.</summary>
        private Panel ShownOnPointing(Border shade, double buttonsAt, Size size)
        {
            _previous.Resize(new Size(44, 44), 28);
            _next.Resize(new Size(44, 44), 28);
            _play.Resize(new Size(60, 60), 30);
            _like.Resize(new Size(36, 36), 22);
            _dislike.Resize(new Size(36, 36), 22);
            // In opposite corners: side by side they would cover a round cover's ring.
            _like.HorizontalAlignment = HorizontalAlignment.Right;
            _dislike.HorizontalAlignment = HorizontalAlignment.Left;
            _like.VerticalAlignment = _dislike.VerticalAlignment = VerticalAlignment.Top;
            shade.IsHitTestVisible = false;
            _onPointing = new Panel
            {
                Width = size.Width,
                Height = size.Height,
                Transitions = _reducedMotion()
                    ? null
                    : [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(160) }],
                Children =
                {
                    shade,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 14,
                        Margin = new Thickness(0, buttonsAt, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Top,
                        Children = { _previous, _play, _next },
                    },
                    new Panel { Margin = new Thickness(10), Children = { _dislike, _like } },
                },
            };
            return (Panel)_onPointing;
        }

        private static StackPanel NothingPlaying()
        {
            TextBlock text = Text(16, FontWeight.SemiBold, Brushes.White);
            text.Text = "Nothing playing";
            return new StackPanel
            {
                Spacing = 14,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { Note(56, new SolidColorBrush(Colors.White, 0.35)), text },
            };
        }

        private void Point()
        {
            if (_onPointing is not null)
            {
                bool shown = IsPointerOver || IsKeyboardFocusWithin;
                _onPointing.Opacity = shown ? 1 : 0;
                _onPointing.IsHitTestVisible = shown;
            }
        }

        private void Update()
        {
            MediaSessionInfo? now = _media.Current;
            bool playing = IsPlayingSomething;
            foreach (Control part in _opensApp)
            {
                // Otherwise a press is for moving the widget.
                part.IsHitTestVisible = playing;
            }

            _title.Text = playing ? now!.Title : "Nothing playing";
            _artist.Text = playing ? now!.Artist : "Play something and it shows here";
            _artist.IsVisible = (_settings.ShowArtist || !playing) && !string.IsNullOrEmpty(_artist.Text);
            ShowPicture(now?.ThumbnailPng);

            (Color accent, Color onAccent) = Colours();
            SolidColorBrush accentBrush = new(accent);
            bool isPlaying = now?.IsPlaying == true;
            _play.Show(isPlaying ? "Pause" : "Play", isPlaying ? MaterialIconKind.Pause : MaterialIconKind.Play, playing ? new SolidColorBrush(onAccent) : Muted);
            _play.Background = playing ? accentBrush : NoCoverFill;
            foreach (PhonoButton button in new[] { _previous, _play, _next })
            {
                button.IsEnabled = playing;
                button.Opacity = playing ? 1 : 0.6;
            }

            // Only where the player has them to press.
            _like.IsVisible = playing && now!.Capabilities.HasFlag(BrowserMediaCapabilities.Rating);
            _dislike.IsVisible = playing && now!.Capabilities.HasFlag(BrowserMediaCapabilities.Dislike);
            ShowRating(now?.LikeRating ?? MediaLikePolicy.Unrated, accentBrush);

            _progress.Accent = accentBrush;
            _progress.IsVisible = playing && _settings.ShowProgress && now!.DurationSeconds > 0;
            _progress.Passed = _progress.IsVisible ? Math.Clamp(now!.PositionSeconds / now.DurationSeconds, 0, 1) : 0;
            _ = _playing?.IsVisible = playing;
            _ = _idle?.IsVisible = !playing;
            bool isTinted = playing && _settings.CoverColors && _palette is not null;
            // Never null: an empty part of the card has to feel the pointer too.
            _ = _card?.Background = isTinted
                ? new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.3, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0.7, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(ColorOf(_palette!.First), 0), new GradientStop(ColorOf(_palette.Second), 0.8) },
                }
                : Brushes.Transparent;
        }

        private (Color Accent, Color OnAccent) Colours()
        {
            (byte _, byte r, byte g, byte b) = _systemAccent.Current;
            CoverColor accent = _settings.CoverColors && _palette is { } palette ? palette.Accent : new CoverColor(r, g, b);
            CoverColor ink = new(0x11, 0x11, 0x1B);
            CoverColor white = new(255, 255, 255);
            return (ColorOf(accent), ColorOf(accent.ContrastWith(ink) >= accent.ContrastWith(white) ? ink : white));
        }

        private void Like()
        {
            bool liked = !MediaLikePolicy.ShouldShowLikedHeart(_rating);
            // At once: the player's answer takes a moment.
            ShowRating(liked ? MediaLikePolicy.Liked : MediaLikePolicy.Unrated, new SolidColorBrush(Colours().Accent));
            _ = _media.ToggleLikeAsync(liked);
        }

        private void Dislike()
        {
            bool disliked = !MediaLikePolicy.ShouldShowDislikedThumb(_rating);
            ShowRating(disliked ? MediaLikePolicy.Disliked : MediaLikePolicy.Unrated, new SolidColorBrush(Colours().Accent));
            _ = _media.ToggleDislikeAsync(disliked);
        }

        /// <summary>One rating for both buttons, so choosing one lets go of the other, as the player does.</summary>
        private void ShowRating(int rating, IBrush accent)
        {
            _rating = rating;
            bool liked = MediaLikePolicy.ShouldShowLikedHeart(rating);
            bool disliked = MediaLikePolicy.ShouldShowDislikedThumb(rating);
            _dislike.Show(disliked ? "Remove dislike" : "Dislike", disliked ? MaterialIconKind.ThumbDown : MaterialIconKind.ThumbDownOutline, disliked ? accent : Brushes.White);
            _like.Show(liked ? "Remove like" : "Like", liked ? MaterialIconKind.Heart : MaterialIconKind.HeartOutline, liked ? accent : Brushes.White);
        }

        private void ShowPicture(byte[]? picture)
        {
            if (!ReferenceEquals(picture, _picture) && (picture is null || _picture is null || !picture.AsSpan().SequenceEqual(_picture)))
            {
                Bitmap? old = _bitmap;
                _bitmap = TesseraMediaPanel.TryCreateBitmap(picture, 640);
                _palette = picture is null || _bitmap is null ? null : PhonoCover.ReadPalette(picture);
                _cover.Background = null;
                old?.Dispose();
            }

            _picture = picture;
            if (_bitmap is null)
            {
                _cover.Background = IsSquare && !_settings.RoundCover
                    ? new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0.2, 0, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(0.6, 0.8, RelativeUnit.Relative),
                        GradientStops = { new GradientStop(Color.FromRgb(0x35, 0x50, 0x6A), 0), new GradientStop(Color.FromRgb(0x2A, 0x2A, 0x3C), 1) },
                    }
                    : NoCoverFill;
                _cover.Child ??= Note(IsSquare ? 84 : 42, IsSquare ? new SolidColorBrush(Colors.White, 0.45) : Muted);
            }
            else if (_cover.Background is not ImageBrush)
            {
                _cover.Background = new ImageBrush(_bitmap) { Stretch = Stretch.UniformToFill };
                _cover.Child = null;
            }
        }

        private static Color ColorOf(CoverColor color)
        {
            return Color.FromRgb(color.R, color.G, color.B);
        }

        private static Border CoverFrame(double side, double corner)
        {
            return new Border
            {
                Width = side,
                Height = side,
                CornerRadius = new CornerRadius(corner),
                HorizontalAlignment = double.IsNaN(side) ? HorizontalAlignment.Stretch : HorizontalAlignment.Center,
                VerticalAlignment = double.IsNaN(side) ? VerticalAlignment.Stretch : VerticalAlignment.Center,
            };
        }

        private static MaterialIcon Note(double size, IBrush colour)
        {
            return new MaterialIcon
            {
                Kind = MaterialIconKind.MusicNote,
                Width = size,
                Height = size,
                Foreground = colour,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        private static TextBlock Text(double size, FontWeight weight, IBrush colour)
        {
            return new TextBlock
            {
                FontSize = size,
                FontWeight = weight,
                Foreground = colour,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            };
        }

        private static LinearGradientBrush Downward(params (double At, double Strength)[] stops)
        {
            LinearGradientBrush brush = new()
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            };
            foreach ((double at, double strength) in stops)
            {
                brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(strength * 255), 12, 10, 24), at));
            }

            return brush;
        }
    }
}
