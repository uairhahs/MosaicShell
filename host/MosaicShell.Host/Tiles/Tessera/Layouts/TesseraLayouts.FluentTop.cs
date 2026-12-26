using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons.Avalonia;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    internal static partial class TesseraLayouts
    {
        private const double FluentTopCorner = TesseraStackedPlacementSpec.FluentTopCornerRadiusDip;

        /// <summary>Fluent with the volume above the player: one card, or two with a gap.</summary>
        public static Control FluentTop(TesseraFlyoutViewModel vm)
        {
            if (IsStatus(vm))
            {
                return StatusChip(vm, FluentTopCorner);
            }

            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(vm.StyleId);
            bool split = profile.RevealKind == TesseraFlyoutRevealKind.FluentTopSplit;
            Control Card(Control body, double height)
            {
                return FluentCard(body, FluentTopCorner, profile.VolumeWidthDip, height);
            }

            Control? stacked = TesseraStackedBuildContext.TryCreatePanel(
                vm,
                buildVolume: v => FluentTopVolumeCore(v, profile),
                buildMedia: v => TesseraMediaPanel.Create(v, TesseraMediaMode.Fluent),
                wrapVolume: volume => Card(split ? volume : WithDivider(volume), split ? profile.VolumeHeightDip : double.NaN),
                wrapMedia: media => Card(media, profile.MediaHeightDip));
            if (stacked is not null)
            {
                return stacked;
            }

            if (FlyoutKinds.Is(vm.Kind, FlyoutKinds.Media))
            {
                // The reveal wrap is what makes phase 2 animate: the pump drives the TesseraRevealHost
                // instances it finds in the visual tree, so a bare card would skip its reveal.
                return TesseraRevealHostFactory.WrapMediaFromCatalog(
                    vm, Card(TesseraMediaPanel.Create(vm, TesseraMediaMode.Fluent), profile.MediaHeightDip));
            }

            Control row = FluentTopVolumeCore(vm, profile);
            if (!vm.ShowMediaStrip)
            {
                return Card(row, profile.VolumeHeightDip);
            }

            Control player = TesseraMediaPanel.Create(vm, TesseraMediaMode.Fluent);
            return split
                ? new StackPanel
                {
                    Spacing = profile.StackedGapDip,
                    Children =
                    {
                        Card(row, profile.VolumeHeightDip),
                        TesseraRevealHostFactory.WrapMediaFromCatalog(vm, Card(player, profile.MediaHeightDip)),
                    },
                }
                : TesseraRevealHost.WrapFluentTop(
                    vm,
                    row,
                    player,
                    FluentTopDivider(),
                    profile.VolumeHeightDip,
                    profile.MediaHeightDip,
                    profile.VolumeWidthDip,
                    FluentTopCorner,
                    new SolidColorBrush(TesseraPalette.Primary));
        }

        private static StackPanel WithDivider(Control volume)
        {
            return new() { Children = { volume, FluentTopDivider() } };
        }

        private static Border FluentTopDivider()
        {
            return new()
            {
                Height = 1,
                Background = TesseraPalette.StrokeBrush,
                Margin = new Thickness(TesseraStackedPlacementSpec.FluentTopPadDip, 0),
            };
        }

        private static Grid FluentTopVolumeCore(TesseraFlyoutViewModel vm, TesseraFlyoutStyleProfile profile)
        {
            Control glyph = TesseraVolumeGlyph.Create(vm, 16);
            glyph.Name = "TesseraGlyph";
            glyph.VerticalAlignment = VerticalAlignment.Center;
            glyph.HorizontalAlignment = HorizontalAlignment.Center;

            TesseraTrack track = new()
            {
                IsVertical = false,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Height = 26,
                Value = vm.PrimaryValue,
                Name = "TesseraTrack",
                TrackThickness = 4,
            };
            track.ValueChanged += (_, v) => vm.ApplyPrimary(v);

            TextBlock percent = VolumePercentLabel(vm, 12);
            TesseraLiveAmbient.RegisterVolume(track, percent, glyph as MaterialIcon);

            Grid row = new()
            {
                Width = profile.VolumeWidthDip,
                Height = profile.VolumeHeightDip,
                ColumnDefinitions = [with("56,*,56")],
                Background = Brushes.Transparent,
            };
            Grid.SetColumn(track, 1);
            Grid.SetColumn(percent, 2);
            row.Children.AddRange([glyph, track, percent]);
            BindWheel(row, vm);
            return row;
        }

        private static TextBlock VolumePercentLabel(TesseraFlyoutViewModel vm, double size)
        {
            return new()
            {
                Text = vm.PrimaryPercent,
                FontSize = size,
                FontWeight = FontWeight.SemiBold,
                Foreground = TesseraPalette.FontBrush,
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Name = "TesseraPercent",
            };
        }

        /// <summary>
        /// One card of Fluent. In a window of its own with a native backdrop, the window is the material and the card
        /// only adds its edge.
        /// </summary>
        private static Control FluentCard(Control body, double radius, double width, double height = double.NaN)
        {
            return TesseraStackedBuildContext.IsActive && TesseraGlass.UseNativeTranslucencyChrome
                ? TesseraGlassFinish.Over(
                    new Border
                    {
                        Width = width,
                        Height = height,
                        CornerRadius = new CornerRadius(radius),
                        Background = Brushes.Transparent,
                        ClipToBounds = true,
                        Child = body,
                    },
                    radius)
                : TesseraChrome.GlassTinted(body, radius, new SolidColorBrush(TesseraPalette.Primary), w: width);
        }
    }
}
