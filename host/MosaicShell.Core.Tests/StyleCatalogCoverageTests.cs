using FluentAssertions;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    public class StyleCatalogCoverageTests
    {
        [Fact]
        public void Tessera_style_catalog_is_fully_classified()
        {
            _ = TesseraLayoutCoverage.CoversCatalog().Should().BeTrue();
        }

        // Called directly, not through reflection by name, so the dead-code check (tools/DeadCode) sees each use.
        private static readonly Dictionary<string, Func<bool>> CoversCatalogByType = new(StringComparer.Ordinal)
        {
            [nameof(ChronoLayoutCoverage)] = ChronoLayoutCoverage.CoversCatalog,
            [nameof(PhonoLayoutCoverage)] = PhonoLayoutCoverage.CoversCatalog,
            [nameof(PulseLayoutCoverage)] = PulseLayoutCoverage.CoversCatalog,
            [nameof(CanvasLayoutCoverage)] = CanvasLayoutCoverage.CoversCatalog,
            [nameof(MixdeckLayoutCoverage)] = MixdeckLayoutCoverage.CoversCatalog,
            [nameof(InlayLayoutCoverage)] = InlayLayoutCoverage.CoversCatalog,
            [nameof(ChordLayoutCoverage)] = ChordLayoutCoverage.CoversCatalog,
            [nameof(SubstrateLayoutCoverage)] = SubstrateLayoutCoverage.CoversCatalog,
            [nameof(SlateLayoutCoverage)] = SlateLayoutCoverage.CoversCatalog,
        };

        [Theory]
        [InlineData(nameof(ChronoLayoutCoverage))]
        [InlineData(nameof(PhonoLayoutCoverage))]
        [InlineData(nameof(PulseLayoutCoverage))]
        [InlineData(nameof(CanvasLayoutCoverage))]
        [InlineData(nameof(MixdeckLayoutCoverage))]
        [InlineData(nameof(InlayLayoutCoverage))]
        [InlineData(nameof(ChordLayoutCoverage))]
        [InlineData(nameof(SubstrateLayoutCoverage))]
        [InlineData(nameof(SlateLayoutCoverage))]
        public void Widget_and_capability_styles_have_coverage_entries(string coverageType)
        {
            _ = CoversCatalogByType[coverageType]().Should().BeTrue($"{coverageType} should classify every StyleCatalog id");
        }

        [Fact]
        public void Flagship_styles_are_documented_without_flipping_fidelity_flags()
        {
            _ = ChronoLayoutCoverage.IsFlagship("Square").Should().BeTrue();
            _ = ChronoLayoutCoverage.IsFlagship("Center").Should().BeTrue();
            _ = PhonoLayoutCoverage.IsFlagship("Compact").Should().BeTrue();
            _ = PhonoLayoutCoverage.IsFlagship("Simple").Should().BeTrue();
            _ = PulseLayoutCoverage.IsFlagship("Regular").Should().BeTrue();
            _ = CanvasLayoutCoverage.IsFlagship("DEFAULT").Should().BeTrue();
            _ = MixdeckLayoutCoverage.IsFlagship("Fluent").Should().BeTrue();
            _ = InlayLayoutCoverage.IsFlagship("Windows11").Should().BeTrue();
            _ = InlayLayoutCoverage.IsFlagship("Win11").Should().BeTrue();
            _ = TesseraLayoutCoverage.IsPolished("MaterialYou").Should().BeTrue();
            _ = TesseraLayoutCoverage.IsPolished("Pixel").Should().BeTrue();
            _ = TesseraLayoutCoverage.UsesStackedMediaStrip("MaterialYou").Should().BeFalse();
            _ = TesseraLayoutCoverage.UsesStackedMediaStrip("ModernFlyouts").Should().BeTrue();
            _ = TesseraLayoutCoverage.RequiresLiveVolumePercentLabel("Meter").Should().BeTrue();
            _ = TesseraLayoutCoverage.RequiresLiveVolumePercentLabel("Amber").Should().BeTrue();
            _ = TesseraLayoutCoverage.RequiresLiveVolumePercentLabel("Fluent").Should().BeFalse();
        }
    }
}
