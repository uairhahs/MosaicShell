using FluentAssertions;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Tests
{
    public class TesseraFlyoutWindowPolicyTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Resolve_transparency_hints_never_request_native_translucency(bool softFrostMaterial)
        {
            TesseraFlyoutMaterial material = TesseraFlyoutMaterialFactory.Create(softFrostMaterial);
            _ = material.TransparencyHints.Should().Contain("Transparent");
            _ = material.TransparencyHints.Should().NotContain("AcrylicBlur");
            _ = material.TransparencyHints.Should().NotContain("Blur");
            _ = TesseraFlyoutWindowPolicy.ResolveTransparencyHints(material).Should().Equal("Transparent");
        }
    }
}
