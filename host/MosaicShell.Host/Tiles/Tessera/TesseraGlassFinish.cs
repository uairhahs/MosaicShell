using Avalonia;
using Avalonia.Controls;
using MosaicShell.Core.Capabilities.Platform;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>
    /// The glass finish over a stacked card whose own window is the OS blur. Those cards skip the Skia glass panel (its
    /// offscreen layer left a black plate on first paint under the blur), so without this they showed the bare blur and
    /// Frosted and Native Translucency looked the same. <see cref="GlassFinish"/> draws it without an offscreen layer.
    /// The grain (<see cref="NativeTranslucencyAcrylicSpec.NoiseAlpha"/>, barely there) is left to the Skia panel.
    /// </summary>
    internal static class TesseraGlassFinish
    {
        public static Control Over(Control card, double radius)
        {
            if (!NativeTranslucencyAcrylicSpec.AppPaintsAcrylicLayers(NativeTranslucencyPlatform.Backend))
            {
                return card;
            }

            CornerRadius corners = new(radius);
            Panel panel = new()
            {
                HorizontalAlignment = card.HorizontalAlignment,
                VerticalAlignment = card.VerticalAlignment,
            };

            bool frosted = TesseraPalette.Material.FrostedGlass;
            panel.Children.AddRange(GlassFinish.Layers(corners, frosted, NativeTranslucencyPlatform.Backend));
            if (!frosted
                && TesseraStackedBuildContext.IsActive
                && !NativeTranslucencyAcrylicSpec.PaintsPlainVeil(NativeTranslucencyPlatform.Backend))
            {
                panel.Children.Add(GlassFinish.Outline(corners));
            }

            if (NativeTranslucencyAcrylicSpec.ShadowsContent(NativeTranslucencyPlatform.Backend))
            {
                card.Effect = GlassFinish.ContentShadow(frosted);
            }

            panel.Children.Add(card);
            return panel;
        }
    }
}
