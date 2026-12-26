using FluentAssertions;
using MosaicShell.Core.Modules;

namespace MosaicShell.Core.Tests
{
    /// <summary>What Inlay lists, in what order, and what Enter starts.</summary>
    public sealed class InlayLaunchLogicTests
    {
        private static readonly LaunchTarget[] Installed =
        [
            new("Zed", @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Zed.lnk", "Start Menu"),
            new("Affinity Photo", @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Affinity Photo.lnk", "Start Menu"),
            new("Command Prompt", @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Command Prompt.lnk", "Start Menu"),
        ];

        private static readonly IReadOnlyList<LaunchTarget> Windows = LaunchTargetCatalog.Build(windows: true, Installed);

        private static IEnumerable<string> Names(string? filter, params string[] pins)
        {
            return InlayLaunchLogic.BuildTargets(filter, pins, Windows).Select(t => t.DisplayName);
        }

        [Fact]
        public void Every_app_is_listed_by_name_with_the_settings_pages_last()
        {
            List<string> names = [.. Names("")];

            _ = names.Should().HaveCount(Windows.Count);
            _ = names[0].Should().Be("Affinity Photo");
            _ = names.IndexOf("Zed").Should().BeLessThan(names.IndexOf("Settings"));
            _ = names.Should().ContainSingle(n => n == "Command Prompt", "the shortcut is the same app");
        }

        [Fact]
        public void Pinned_apps_come_first_in_their_own_order_and_only_once()
        {
            IReadOnlyList<LaunchTarget> all = InlayLaunchLogic.BuildTargets(null, ["wt", " ", "calc", "wt"], Windows);

            _ = all.Take(2).Select(t => (t.DisplayName, InlayLaunchLogic.IsPinned(t))).Should()
                .Equal(("Windows Terminal", true), ("Calculator", true));
            _ = all.Should().ContainSingle(t => t.DisplayName == "Calculator");
        }

        [Theory]
        [InlineData("note", "Notepad")]
        [InlineData("photo", "Affinity Photo")]
        [InlineData("set", "Settings")]
        [InlineData("wt", "Windows Terminal")]
        [InlineData("ms-settings:sound", "Settings - Sound")]
        public void The_best_match_is_first(string typed, string expected)
        {
            _ = Names(typed).First().Should().Be(expected);
        }

        [Fact]
        public void Folders_and_group_names_are_not_searched()
        {
            _ = Names("programs").Should().BeEmpty("every shortcut is in a folder of that name");
            _ = Names("start menu").Should().BeEmpty();
        }

        [Fact]
        public void A_match_at_the_start_beats_a_pinned_one_further_in()
        {
            _ = Names("p", "mspaint", "snippingtool").Take(2).Should().Equal("Paint", "PowerShell");
        }

        [Theory]
        [InlineData(@"C:\Tools\thing.exe", true)]
        [InlineData("/usr/bin/thing", true)]
        [InlineData("https://example.org", true)]
        [InlineData("thing", false)]
        [InlineData("  ", false)]
        [InlineData("what: is this", false)]
        public void Only_a_path_or_an_address_can_be_opened_as_typed(string typed, bool expected)
        {
            _ = InlayLaunchLogic.CanOpenAsTyped(typed).Should().Be(expected);
        }

        [Fact]
        public void Linux_lists_its_own_apps_and_drops_pins_that_only_Windows_has()
        {
            IReadOnlyList<LaunchTarget> linux = LaunchTargetCatalog.Build(
                windows: false, [new("Kate", "org.kde.kate.desktop", "Apps"), new("Dolphin", "org.kde.dolphin.desktop", "Apps")]);

            _ = InlayLaunchLogic.BuildTargets("", ["notepad", "ms-settings:", "org.kde.kate.desktop", "/opt/tool"], linux, windows: false)
                .Select(t => t.DisplayName).Should().Equal("Kate", "tool", "Dolphin");
        }
    }
}
