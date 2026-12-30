using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    public sealed class LaunchedAppWindowPolicyTests
    {
        private const string Browser = @"C:\Apps\browser.exe";

        private static readonly AppWindow[] Windows =
        [
            new(1, "Mail", "Browser.WebApp.mail", "browser") { ProgramPath = Browser },
            new(2, "News", null, "browser") { ProgramPath = Browser },
            new(3, "Older news", null, "browser") { ProgramPath = Browser },
            new(4, "Sums", "Calc_8we!App", "ApplicationFrameHost") { ProgramPath = @"C:\Windows\System32\ApplicationFrameHost.exe" },
        ];

        [Theory]
        [InlineData("browser.webapp.mail", Browser, true, 1)]
        [InlineData(null, Browser, false, 2)]
        [InlineData("Browser", @"c:\apps\BROWSER.exe", false, 2)]
        [InlineData("Calc_8we!App", null, false, 4)]
        [InlineData("Browser.WebApp.maps", Browser, true, null)]
        [InlineData(null, @"C:\Other\browser.exe", false, null)]
        [InlineData(null, null, false, null)]
        public void The_window_last_used_of_that_app_is_picked(string? id, string? program, bool arguments, int? expected)
        {
            _ = ((int?)LaunchedAppWindowPolicy.Pick(Windows, new LaunchedApp(id, program, arguments))?.Handle).Should().Be(expected);
        }
    }
}
