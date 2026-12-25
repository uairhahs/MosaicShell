using FluentAssertions;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Tests
{
    public class TesseraFlyoutGlassPolicyTests
    {
        [Theory]
        [InlineData(true, TesseraFlyoutGlassMode.NativeTranslucency)]
        [InlineData(false, TesseraFlyoutGlassMode.SkiaFallback)]
        public void Live_glass_is_native_when_eligible_and_skia_frost_otherwise(
            bool nativeEligible,
            TesseraFlyoutGlassMode expected)
        {
            _ = TesseraFlyoutGlassPolicy.ResolveLiveMode(nativeEligible).Should().Be(expected);
        }

        [Fact]
        public void Default_frost_material_asks_for_transparent_not_native_translucency()
        {
            TesseraFlyoutMaterial m = TesseraFlyoutMaterialFactory.Create(useAcrylic: true);
            _ = m.TransparencyHints.Should().Equal("Transparent");
            _ = m.TransparencyHints.Should().NotContain("AcrylicBlur");
            _ = m.TransparencyHints.Should().NotContain("Blur");
            _ = m.TransparencyHints.Should().NotContain("Mica");
        }
    }
}
