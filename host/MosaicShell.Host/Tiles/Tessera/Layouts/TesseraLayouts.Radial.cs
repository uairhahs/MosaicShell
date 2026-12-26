using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    internal static partial class TesseraLayouts
    {
        /// <summary>The volume as a ring around the cover, with the player beside it.</summary>
        public static Control Radial(TesseraFlyoutViewModel vm)
        {
            const double corner = TesseraStackedPlacementSpec.RadialShellCornerRadiusDip;
            if (IsStatus(vm))
            {
                return StatusChip(vm, corner);
            }

            Control? stacked = TesseraStackedBuildContext.TryCreatePanel(
                vm,
                buildVolume: RadialVolumeCore,
                buildMedia: v => TesseraMediaPanel.Create(v, TesseraMediaMode.RadialSide),
                wrapVolume: ring => TesseraChrome.Glass(ring, corner),
                wrapMedia: static media => media);
            if (stacked is not null)
            {
                return stacked;
            }

            Control body = RadialVolumeCore(vm);
            if (vm.ShowMediaStrip)
            {
                body = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = TesseraStackedPlacementSpec.RadialColumnGapDip,
                    Children =
                    {
                        body,
                        TesseraRevealHostFactory.WrapMediaFromCatalog(vm, TesseraMediaPanel.Create(vm, TesseraMediaMode.RadialSide)),
                    },
                };
            }

            return TesseraChrome.Glass(body, corner);
        }

        private static Border RadialVolumeCore(TesseraFlyoutViewModel vm)
        {
            const double pad = 14;
            const double size = TesseraStackedPlacementSpec.RadialPanelHeightDip - (pad * 2);
            TesseraRingVolume ring = new(size) { Value = vm.PrimaryValue };
            ring.ValueChanged += (_, v) => vm.ApplyPrimary(v);
            if (vm.ShowMediaStrip)
            {
                TesseraMediaPanel.ApplyArtToBorder(ring.Cover, vm.ThumbnailPng);
            }

            TesseraLiveAmbient.RegisterRing(ring);
            return new Border
            {
                Width = TesseraStackedPlacementSpec.RadialVolumeWidthDip,
                Height = TesseraStackedPlacementSpec.RadialPanelHeightDip,
                Padding = new Thickness(pad),
                Child = TesseraRevealHost.WrapRadialRingSweep(vm, ring, ring),
            };
        }
    }
}
