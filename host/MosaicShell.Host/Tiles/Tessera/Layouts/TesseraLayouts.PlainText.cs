using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    internal static partial class TesseraLayouts
    {
        private const double PlainTextPad = 20;
        private const double PlainTextInner = TesseraStackedPlacementSpec.PlainTextWidthDip - (PlainTextPad * 2);

        /// <summary>Words and one hairline: a large number for the level, the track under it, and words for buttons.</summary>
        public static Control PlainText(TesseraFlyoutViewModel vm)
        {
            const double corner = TesseraStackedPlacementSpec.PlainTextShellCornerRadiusDip;
            if (IsStatus(vm))
            {
                return StatusChip(vm, corner);
            }

            static Control Card(Control body)
            {
                return TesseraChrome.Glass(body, corner, new Thickness(PlainTextPad, 12, PlainTextPad, 16), w: TesseraStackedPlacementSpec.PlainTextWidthDip);
            }

            Control? stacked = TesseraStackedBuildContext.TryCreatePanel(
                vm, buildVolume: PlainTextVolume, buildMedia: PlainTextPlayer, wrapVolume: Card, wrapMedia: Card);
            if (stacked is not null)
            {
                return stacked;
            }

            Control body = PlainTextVolume(vm);
            if (vm.ShowMediaStrip)
            {
                body = new StackPanel
                {
                    Spacing = 16,
                    Children = { body, TesseraRevealHostFactory.WrapMediaFromCatalog(vm, PlainTextPlayer(vm)) },
                };
            }

            return Card(body);
        }

        private static StackPanel PlainTextVolume(TesseraFlyoutViewModel vm)
        {
            TextBlock percent = VolumePercentLabel(vm, 52);
            percent.FontWeight = FontWeight.Light;
            percent.HorizontalAlignment = HorizontalAlignment.Left;
            TextBlock name = TesseraChrome.Label(FlyoutKinds.Is(vm.Kind, FlyoutKinds.Brightness) ? "Brightness" : "Volume", 13, muted: true);
            name.HorizontalAlignment = HorizontalAlignment.Right;
            name.VerticalAlignment = VerticalAlignment.Bottom;
            name.Margin = new Thickness(0, 0, 0, 12);

            TesseraTrack track = new()
            {
                IsVertical = false,
                Width = PlainTextInner,
                Height = 16,
                TrackPad = 0,
                TrackThickness = 2,
                ShowThumb = false,
                Value = vm.PrimaryValue,
                Name = "TesseraTrack",
            };
            track.ValueChanged += (_, v) => vm.ApplyPrimary(v);
            TesseraLiveAmbient.RegisterVolume(track, percent, null);

            StackPanel column = new()
            {
                Width = PlainTextInner,
                Background = Brushes.Transparent,
                Children = { new Panel { Children = { percent, name } }, track },
            };
            BindWheel(column, vm);
            return column;
        }

        private static StackPanel PlainTextPlayer(TesseraFlyoutViewModel vm)
        {
            const double timeWidth = 90;
            const double nameWidth = PlainTextInner - timeWidth;
            TextBlock title = TesseraChrome.Label(vm.MediaTitle, 16, FontWeight.SemiBold);
            title.MaxWidth = nameWidth;
            TextBlock artist = TesseraChrome.Label(vm.MediaArtist, 13, muted: true);
            artist.MaxWidth = PlainTextInner;
            TextBlock time = TesseraChrome.Label(
                $"{TesseraChrome.FormatTime(vm.MediaPositionSeconds)} / {TesseraChrome.FormatTime(vm.MediaDurationSeconds)}", 12, muted: true);
            time.Name = "TesseraMediaPos";
            time.HorizontalAlignment = HorizontalAlignment.Right;
            time.VerticalAlignment = VerticalAlignment.Center;

            Border play = Word(vm.IsPlaying ? "Pause" : "Play", TesseraPalette.AccentBrush, () => _ = vm.PlayPauseAsync(), out TextBlock playWord);
            TesseraLiveAmbient.RegisterTextMedia(vm, title, artist, time, playWord);

            Control titleLine = TesseraMarqueeText.Wrap(title, nameWidth, vm.AutoDismissMs);
            titleLine.HorizontalAlignment = HorizontalAlignment.Left;
            return new StackPanel
            {
                Width = PlainTextInner,
                Spacing = 2,
                Children =
                {
                    new Panel { Children = { titleLine, time } },
                    artist,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Margin = new Thickness(-8, 8, 0, 0),
                        Children =
                        {
                            Word("Previous", TesseraPalette.FontBrush, () => _ = vm.PreviousAsync(), out _),
                            play,
                            Word("Next", TesseraPalette.FontBrush, () => _ = vm.NextAsync(), out _),
                        },
                    },
                },
            };
        }

        /// <summary>A button that is only its word; the fill shows on hover and press.</summary>
        private static Border Word(string text, IBrush foreground, Action act, out TextBlock word)
        {
            word = TesseraChrome.Label(text, 13, FontWeight.SemiBold);
            word.Foreground = foreground;
            Border button = new()
            {
                Padding = new Thickness(8, 5),
                CornerRadius = new CornerRadius(6),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = word,
            };
            TesseraChrome.WirePress(button, Brushes.Transparent, TesseraChrome.TileFaceHi, act);
            return button;
        }
    }
}
