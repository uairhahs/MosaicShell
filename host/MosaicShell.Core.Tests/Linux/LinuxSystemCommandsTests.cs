using FluentAssertions;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.Linux;

namespace MosaicShell.Core.Tests.Linux
{
    public class LinuxSystemCommandsTests
    {
        [Theory]
        [InlineData("KDE", "ktrash6", true, true)]
        [InlineData("ubuntu:GNOME", "gio", true, true)]
        [InlineData("sway", "", false, false)]
        public void Linux_offers_only_what_the_desktop_can_do(string desktop, string tool, bool locks, bool empties)
        {
            LinuxSystemCommands commands = new(desktop, name => name == tool);

            _ = commands.Offers(SystemCommand.Lock).Should().Be(locks);
            _ = commands.Offers(SystemCommand.LogOut).Should().Be(locks);
            _ = commands.Offers(SystemCommand.EmptyBin).Should().Be(empties);
            _ = commands.Offers(SystemCommand.Restart).Should().BeTrue();
        }
    }
}
