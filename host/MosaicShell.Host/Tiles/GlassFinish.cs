using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles
{
    /// <summary>
    /// The layers that make glass of what is behind a card, for Tessera's flyouts and the widgets alike, drawn with plain
    /// brushes. Frosted is a light shade, white frost, a highlight from the top and a crisp edge (not on Windows); plain
    /// glass is a veil and a faint edge on KWin, and nothing on Windows. Values from <see cref="NativeTranslucencyAcrylicSpec"/>.
    /// </summary>
    internal static class GlassFinish
    {
        public static IEnumerable<Control> Layers(CornerRadius corners, bool frosted, NativeTranslucencyBackend backend)
        {
            if (frosted)
            {
                yield return Layer(corners, Solid(
                    NativeTranslucencyAcrylicSpec.TintAlpha,
                    NativeTranslucencyAcrylicSpec.TintR,
                    NativeTranslucencyAcrylicSpec.TintG,
                    NativeTranslucencyAcrylicSpec.TintB));
                yield return Layer(corners, Solid(NativeTranslucencyAcrylicSpec.FrostAlpha, 255, 255, 255));
                yield return Layer(corners, new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0, NativeTranslucencyAcrylicSpec.HighlightExtent, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(NativeTranslucencyAcrylicSpec.HighlightTopAlpha, 255, 255, 255), 0),
                        new GradientStop(Color.FromArgb(NativeTranslucencyAcrylicSpec.HighlightBottomAlpha, 255, 255, 255), 1),
                    },
                });
                if (NativeTranslucencyAcrylicSpec.FrostedHasEdge(backend))
                {
                    yield return Edge(corners, NativeTranslucencyAcrylicSpec.EdgeAlpha);
                }
            }
            else if (NativeTranslucencyAcrylicSpec.PaintsPlainVeil(backend))
            {
                yield return Layer(corners, Solid(
                    NativeTranslucencyAcrylicSpec.PlainTintAlpha,
                    NativeTranslucencyAcrylicSpec.PlainTintR,
                    NativeTranslucencyAcrylicSpec.PlainTintG,
                    NativeTranslucencyAcrylicSpec.PlainTintB));
                yield return Edge(corners, NativeTranslucencyAcrylicSpec.PlainEdgeAlpha);
            }
        }

        /// <summary>
        /// What a volume card with a window of its own adds to plain glass: a glow of <paramref name="accent"/>, and an
        /// outline where <see cref="Layers"/> draws none.
        /// </summary>
        public static IEnumerable<Control> VolumeGlow(CornerRadius corners, Color accent, NativeTranslucencyBackend backend)
        {
            Color Glow(byte alpha)
            {
                return Color.FromArgb(alpha, accent.R, accent.G, accent.B);
            }

            yield return Layer(corners, new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.3, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.7, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Glow(NativeTranslucencyAcrylicSpec.VolumeGlowTopAlpha), 0),
                    new GradientStop(Glow(NativeTranslucencyAcrylicSpec.VolumeGlowMiddleAlpha), 0.5),
                    new GradientStop(Glow(NativeTranslucencyAcrylicSpec.VolumeGlowBottomAlpha), 1),
                },
            });
            if (!NativeTranslucencyAcrylicSpec.PaintsPlainVeil(backend))
            {
                yield return Edge(corners, new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(NativeTranslucencyAcrylicSpec.VolumeEdgeTopAlpha, 255, 255, 255), 0),
                        new GradientStop(Color.FromArgb(NativeTranslucencyAcrylicSpec.VolumeEdgeBottomAlpha, 255, 255, 255), 1),
                    },
                });
            }
        }

        /// <summary>The shadow that keeps text readable on light glass.</summary>
        public static DropShadowEffect ContentShadow(bool frosted)
        {
            return new DropShadowEffect
            {
                OffsetX = 0,
                OffsetY = NativeTranslucencyAcrylicSpec.ContentShadowOffsetY,
                BlurRadius = NativeTranslucencyAcrylicSpec.ContentShadowBlurFor(frosted),
                Color = Colors.Black,
                Opacity = NativeTranslucencyAcrylicSpec.ContentShadowOpacityFor(frosted),
            };
        }

        public static Border Layer(CornerRadius corners, IBrush fill)
        {
            return new Border { CornerRadius = corners, Background = fill, IsHitTestVisible = false };
        }

        private static SolidColorBrush Solid(byte a, byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromArgb(a, r, g, b));
        }

        private static Border Edge(CornerRadius corners, byte alpha)
        {
            return Edge(corners, Solid(alpha, 255, 255, 255));
        }

        private static Border Edge(CornerRadius corners, IBrush line)
        {
            return new Border
            {
                CornerRadius = corners,
                BorderThickness = new Thickness(1),
                BorderBrush = line,
                IsHitTestVisible = false,
            };
        }
    }
}
