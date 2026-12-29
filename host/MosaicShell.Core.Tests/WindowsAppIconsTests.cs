#if WINDOWS
using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    /// <summary>Asks this Windows for icons that every Windows has.</summary>
    public sealed class WindowsAppIconsTests
    {
        [Theory]
        [InlineData("notepad")]
        [InlineData("powershell")]
        [InlineData("ms-settings:display")]
        [InlineData(@"C:\Windows")]
        [InlineData(@"C:\Windows\explorer.exe")]
        public void Whatever_the_launcher_starts_has_an_icon(string source)
        {
            AppIconImage? icon = new WindowsAppIcons().Find(source, 128);

            _ = icon.Should().NotBeNull();
            _ = (icon!.Format, icon.Width, icon.Height, icon.Data.Length).Should().Be((AppIconFormat.Pixels, 128, 128, 128 * 128 * 4));
            _ = icon.Data.Should().Contain(b => b != 0);
        }

        [Theory]
        [InlineData("")]
        [InlineData("no-such-program")]
        [InlineData(@"C:\no\such\file.exe")]
        public void What_is_not_there_has_none(string source)
        {
            _ = new WindowsAppIcons().Find(source, 128).Should().BeNull();
        }
    }
}
#endif
