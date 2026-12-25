using FluentAssertions;
using MosaicShell.Core.HostPlatform;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// The Hub's texts that name the operating system or describe its own pop-ups. They named Windows on every OS; now
    /// each names the system it runs on. Windows reads as before, with "the" added to the accent placeholder.
    /// </summary>
    public sealed class HostPlatformTextTests
    {
        [Theory]
        [InlineData(true, null, "Windows")]
        [InlineData(false, "KDE", "KDE Plasma")]
        [InlineData(false, "ubuntu:GNOME", "GNOME")]
        [InlineData(false, "X-Cinnamon", "Linux")]
        [InlineData(false, null, "Linux")]
        public void The_system_is_named_by_the_desktop_where_it_is_known(bool isWindows, string? desktop, string expected)
        {
            _ = HostPlatformText.NameFor(isWindows, desktop).Should().Be(expected);
        }

        [Fact]
        public void On_Windows_the_texts_name_Windows()
        {
            HostPlatformText windows = HostPlatformText.For(isWindows: true, xdgCurrentDesktop: null);

            _ = windows.About.Should().StartWith("MosaicShell is a native Windows desktop shell.");
            _ = windows.Autostart.Should().Be("Starts when you sign in to Windows.");
            _ = windows.AccentPlaceholder.Should().Be("Blank uses the system accent");
            _ = windows.ReservedShortcut("Win+S").Should().Be("Win+S is reserved by Windows. Pick Ctrl+Alt+Letter instead.");
        }

        [Fact]
        public void On_Linux_the_texts_name_the_desktop()
        {
            HostPlatformText gnome = HostPlatformText.For(isWindows: false, xdgCurrentDesktop: "GNOME");

            _ = gnome.About.Should().StartWith("MosaicShell is a native GNOME desktop shell.");
            _ = gnome.Autostart.Should().Be("Starts when you sign in to GNOME.");
            _ = gnome.AccentPlaceholder.Should().Be("Blank uses the system accent");
            _ = gnome.ReservedShortcut("Win+S").Should().Be("Win+S is reserved by GNOME. Pick Ctrl+Alt+Letter instead.");
        }

        [Theory]
        [InlineData(true, null)]
        [InlineData(false, "KDE")]
        [InlineData(false, "GNOME")]
        public void The_texts_use_none_of_the_old_Hub_words_and_the_placeholder_fits_its_box(bool isWindows, string? desktop)
        {
            HostPlatformText text = HostPlatformText.For(isWindows, desktop);

            // About said "Install tiles" and "arm capabilities in the tray Host"; Settings said "Launch MosaicShell Host".
            foreach (string s in new[] { text.About, text.Autostart })
            {
                _ = s.Should().NotMatchRegex(@"(?i)\barm\b|\btiles?\b|capabilit|\bHost\b");
            }

            // The accent box is 260 wide; "#0273CD or leave blank for the Windows accent" was cut at "for" in its old 200.
            _ = text.AccentPlaceholder.Length.Should().BeLessThanOrEqualTo(30);
        }

        [Fact]
        public void No_Linux_text_names_Windows()
        {
            foreach (string? desktop in new[] { "KDE", "GNOME", null })
            {
                HostPlatformText text = HostPlatformText.For(false, desktop);
                string[] all = [text.About, text.Autostart, text.AccentPlaceholder, text.ReservedShortcut("Win+S")];
                _ = all.Should().NotContain(s => s.Contains("Windows"), desktop ?? "no desktop");
            }
        }
    }
}
