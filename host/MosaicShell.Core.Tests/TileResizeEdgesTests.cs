using FluentAssertions;
using MosaicShell.Core.Modules;

namespace MosaicShell.Core.Tests
{
    /// <summary>Where a widget can be grabbed to resize it: a borderless window has no frame of its own to pull.</summary>
    public sealed class TileResizeEdgesTests
    {
        [Theory]
        [InlineData(150, 100, TileEdge.None)]
        [InlineData(9, 100, TileEdge.None)]
        [InlineData(2, 100, TileEdge.Left)]
        [InlineData(298, 100, TileEdge.Right)]
        [InlineData(150, 2, TileEdge.Top)]
        [InlineData(150, 198, TileEdge.Bottom)]
        [InlineData(2, 12, TileEdge.TopLeft)]
        [InlineData(290, 2, TileEdge.TopRight)]
        [InlineData(12, 198, TileEdge.BottomLeft)]
        [InlineData(298, 198, TileEdge.BottomRight)]
        public void The_border_resizes_and_the_middle_does_not(double x, double y, TileEdge expected)
        {
            _ = TileResizeEdges.At(x, y, 300, 200).Should().Be(expected);
        }

        [Theory]
        [InlineData(530, 185, TileEdge.BottomRight)]
        [InlineData(28, 185, TileEdge.BottomLeft)]
        [InlineData(28, 5, TileEdge.TopLeft)]
        [InlineData(500, 185, TileEdge.Bottom)]
        [InlineData(530, 170, TileEdge.None)]
        public void A_very_round_corner_is_grabbed_along_its_curve(double x, double y, TileEdge expected)
        {
            Assert.Equal(expected, TileResizeEdges.At(x, y, 558, 192, rounding: 45));
        }
    }
}
