using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    /// <summary>The accent from Windows' DWM colorization; the desktop's on Linux is in <c>PortalAccentWatcherTests</c>.</summary>
    public sealed class SystemAccentTests
    {
        [Fact]
        public void A_readable_colorization_is_the_accent_with_an_empty_alpha_made_opaque()
        {
            _ = WindowsSystemAccent.FromColorization(0xC40078D7).Should().Be((0xC4, 0x00, 0x78, 0xD7));
            _ = WindowsSystemAccent.FromColorization(0x000078D7).Should().Be((255, 0x00, 0x78, 0xD7));
        }

        [Theory]
        [InlineData(0xFF000000u)]
        [InlineData(0xFFFFFFFFu)]
        public void A_near_black_or_near_white_colorization_is_not_used(uint dwm)
        {
            _ = WindowsSystemAccent.FromColorization(dwm).Should().Be(DefaultSystemAccent.Blue);
        }
    }
}
