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
        public static Control Meter(TesseraFlyoutViewModel vm)
        {
            if (IsStatus(vm))
            {
                return StatusChip(vm, 16);
            }

            Control? stacked = TesseraStackedBuildContext.TryCreatePanel(
                vm,
                buildVolume: MeterVolumeCore,
                buildMedia: v => TesseraMediaPanel.Create(v, TesseraMediaMode.MeterCard),
                wrapVolume: p => MeterVolumeWrap(p, vm.StyleId),
                wrapMedia: static p => p);
            if (stacked is not null)
            {
                return stacked;
            }

            Control volPill = MeterVolumeWrap(MeterVolumeCore(vm), vm.StyleId);
            return !vm.ShowMediaStrip
                ? volPill
                : new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                {
                    TesseraRevealHostFactory.WrapMediaFromCatalog(
                        vm,
                        TesseraMediaPanel.Create(vm, TesseraMediaMode.MeterCard)),
                    volPill
                }
                };
        }

        private static Control MeterVolumeCore(TesseraFlyoutViewModel vm)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(vm.StyleId);
            (double w, double h, double r) = (profile.VolumeWidthDip, profile.VolumeHeightDip, profile.VolumeCornerRadiusDip);
            bool tile = w >= h;
            bool narrow = w < 40;

            TextBlock percent = VolumePercentLabel(vm, tile ? 22 : narrow ? 11 : 13);

            bool stackedNativeTranslucency = TesseraStackedBuildContext.IsActive && TesseraGlass.UseNativeTranslucencyChrome;

            TesseraTrack track = new()
            {
                IsVertical = true,
                Width = w,
                Height = h,
                Value = vm.PrimaryValue,
                Name = "TesseraTrack",
                FatThumb = false,
                ShowThumb = false,
                TrackThickness = w,
                TrackPad = 0,
                ShellRadius = r,
                GlassFill = !stackedNativeTranslucency
                    && !TesseraGlass.SuppressInnerSkiaGlass
                    && !TesseraStackedBuildContext.IsActive,
                AccentBrushOverride = TesseraPalette.AccentBrush,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            track.ValueChanged += (_, v) => vm.ApplyPrimary(v);

            MaterialIcon? glyph = narrow ? null : TesseraVolumeGlyph.Create(vm, tile ? 32 : 20) as MaterialIcon;
            TesseraLiveAmbient.RegisterVolume(track, percent, glyph);

            StackPanel overlay = new()
            {
                VerticalAlignment = tile ? VerticalAlignment.Center : VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = tile ? 6 : 4,
                Margin = new Thickness(0, 0, 0, tile ? 0 : narrow ? 8 : 14),
                IsHitTestVisible = false,
            };
            if (glyph is not null)
            {
                glyph.HorizontalAlignment = HorizontalAlignment.Center;
                overlay.Children.Add(glyph);
            }

            overlay.Children.Add(percent);
            Grid inner = new()
            {
                Width = w,
                Height = h,
                ClipToBounds = true,
                Children = { track, overlay }
            };
            BindWheel(inner, vm);
            return inner;
        }

        private static Control MeterVolumeWrap(Control inner, string styleId)
        {
            TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(styleId);
            (double w, double h, double r) = (profile.VolumeWidthDip, profile.VolumeHeightDip, profile.VolumeCornerRadiusDip);

            return TesseraStackedBuildContext.IsActive && TesseraGlass.UseNativeTranslucencyChrome
                ? TesseraGlassFinish.Over(
                    new Border
                    {
                        Width = w,
                        Height = h,
                        CornerRadius = new CornerRadius(r),
                        Background = Brushes.Transparent,
                        ClipToBounds = true,
                        Child = inner
                    },
                    r)
                : TesseraGlass.SuppressInnerSkiaGlass
                ? TesseraChrome.SolidPill(inner, TesseraChrome.TileFace, r, w, h)
                : TesseraChrome.Glass(inner, r, w: w, h: h);
        }
    }
}
