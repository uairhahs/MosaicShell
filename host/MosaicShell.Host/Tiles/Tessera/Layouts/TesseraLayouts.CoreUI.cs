using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    internal static partial class TesseraLayouts
    {
        /// <summary>A bento: the volume tile is its own slider, over a full-bleed cover tile and a tile with the player.</summary>
        public static Control CoreUI(TesseraFlyoutViewModel vm)
        {
            if (IsStatus(vm))
            {
                return StatusChip(vm, TesseraStackedPlacementSpec.CoreUiShellCornerRadiusDip);
            }

            const double gap = TesseraCoreUiLayoutSpec.GapDip;
            const double mediaH = TesseraCoreUiLayoutSpec.MediaHeightDip;
            double inner = TesseraCoreUiLayoutSpec.InnerRowWidthDip;
            Control volume = CoreUiVolume(vm, inner, out TesseraTrack track);

            Control body = volume;
            if (vm.ShowMediaStrip)
            {
                Control player = TesseraMediaPanel.Create(vm, TesseraMediaMode.CoreUiTiles);
                TesseraRevealHost reveal = TesseraRevealHost.WrapCoreUi(
                    vm, player, track, inner, baseTrackThickness: TesseraCoreUiLayoutSpec.VolumeHeightDip);
                reveal.Height = mediaH;
                body = new StackPanel { Spacing = gap, Width = inner, Children = { volume, reveal } };
            }

            return TesseraChrome.GlassTinted(
                body,
                TesseraStackedPlacementSpec.CoreUiShellCornerRadiusDip,
                new SolidColorBrush(TesseraPalette.Primary),
                new Thickness(gap),
                TesseraCoreUiLayoutSpec.WidthDip);
        }

        private static Border CoreUiVolume(TesseraFlyoutViewModel vm, double width, out TesseraTrack track)
        {
            const double height = TesseraCoreUiLayoutSpec.VolumeHeightDip;
            track = new TesseraTrack
            {
                IsVertical = false,
                Width = width,
                Height = height,
                TrackThickness = height,
                TrackPad = 0,
                ShellRadius = TesseraCoreUiLayoutSpec.TileCornerRadiusDip,
                ShowThumb = false,
                GlassFill = true,
                TrackBackBrushOverride = Brushes.Transparent,
                Value = vm.PrimaryValue,
                Name = "TesseraTrack",
            };
            track.ValueChanged += (_, v) => vm.ApplyPrimary(v);

            Control glyph = TesseraVolumeGlyph.Create(vm, 22);
            glyph.Name = "TesseraGlyph";
            glyph.VerticalAlignment = VerticalAlignment.Center;
            glyph.HorizontalAlignment = HorizontalAlignment.Left;
            TextBlock percent = VolumePercentLabel(vm, 18);
            percent.HorizontalAlignment = HorizontalAlignment.Right;
            TesseraLiveAmbient.RegisterVolume(track, percent, glyph as MaterialIcon);

            Border tile = TesseraMediaPanel.CoreUiTile(
                new Panel
                {
                    Children =
                    {
                        track,
                        new Panel { Margin = new Thickness(18, 0), IsHitTestVisible = false, Children = { glyph, percent } },
                    },
                },
                width,
                height);
            BindWheel(tile, vm);
            return tile;
        }
    }
}
