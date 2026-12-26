using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Tessera
{
    public enum TesseraMediaMode
    {
        Fluent,
        GnomePill,
        MeterCard,
        CoreUiTiles,
        RadialSide
    }

    public static class TesseraMediaPanel
    {
        public static Control Create(TesseraFlyoutViewModel vm, TesseraMediaMode mode)
        {
            return mode switch
            {
                TesseraMediaMode.GnomePill => GnomePill(vm),
                TesseraMediaMode.MeterCard => MeterCard(vm),
                TesseraMediaMode.CoreUiTiles => CoreUiTiles(vm),
                TesseraMediaMode.RadialSide => RadialSide(vm),
                _ => Fluent(vm),
            };
        }

        /// <summary>
        /// Fluent's player in every arrangement: cover and names, then the progress when it is on, then the buttons. The
        /// size comes from the arrangement, the cover's side and the progress from the settings.
        /// </summary>
        private static Border Fluent(TesseraFlyoutViewModel vm)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(vm.StyleId);
            bool above = profile.RevealKind is TesseraFlyoutRevealKind.FluentTop or TesseraFlyoutRevealKind.FluentTopSplit;
            const double pad = 16;
            const double gap = 12;
            double artSize = above ? 72 : 60;
            double inner = profile.MediaWidthDip - (pad * 2);
            double textWidth = inner - artSize - gap;
            bool artRight = vm.Settings.ArtworkPlace == TesseraArtworkPlaces.Right;

            Border art = AlbumArt(vm, artSize);
            art.CornerRadius = new CornerRadius(8);
            TextBlock title = Text(vm.MediaTitle, 15, FontWeight.SemiBold, textWidth);
            TextBlock artist = Text(vm.MediaArtist, 12, FontWeight.Normal, textWidth, muted: true);
            artist.HorizontalAlignment = HorizontalAlignment.Left;
            StackPanel names = new()
            {
                Width = textWidth,
                Spacing = 3,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { TesseraMarqueeText.Wrap(title, textWidth, vm.AutoDismissMs), artist },
            };
            StackPanel top = new() { Orientation = Orientation.Horizontal, Spacing = gap };
            top.Children.AddRange(artRight ? [names, art] : [art, names]);

            StackPanel body = new()
            {
                Width = inner,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { top },
            };
            TesseraTrack? scrub = null;
            TextBlock? pos = null;
            TextBlock? dur = null;
            if (vm.ShowsProgress)
            {
                (StackPanel col, scrub, pos, dur) = ScrubberStacked(vm, inner);
                body.Children.Add(col);
            }

            MaterialIcon playIcon = PlayIcon(vm, 20);
            (StackPanel transport, MaterialIcon? likeIcon, MaterialIcon? dislikeIcon) =
                TransportRow(vm, playIcon, shuffleRepeat: true, spacing: 12, btnSize: 28);
            body.Children.Add(transport);
            TesseraLiveAmbient.RegisterMedia(vm, art, title, artist, scrub, pos, dur, playIcon, likeIcon, dislikeIcon);

            return new Border
            {
                Name = "TesseraMediaRoot",
                Width = profile.MediaWidthDip,
                Height = profile.MediaHeightDip,
                Background = Brushes.Transparent,
                Child = body,
            };
        }

        private static Control GnomePill(TesseraFlyoutViewModel vm)
        {
            bool stackedNativeTranslucency = TesseraStackedBuildContext.IsActive && TesseraGlass.UseNativeTranslucencyChrome;
            Border art = AlbumArt(vm, 36);
            art.CornerRadius = new CornerRadius(18);
            TextBlock title = Text(vm.MediaTitle, 13, FontWeight.SemiBold, 140);
            TextBlock artist = Text(vm.MediaArtist, 11, FontWeight.Normal, 140, muted: true);
            MaterialIcon playIcon = PlayIcon(vm, 16);
            Control prev = GlyphBtn(MaterialIconKind.SkipPrevious, () => _ = vm.PreviousAsync(), size: 32);
            Control play = GlyphBtn(playIcon, () => _ = vm.PlayPauseAsync(playIcon), size: 32, playStyle: true);
            Control next = GlyphBtn(MaterialIconKind.SkipNext, () => _ = vm.NextAsync(), size: 32);
            TesseraLiveAmbient.RegisterMedia(vm, art, title, artist, null, null, null, playIcon);
            StackPanel body = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    art,
                    new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Width = 140, Children = { TesseraMarqueeText.Wrap(title, 140, vm.AutoDismissMs), artist } },
                    prev,
                    play,
                    next
                }
            };

            return stackedNativeTranslucency
                ? TesseraGlassFinish.Over(
                    new Border
                    {
                        Width = TesseraStackedPlacementSpec.GnomeMediaWidthDip,
                        Height = TesseraStackedPlacementSpec.GnomeMediaHeightDip,
                        CornerRadius = new CornerRadius(TesseraStackedPlacementSpec.GnomePillCornerRadiusDip),
                        Background = Brushes.Transparent,
                        Padding = new Thickness(10, 8),
                        ClipToBounds = true,
                        Child = body
                    },
                    TesseraStackedPlacementSpec.GnomePillCornerRadiusDip)
                : TesseraChrome.Glass(body, 28, new Thickness(10, 8), w: 340);
        }

        private static Control MeterCard(TesseraFlyoutViewModel vm)
        {
            bool stacked = TesseraStackedBuildContext.IsActive;
            bool stackedNativeTranslucency = stacked && TesseraGlass.UseNativeTranslucencyChrome;
            int artSize = stacked
                ? (int)TesseraStackedPlacementSpec.MeterMediaArtDip
                : 120;
            Border art = AlbumArt(vm, artSize);
            art.HorizontalAlignment = HorizontalAlignment.Center;
            art.Margin = stacked
                ? new Thickness(0, 0, 0, TesseraStackedPlacementSpec.MeterMediaArtBottomMarginDip)
                : new Thickness(0, 8, 0, 8);
            TextBlock title = Text(vm.MediaTitle, 15, FontWeight.SemiBold, 160);
            Control titleDisplay = TesseraMarqueeText.Wrap(title, 160, vm.AutoDismissMs, centerWhenStatic: true);
            titleDisplay.Height = TesseraStackedPlacementSpec.MeterMediaTitleLineDip;
            TextBlock artist = Text(vm.MediaArtist, 12, FontWeight.Normal, 160, muted: true);
            artist.HorizontalAlignment = HorizontalAlignment.Center;
            artist.TextAlignment = TextAlignment.Center;
            artist.Height = TesseraStackedPlacementSpec.MeterMediaArtistLineDip;
            MaterialIcon playIcon = PlayIcon(vm);
            double transportBtn = stacked
                ? TesseraStackedPlacementSpec.MeterMediaTransportBtnDip
                : 32;
            (StackPanel? transport, MaterialIcon? _, MaterialIcon? _) = TransportRow(
                vm,
                playIcon,
                shuffleRepeat: false,
                spacing: stacked ? 16 : 20,
                btnSize: transportBtn);
            TesseraLiveAmbient.RegisterMedia(vm, art, title, artist, null, null, null, playIcon);

            Control body;
            if (stacked)
            {
                transport.HorizontalAlignment = HorizontalAlignment.Center;
                transport.Margin = new Thickness(0, TesseraStackedPlacementSpec.MeterMediaTransportTopMarginDip, 0, 0);
                StackPanel header = new()
                {
                    Width = TesseraStackedPlacementSpec.MeterMediaBodyWidthDip,
                    Spacing = TesseraStackedPlacementSpec.MeterMediaHeaderSpacingDip,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Children = { art, titleDisplay, artist }
                };
                DockPanel dock = new()
                {
                    Width = TesseraStackedPlacementSpec.MeterMediaBodyWidthDip,
                    LastChildFill = true,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                DockPanel.SetDock(transport, Dock.Bottom);
                dock.Children.Add(transport);
                dock.Children.Add(header);
                body = dock;
            }
            else
            {
                transport.Margin = new Thickness(0, 10, 0, 4);
                body = new StackPanel
                {
                    Width = TesseraStackedPlacementSpec.MeterMediaBodyWidthDip,
                    Children = { art, titleDisplay, artist, transport }
                };
            }

            if (TesseraGlass.SuppressInnerSkiaGlass)
            {
                Thickness pad = stacked
                    ? new Thickness(
                        TesseraStackedPlacementSpec.MeterMediaPadHorizontalDip,
                        TesseraStackedPlacementSpec.MeterMediaPadTopDip,
                        TesseraStackedPlacementSpec.MeterMediaPadHorizontalDip,
                        TesseraStackedPlacementSpec.MeterMediaPadBottomDip)
                    : new Thickness(14, 10);
                Border border = new()
                {
                    CornerRadius = new CornerRadius(16),
                    Background = stackedNativeTranslucency ? Brushes.Transparent : TesseraChrome.TileFace,
                    Padding = pad,
                    ClipToBounds = true,
                    Child = body
                };
                if (stacked)
                {
                    border.Width = TesseraStackedPlacementSpec.MeterMediaWidthDip;
                    border.Height = TesseraStackedPlacementSpec.MeterMediaHeightDip;
                }

                return stackedNativeTranslucency ? TesseraGlassFinish.Over(border, 16) : border;
            }

            return TesseraChrome.Glass(body, 16, new Thickness(14, 10));
        }

        private static StackPanel CoreUiTiles(TesseraFlyoutViewModel vm)
        {
            const double height = TesseraCoreUiLayoutSpec.MediaHeightDip;
            const double pad = 14;
            double playerWidth = TesseraCoreUiLayoutSpec.InnerRowWidthDip - height - TesseraCoreUiLayoutSpec.GapDip;
            double inner = playerWidth - (pad * 2);

            Border art = AlbumArt(vm, height);
            art.CornerRadius = new CornerRadius(TesseraCoreUiLayoutSpec.TileCornerRadiusDip);
            TextBlock title = Text(vm.MediaTitle, 16, FontWeight.SemiBold, inner);
            TextBlock artist = Text(vm.MediaArtist, 12, FontWeight.Normal, inner, muted: true);
            TesseraTrack scrub = Hairline(vm, inner);

            MaterialIcon playIcon = PlayIcon(vm, 22);
            playIcon.Foreground = TesseraPalette.OnAccentBrush;
            playIcon.HorizontalAlignment = HorizontalAlignment.Center;
            playIcon.VerticalAlignment = VerticalAlignment.Center;
            Border play = new()
            {
                Width = 52,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Child = playIcon,
            };
            IBrush accent = TesseraPalette.AccentBrush;
            TesseraChrome.WirePress(play, accent, new SolidColorBrush(TesseraPalette.LightenAccent(0.18)), () => _ = vm.PlayPauseAsync(playIcon));
            MaterialIcon likeIcon = CreateLikeIcon(16);
            List<Control> rating = [];
            MaterialIcon? dislikeIcon = AppendRatingButtons(vm, rating, likeIcon, 32);
            StackPanel buttons = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    play,
                    GlyphBtn(MaterialIconKind.SkipPrevious, () => _ = vm.PreviousAsync(), size: 32),
                    GlyphBtn(MaterialIconKind.SkipNext, () => _ = vm.NextAsync(), size: 32),
                },
            };
            buttons.Children.AddRange(rating);
            TesseraLiveAmbient.RegisterMedia(vm, art, title, artist, scrub, null, null, playIcon, likeIcon, dislikeIcon);

            StackPanel names = new()
            {
                Spacing = 2,
                VerticalAlignment = VerticalAlignment.Top,
                Children = { TesseraMarqueeText.Wrap(title, inner, vm.AutoDismissMs), artist },
            };
            buttons.VerticalAlignment = VerticalAlignment.Bottom;
            scrub.VerticalAlignment = VerticalAlignment.Center;
            scrub.Margin = new Thickness(0, 8, 0, 0);
            Border player = CoreUiTile(new Panel { Margin = new Thickness(pad), Children = { names, scrub, buttons } }, playerWidth, height);
            return new StackPanel
            {
                Name = "TesseraMediaRoot",
                Orientation = Orientation.Horizontal,
                Spacing = TesseraCoreUiLayoutSpec.GapDip,
                Children = { art, player },
            };
        }

        internal static Border CoreUiTile(Control child, double width, double height)
        {
            return new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(TesseraCoreUiLayoutSpec.TileCornerRadiusDip),
                ClipToBounds = true,
                Background = TesseraStylePalette.CoreUi.TileBrush,
                Child = child,
            };
        }

        private static StackPanel RadialSide(TesseraFlyoutViewModel vm)
        {
            const double inner = TesseraStackedPlacementSpec.RadialMediaBodyWidthDip;
            TextBlock title = Text(vm.MediaTitle, 17, FontWeight.SemiBold, inner);
            TextBlock artist = Text(vm.MediaArtist, 13, FontWeight.Normal, inner, muted: true);
            artist.HorizontalAlignment = HorizontalAlignment.Left;
            TextBlock time = Text(
                $"{TesseraChrome.FormatTime(vm.MediaPositionSeconds)} / {TesseraChrome.FormatTime(vm.MediaDurationSeconds)}",
                11,
                FontWeight.Normal,
                inner,
                muted: true);
            time.Name = "TesseraMediaPos";
            time.VerticalAlignment = VerticalAlignment.Center;
            TesseraTrack scrub = Hairline(vm, inner);
            MaterialIcon playIcon = PlayIcon(vm, 22);
            StackPanel buttons = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 6,
                Children =
                {
                    GlyphBtn(MaterialIconKind.SkipPrevious, () => _ = vm.PreviousAsync(), size: 32),
                    GlyphBtn(playIcon, () => _ = vm.PlayPauseAsync(playIcon), size: 32, playStyle: true),
                    GlyphBtn(MaterialIconKind.SkipNext, () => _ = vm.NextAsync(), size: 32),
                },
            };

            // The cover sits inside the ring, which another panel may own, so only the words open the app.
            Border cover = TesseraLiveAmbient.Current?.VolumeRing?.Cover ?? new Border { Width = 1, Height = 1 };
            TesseraLiveAmbient.RegisterMedia(vm, cover, title, artist, scrub, time, null, playIcon);
            return new StackPanel
            {
                Name = "TesseraMediaRoot",
                Width = inner,
                Margin = new Thickness(0, 0, TesseraStackedPlacementSpec.RadialMediaWidthDip - inner, 0),
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Children =
                {
                    TesseraMarqueeText.Wrap(title, inner, vm.AutoDismissMs),
                    artist,
                    scrub,
                    new Panel { Children = { time, buttons } },
                },
            };
        }

        /// <summary>A thin progress line without a thumb; it still seeks on a press.</summary>
        private static TesseraTrack Hairline(TesseraFlyoutViewModel vm, double width)
        {
            TesseraTrack track = new()
            {
                IsVertical = false,
                Width = width,
                Height = 18,
                TrackPad = 0,
                TrackThickness = 3,
                ShowThumb = false,
                Value = vm.MediaProgress,
            };
            track.ValueChanged += (_, v) => Seek(vm, v);
            return track;
        }

        private static void Seek(TesseraFlyoutViewModel vm, double progress)
        {
            double length = vm.Services.Media.Current?.DurationSeconds ?? vm.MediaDurationSeconds;
            if (length > 0)
            {
                _ = vm.SeekAsync(progress * length);
            }
        }

        private static (StackPanel Col, TesseraTrack Track, TextBlock Pos, TextBlock Dur) ScrubberStacked(
            TesseraFlyoutViewModel vm, double width)
        {
            TextBlock pos = Text(TesseraChrome.FormatTime(vm.MediaPositionSeconds), 10, FontWeight.SemiBold, 40, muted: true);
            TextBlock dur = Text(TesseraChrome.FormatTime(vm.MediaDurationSeconds), 10, FontWeight.SemiBold, 40, muted: true);
            TesseraTrack track = new() { IsVertical = false, Width = width, Height = 22, Value = vm.MediaProgress, TrackThickness = 3 };
            track.ValueChanged += (_, v) => Seek(vm, v);
            // In line with the ends of the track, which keeps room for its thumb.
            Grid times = new() { Width = width - 12, ColumnDefinitions = [with("*,*")] };
            pos.HorizontalAlignment = HorizontalAlignment.Left;
            dur.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(dur, 1);
            times.Children.Add(pos);
            times.Children.Add(dur);
            StackPanel col = new() { Spacing = 2, Children = { track, times } };
            return (col, track, pos, dur);
        }

        private static (StackPanel Row, MaterialIcon? LikeIcon, MaterialIcon? DislikeIcon) TransportRow(
            TesseraFlyoutViewModel vm, MaterialIcon playIcon, bool shuffleRepeat, double spacing, double btnSize = 32)
        {
            List<Control> kids = [];
            MaterialIcon? likeIcon = null;
            MaterialIcon? dislikeIcon = null;
            if (shuffleRepeat)
            {
                MaterialIcon shuffleIcon = new()
                {
                    Kind = MaterialIconKind.Shuffle,
                    Width = btnSize * 0.5,
                    Height = btnSize * 0.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255))
                };
                kids.Add(GlyphBtn(shuffleIcon, () => _ = vm.ToggleShuffleAsync(shuffleIcon), btnSize));
            }
            kids.Add(GlyphBtn(MaterialIconKind.SkipPrevious, () => _ = vm.PreviousAsync(), size: btnSize));
            kids.Add(GlyphBtn(playIcon, () => _ = vm.PlayPauseAsync(playIcon), size: btnSize, playStyle: true));
            kids.Add(GlyphBtn(MaterialIconKind.SkipNext, () => _ = vm.NextAsync(), size: btnSize));
            if (shuffleRepeat)
            {
                likeIcon = CreateLikeIcon(btnSize * 0.5);
                List<Control> ratingKids = [];
                dislikeIcon = AppendRatingButtons(vm, ratingKids, likeIcon, btnSize);
                MaterialIcon repeatIcon = new()
                {
                    Kind = MaterialIconKind.Repeat,
                    Width = btnSize * 0.5,
                    Height = btnSize * 0.5,
                    Foreground = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255))
                };
                for (int i = ratingKids.Count - 1; i >= 0; i--)
                {
                    kids.Insert(0, ratingKids[i]);
                }

                kids.Add(GlyphBtn(repeatIcon, () => _ = vm.ToggleRepeatAsync(repeatIcon), btnSize));
            }
            StackPanel sp = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = spacing
            };
            foreach (Control c in kids)
            {
                sp.Children.Add(c);
            }

            return (sp, likeIcon, dislikeIcon);
        }

        private static MaterialIcon CreateLikeIcon(double size, IBrush? foreground = null)
        {
            return new()
            {
                Kind = MaterialIconKind.HeartOutline,
                Width = size,
                Height = size,
                Foreground = foreground ?? TesseraPalette.FontBrush
            };
        }

        private static MaterialIcon CreateDislikeIcon(double size, IBrush? foreground = null)
        {
            return new()
            {
                Kind = MaterialIconKind.ThumbDownOutline,
                Width = size,
                Height = size,
                Foreground = foreground ?? TesseraPalette.FontBrush
            };
        }

        private static MaterialIcon? AppendRatingButtons(
            TesseraFlyoutViewModel vm,
            ICollection<Control> children,
            MaterialIcon likeIcon,
            double btnSize,
            IBrush? dislikeForeground = null)
        {
            children.Add(GlyphBtn(likeIcon, () => _ = vm.ToggleLikeAsync(likeIcon), btnSize));
            if (!vm.SupportsMediaDislike)
            {
                return null;
            }

            MaterialIcon dislikeIcon = CreateDislikeIcon(likeIcon.Width, dislikeForeground ?? likeIcon.Foreground);
            children.Add(GlyphBtn(dislikeIcon, () => _ = vm.ToggleDislikeAsync(dislikeIcon), btnSize));
            return dislikeIcon;
        }

        internal static void ApplyLikeIcon(MaterialIcon icon, int? likeRating)
        {
            bool liked = MediaLikePolicy.ShouldShowLikedHeart(likeRating);
            icon.Kind = liked ? MaterialIconKind.Heart : MaterialIconKind.HeartOutline;
            icon.Foreground = liked
                ? new SolidColorBrush(Color.FromRgb(255, 80, 100))
                : TesseraPalette.FontBrush;
        }

        internal static void ApplyDislikeIcon(MaterialIcon icon, int? likeRating)
        {
            bool disliked = MediaLikePolicy.ShouldShowDislikedThumb(likeRating);
            icon.Kind = disliked ? MaterialIconKind.ThumbDown : MaterialIconKind.ThumbDownOutline;
            icon.Foreground = disliked
                ? new SolidColorBrush(Color.FromRgb(160, 180, 220))
                : TesseraPalette.FontBrush;
        }

        private static MaterialIcon PlayIcon(TesseraFlyoutViewModel vm, double size = 20)
        {
            return new()
            {
                Kind = vm.IsPlaying ? MaterialIconKind.Pause : MaterialIconKind.Play,
                Width = size,
                Height = size,
                Foreground = TesseraPalette.FontBrush
            };
        }

        public static Border AlbumArt(TesseraFlyoutViewModel vm, double size)
        {
            Border border = new()
            {
                Name = "TesseraMediaArt",
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size > 70 ? 8 : 6),
                ClipToBounds = true,
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                Child = new MaterialIcon
                {
                    Kind = MaterialIconKind.Music,
                    Width = size * 0.4,
                    Height = size * 0.4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = TesseraPalette.FontMutedBrush
                }
            };
            ApplyArtToBorder(border, vm.ThumbnailPng);
            return border;
        }

        public static Bitmap? TryCreateBitmap(byte[]? bytes, int decodeWidth = 128)
        {
            if (bytes is null || bytes.Length < 32)
            {
                return null;
            }

            long span = MosaicShell.Host.Capabilities.TesseraFlyoutDiagnostics.BeginSpan();
            try
            {
                return TryCreateBitmapCore(bytes, decodeWidth);
            }
            finally
            {
                MosaicShell.Host.Capabilities.TesseraFlyoutDiagnostics.EndSpan(span, $"artDecode bytes={bytes.Length} width={decodeWidth}", thresholdMs: 0);
            }
        }

        private static Bitmap? TryCreateBitmapCore(byte[] bytes, int decodeWidth)
        {
            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), $"mosaic-art-{Guid.NewGuid():N}.img");
                File.WriteAllBytes(tmp, bytes);
                try
                {
                    using FileStream fs = File.OpenRead(tmp);
                    return Bitmap.DecodeToWidth(fs, Math.Max(32, decodeWidth));
                }
                finally
                {
                    try { File.Delete(tmp); } catch { /* ignore */ }
                }
            }
            catch { /* fall through */ }

            try
            {
                using MemoryStream ms = new(bytes, writable: false);
                return Bitmap.DecodeToWidth(ms, Math.Max(32, decodeWidth));
            }
            catch
            {
                try
                {
                    using MemoryStream ms = new(bytes, writable: false);
                    return new Bitmap(ms);
                }
                catch { return null; }
            }
        }

        public static void ApplyArtToBorder(Border border, byte[]? bytes, bool fillHost = false)
        {
            if (bytes is null || bytes.Length < 32)
            {
                return;
            }

            int sig = bytes.Length ^ (bytes.Length > 16 ? (bytes[8] << 8) | bytes[16] : 0);
            if (border.Tag is int prev && prev == sig && border.Child is Image)
            {
                return;
            }

            double size = !fillHost && border.Width > 1 && !double.IsNaN(border.Width)
                ? border.Width
                : fillHost ? 128 : 64;
            if (TryCreateBitmap(bytes, (int)size) is not { } bmp)
            {
                return;
            }

            border.Tag = sig;
            border.ClipToBounds = true;
            if (border.Child is Image img)
            {
                IImage? old = img.Source;
                img.Source = bmp;
                (old as IDisposable)?.Dispose();
                if (fillHost)
                {
                    img.Width = double.NaN;
                    img.Height = double.NaN;
                    img.HorizontalAlignment = HorizontalAlignment.Stretch;
                    img.VerticalAlignment = VerticalAlignment.Stretch;
                    img.Stretch = Stretch.UniformToFill;
                }
            }
            else
            {
                border.Background = Brushes.Transparent;
                border.Child = fillHost
                    ? new Image
                    {
                        Source = bmp,
                        Stretch = Stretch.UniformToFill,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    }
                    : new Image
                    {
                        Source = bmp,
                        Stretch = Stretch.UniformToFill,
                        Width = size,
                        Height = size
                    };
            }
        }

        private static Control GlyphBtn(MaterialIconKind kind, Action act, double size = 36)
        {
            MaterialIcon icon = new()
            {
                Kind = kind,
                Width = size * 0.55,
                Height = size * 0.55,
                Foreground = TesseraPalette.FontBrush
            };
            return GlyphBtn(icon, act, size);
        }

        private static Control GlyphBtn(MaterialIcon icon, Action act, double size = 36, bool playStyle = false)
        {
            return TesseraChrome.IconButton(icon, act, size, circularHighlight: !playStyle);
        }

        private static TextBlock Text(string text, double size, FontWeight weight, double maxWidth, bool muted = false)
        {
            return new()
            {
                Text = string.IsNullOrWhiteSpace(text) ? " " : text,
                FontSize = size,
                FontWeight = weight,
                Foreground = muted ? TesseraPalette.FontMutedBrush : TesseraPalette.FontBrush,
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
                MaxWidth = maxWidth,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
        }
    }
}
