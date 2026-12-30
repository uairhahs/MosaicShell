using FluentAssertions;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.Linux;

namespace MosaicShell.Core.Tests.Linux
{
    public sealed class LinuxRunningAppsTests
    {
        private readonly Windows _windows = new();

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void It_asks_for_the_windows_of_the_app(bool open)
        {
            _windows.Open = open;

            _ = Make("StartupWMClass=Code").TryShow("com.example.Editor.desktop").Should().Be(open);

            _ = _windows.Asked.Should().Equal(new AppWindowTarget(null, "com.example.Editor", null) { WindowClass = "Code" });
        }

        [Theory]
        [InlineData("Terminal=true", "top.desktop")]
        [InlineData("", "https://example.com")]
        [InlineData("", "/home/me/notes.txt")]
        public void What_has_no_window_of_its_own_is_started(string line, string target)
        {
            _ = Make(line).TryShow(target).Should().BeFalse();
            _ = _windows.Asked.Should().BeEmpty();
        }

        [Fact]
        public void An_app_that_is_gone_and_a_desktop_that_shows_no_windows_have_none()
        {
            _ = new LinuxRunningApps(_windows, _ => null).TryShow("gone.desktop").Should().BeFalse();
            _ = _windows.Asked.Should().BeEmpty();
            _ = new LinuxRunningApps(null, _ => null).CanShow.Should().BeFalse();
        }

        private LinuxRunningApps Make(string line)
        {
            DesktopEntry app = DesktopEntry.Parse(["[Desktop Entry]", "Type=Application", "Name=App", "Exec=app", line], "/a.desktop", "en")!;
            return new(_windows, _ => app);
        }

        private sealed class Windows : IAppWindowActivator
        {
            public bool Open { get; set; } = true;
            public List<AppWindowTarget> Asked { get; } = [];

            public Task<bool> ActivateAsync(AppWindowTarget target)
            {
                Asked.Add(target);
                return Task.FromResult(Open);
            }

            public void Dispose()
            {
            }
        }
    }
}
