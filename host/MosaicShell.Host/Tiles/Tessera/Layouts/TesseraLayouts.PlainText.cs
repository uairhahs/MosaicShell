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

        /// <summary>Only text, all in one size: slashes for the level and the progress, dashes between the parts, and words in brackets for buttons.</summary>
        public static Control PlainText(TesseraFlyoutViewModel vm)
        {
            const double corner = TesseraStackedPlacementSpec.PlainTextShellCornerRadiusDip;
            if (IsStatus(vm))
            {
                return StatusChip(vm, corner);
            }

            static Control Card(Control body)
            {
                return TesseraChrome.Glass(body, corner, new Thickness(PlainTextPad, 14), w: TesseraStackedPlacementSpec.PlainTextWidthDip);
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
                StackPanel player = new() { Spacing = 6, Children = { Dashes(), PlainTextPlayer(vm) } };
                body = new StackPanel { Spacing = 6, Children = { body, TesseraRevealHostFactory.WrapMediaFromCatalog(vm, player) } };
            }

            return Card(body);
        }

        private static StackPanel PlainTextVolume(TesseraFlyoutViewModel vm)
        {
            TextBlock name = TesseraChrome.Mono(FlyoutKinds.Is(vm.Kind, FlyoutKinds.Brightness) ? "Brightness" : "Volume");
            TextBlock percent = VolumePercentLabel(vm, TesseraChrome.MonoSize);
            percent.FontFamily = TesseraChrome.MonoFont;
            percent.HorizontalAlignment = HorizontalAlignment.Right;
            (Panel meter, TesseraTrack track) = TextSlider(vm.PrimaryValue, vm.ApplyPrimary);
            track.Name = "TesseraTrack";
            TesseraLiveAmbient.RegisterVolume(track, percent, null);

            StackPanel column = new()
            {
                Width = PlainTextInner,
                Spacing = 4,
                Background = Brushes.Transparent,
                Children = { new Panel { Children = { name, percent } }, meter },
            };
            BindWheel(column, vm);
            return column;
        }

        private static StackPanel PlainTextPlayer(TesseraFlyoutViewModel vm)
        {
            TextBlock title = TesseraChrome.Mono(vm.MediaTitle, FontWeight.Bold);
            title.MaxWidth = PlainTextInner;
            TextBlock artist = TesseraChrome.Mono(vm.MediaArtist, muted: true);
            artist.MaxWidth = PlainTextInner;
            artist.HorizontalAlignment = HorizontalAlignment.Left;

            TextBlock position = TesseraChrome.Mono(TesseraChrome.FormatTime(vm.MediaPositionSeconds), muted: true);
            position.Name = "TesseraMediaPos";
            TextBlock duration = TesseraChrome.Mono(TesseraChrome.FormatTime(vm.MediaDurationSeconds), muted: true);
            (Panel meter, TesseraTrack scrub) = TextSlider(vm.MediaProgress, v => TesseraMediaPanel.Seek(vm, v));
            meter.Margin = new Thickness(8, 0);
            Grid.SetColumn(meter, 1);
            Grid.SetColumn(duration, 2);

            Border play = Word(vm.IsPlaying ? "Pause" : "Play", TesseraPalette.AccentBrush, () => _ = vm.PlayPauseAsync(), out TextBlock playWord);
            TesseraLiveAmbient.RegisterTextMedia(vm, title, artist, scrub, position, duration, playWord);

            Control titleLine = TesseraMarqueeText.Wrap(title, PlainTextInner, vm.AutoDismissMs);
            titleLine.HorizontalAlignment = HorizontalAlignment.Left;
            return new StackPanel
            {
                Width = PlainTextInner,
                Spacing = 4,
                Children =
                {
                    titleLine,
                    artist,
                    new Grid { ColumnDefinitions = [with("Auto,*,Auto")], Children = { position, meter, duration } },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Margin = new Thickness(-4, 2, 0, 0),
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

        private static TextBlock Dashes()
        {
            TextBlock dashes = TesseraChrome.Mono(new string('-', 80), muted: true);
            dashes.Width = PlainTextInner;
            dashes.TextTrimming = TextTrimming.None;
            dashes.ClipToBounds = true;
            return dashes;
        }

        /// <summary>A level in slashes under a slider that draws nothing itself, so it is dragged like any other.</summary>
        private static (Panel Meter, TesseraTrack Track) TextSlider(double value, Action<double> changed)
        {
            TesseraTrack track = new()
            {
                IsVertical = false,
                Height = 20,
                TrackPad = 0,
                ShowThumb = false,
                AccentBrushOverride = Brushes.Transparent,
                TrackBackBrushOverride = Brushes.Transparent,
                Value = value,
            };
            track.ValueChanged += (_, v) => changed(v);
            TesseraTextMeter text = new() { IsHitTestVisible = false };
            _ = text.Bind(TesseraTextMeter.ValueProperty, track.GetObservable(TesseraTrack.ValueProperty));
            return (new Panel { Height = 20, Children = { text, track } }, track);
        }

        /// <summary>A button that is a word in brackets; the fill shows on hover and press.</summary>
        private static Border Word(string text, IBrush foreground, Action act, out TextBlock word)
        {
            word = TesseraChrome.Mono(text);
            word.Foreground = foreground;
            Border button = new()
            {
                Padding = new Thickness(4, 3),
                CornerRadius = new CornerRadius(4),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children = { TesseraChrome.Mono("[", muted: true), word, TesseraChrome.Mono("]", muted: true) },
                },
            };
            TesseraChrome.WirePress(button, Brushes.Transparent, TesseraChrome.TileFaceHi, act);
            return button;
        }
    }
}
