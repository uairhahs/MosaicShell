using System.Globalization;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Inlay;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Tests
{
    /// <summary>What Inlay finds, in which order, and what running it does.</summary>
    public sealed class PaletteTests : IDisposable
    {
        private readonly string _home = Path.Combine(Path.GetTempPath(), "ms-palette-" + Guid.NewGuid().ToString("N"));
        private readonly ManualTimeProvider _clock = new();
        private readonly Host _host = new();
        private readonly HostServices _services = HostServicesFakes.Create();
        private readonly Commands _system = new();

        private static readonly IReadOnlyList<LaunchTarget> Apps =
        [
            new("Files", "/apps/dolphin", ""),
            new("Firefox", "/apps/firefox", "") { Words = "web browser internet" },
            new("Profile Editor", "/apps/profiles", ""),
            new("Visual Studio Code", "/apps/code", ""),
            new("Settings - Display", "/apps/kcm_kscreen", "Settings") { Words = "monitor resolution" },
        ];

        public PaletteTests()
        {
            AppPaths.SetRootOverride(_home);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_home, recursive: true); } catch { /* ignore */ }
        }

        private Palette Make(bool learns = true)
        {
            return new Palette(
                [
                    new SumSource(_host, CultureInfo.InvariantCulture),
                    new CommandSource(_host),
                    new ControlSource(_services),
                    new AppSource(Apps, _host, settingsPages: false),
                    new TileSource(_host, _ => true),
                    new AppSource(Apps, _host, settingsPages: true),
                    new SystemSource(_system),
                    new TypedSource(_host, WebSearch.DuckDuckGo),
                ],
                new PaletteUsage(_clock, learns));
        }

        private string[] Titles(string typed)
        {
            return [.. Make().Find(typed).Select(i => i.Title)];
        }

        [Theory]
        [InlineData("fi", "Files")]
        [InlineData("fire", "Firefox")]
        [InlineData("vsc", "Visual Studio Code")]
        [InlineData("st co", "Visual Studio Code")]
        [InlineData("dolphin", "Files")]
        [InlineData("browser", "Firefox")]
        [InlineData("vol", "Volume")]
        [InlineData("mixd", "Mixdeck")]
        [InlineData("monitor", "Display")]
        [InlineData("reboot", "Restart")]
        public void The_best_match_is_first(string typed, string expected)
        {
            _ = Titles(typed)[0].Should().Be(expected);
        }

        [Fact]
        public void A_match_inside_a_word_comes_after_one_at_its_start()
        {
            _ = Titles("file").Should().ContainInOrder("Files", "Profile Editor");
        }

        [Fact]
        public void A_web_search_is_always_offered_and_always_last()
        {
            _ = Titles("fi")[^1].Should().Be("Search the web for \u201cfi\u201d");
            PaletteItem only = Make().Find("no such thing").Should().ContainSingle().Subject;

            _ = only.Actions[0].Run().Closes.Should().BeTrue();
            _ = _host.Launched.Should().Equal("https://duckduckgo.com/?q=no%20such%20thing");
        }

        [Fact]
        public void What_is_used_more_moves_up_but_not_over_an_exact_name()
        {
            Palette palette = Make();
            for (int i = 0; i < 6; i++)
            {
                palette.Used(palette.Find("firefox")[0]);
            }

            _ = Titles("fi")[0].Should().Be("Firefox");
            _ = Titles("files")[0].Should().Be("Files");

            _clock.Advance(TimeSpan.FromDays(365));
            palette.Used(palette.Find("files")[0]);
            _ = Titles("fi")[0].Should().Be("Files", "what was used long ago hardly counts");
        }

        [Fact]
        public void The_latest_used_come_first_without_what_is_pinned()
        {
            Palette palette = Make();
            foreach (string name in new[] { "files", "firefox", "mixdeck" })
            {
                palette.Used(palette.Find(name)[0]);
                _clock.Advance(TimeSpan.FromMinutes(1));
            }

            _ = Make().Recent(5, []).Select(i => i.Title).Should().Equal("Mixdeck", "Firefox", "Files");
            _ = Make().Recent(1, ["tile:Mixdeck"]).Select(i => i.Title).Should().Equal("Firefox");
        }

        [Fact]
        public void What_was_typed_is_never_written_down()
        {
            Palette palette = Make();
            foreach (string typed in new[] { "my secret words", "=12+1", ">my secret command", "/my/secret/path" })
            {
                palette.Used(palette.Find(typed)[0]);
            }

            _ = File.Exists(PaletteUsage.StorePath).Should().BeFalse();
        }

        [Fact]
        public void Turning_the_count_off_deletes_it()
        {
            Palette palette = Make();
            palette.Used(palette.Find("files")[0]);
            _ = File.Exists(PaletteUsage.StorePath).Should().BeTrue();

            Palette off = Make(learns: false);
            off.Used(off.Find("files")[0]);

            _ = File.Exists(PaletteUsage.StorePath).Should().BeFalse();
        }

        [Fact]
        public void A_damaged_count_starts_again()
        {
            File.WriteAllText(PaletteUsage.StorePath, "{ not json");

            _ = Titles("fi")[0].Should().Be("Files");
        }

        [Fact]
        public void A_prefix_leaves_one_kind_of_thing()
        {
            _ = Titles("$").Should().Equal("Display");
            _ = Titles("$dis").Should().Equal("Display");
            _ = Titles("?files").Should().Equal("Search the web for \u201cfiles\u201d");
            _ = Make().Find("=7")[0].Answer.Should().Be("7");

            PaletteItem run = Make().Find("> ls -la").Should().ContainSingle().Subject;
            _ = run.Actions[0].Run().Closes.Should().BeTrue();
            _ = _host.Lines.Should().Equal("ls -la");
        }

        [Fact]
        public void A_sum_is_first_and_its_answer_is_copied()
        {
            PaletteItem sum = Make().Find("3 x 4")[0];

            _ = sum.Answer.Should().Be("12");
            _ = sum.Actions[0].Run().Should().Be(new PaletteResult(true, "Copied"));
            _ = _host.Copied.Should().Be("12");
        }

        [Theory]
        [InlineData("/etc/hosts", PaletteSymbols.Folder)]
        [InlineData("https://example.org", PaletteSymbols.Web)]
        public void A_path_or_an_address_opens_as_typed(string typed, string symbol)
        {
            PaletteItem first = Make().Find(typed)[0];

            _ = first.Symbol.Should().Be(symbol);
            _ = first.Actions[0].Run();
            _ = _host.Launched.Should().Equal(typed);
        }

        [Fact]
        public void An_app_that_does_not_start_keeps_the_palette_open_and_says_so()
        {
            _host.Works = false;

            PaletteResult result = Make().Find("files")[0].Actions[0].Run();

            _ = result.Should().Be(new PaletteResult(false, "Files could not be opened", Failed: true));
        }

        [Fact]
        public void An_app_is_pinned_and_unpinned_from_its_actions()
        {
            _ = Act("files", "Pin").Say.Should().Be("Files is pinned");
            _ = AppSource.Pinned(ModuleSettingsStore.Load("Inlay", () => new InlaySettings()).Pins, Apps, _host).Select(i => i.Title).Should().Contain("Files");

            _ = Act("files", "Unpin").Closes.Should().BeFalse();
            _ = ModuleSettingsStore.Load("Inlay", () => new InlaySettings()).Pins.Should().NotContain("/apps/dolphin");
        }

        [Fact]
        public void A_pin_whose_app_is_gone_is_left_out()
        {
            _ = AppSource.Pinned(["/apps/firefox", "gone", "/apps/dolphin"], Apps, _host).Select(i => i.Title).Should().Equal("Firefox", "Files");
        }

        [Fact]
        public void A_tile_opens_and_leads_to_its_page()
        {
            _ = Act("mixdeck", "Open").Closes.Should().BeTrue();
            _ = Act("mixdeck", "Settings in the Hub").Closes.Should().BeTrue();

            _ = _host.Toggled.Should().Equal("Mixdeck");
            _ = _host.Pages.Should().Equal("Mixdeck");
        }

        [Fact]
        public void Muting_leaves_the_palette_open()
        {
            _ = Act("volume", "Mute").Should().Be(PaletteResult.Stays);

            _ = _services.Audio.IsMuted.Should().BeTrue();
            _ = Make().Find("volume")[0].Actions[0].Name.Should().Be("Unmute");
        }

        [Fact]
        public void Only_what_could_lose_work_asks_first()
        {
            Dictionary<string, bool> asks = new SystemSource(_system).Items("", alone: false).ToDictionary(i => i.Title, i => i.Actions[0].Question is not null);

            _ = asks.Should().Equal(new Dictionary<string, bool>
            {
                ["Lock"] = false,
                ["Sleep"] = false,
                ["Log out"] = true,
                ["Restart"] = true,
                ["Shut down"] = true,
                ["Empty the bin"] = true,
            });
        }

        [Fact]
        public void Settings_from_before_the_palette_move_to_the_new_shortcut()
        {
            string path = ModuleSettingsStore.PathFor("Inlay");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, /*lang=json,strict*/ """{"Style":"SideBar","HotkeyGesture":"Ctrl+Alt+I","Pins":["notepad","firefox"]}""");

            InlaySettings loaded = ModuleSettingsStore.Load("Inlay", () => new InlaySettings());

            _ = loaded.HotkeyGesture.Should().Be(InlaySettings.DefaultShortcut);
            _ = loaded.Pins.Should().Equal(OperatingSystem.IsWindows() ? ["notepad", "firefox"] : ["firefox"]);
        }

        [Fact]
        public void A_shortcut_of_the_users_own_is_kept()
        {
            InlaySettings settings = new() { HotkeyGesture = "Ctrl+Alt+J" };

            _ = settings.Upgrade().Should().BeTrue();
            _ = settings.HotkeyGesture.Should().Be("Ctrl+Alt+J");
        }

        [Fact]
        public void An_open_app_is_shown_and_another_window_is_a_choice()
        {
            _ = Act("firefox", "Open");
            _ = Act("firefox", "Open another window");
            _ = Act("display", "Open");

            _ = _host.Launched.Should().Equal("/apps/firefox or its window", "/apps/firefox", "/apps/kcm_kscreen");
        }

        [Fact]
        public void Where_windows_cannot_be_shown_there_is_only_Open()
        {
            _host.ShowsWindows = false;

            _ = Make().Find("firefox")[0].Actions.Select(a => a.Name).Should().NotContain("Open another window");
        }

        [Fact]
        public void One_letter_does_not_put_a_command_that_asks_first()
        {
            _ = Titles("r").Should().Contain("Restart").And.Subject.First().Should().NotBe("Restart");
            _ = Titles("re")[0].Should().Be("Restart");
        }

        private PaletteResult Act(string typed, string action)
        {
            return Make().Find(typed)[0].Actions.Single(a => a.Name == action).Run();
        }

        private sealed class Host : IPaletteHost
        {
            public bool Works { get; set; } = true;
            public List<string> Launched { get; } = [];
            public List<string> Lines { get; } = [];
            public List<string> Toggled { get; } = [];
            public List<string> Pages { get; } = [];
            public string? Copied { get; private set; }

            public bool ShowsWindows { get; set; } = true;

            public bool Launch(string target, bool orShow = false)
            {
                Launched.Add(orShow ? target + " or its window" : target);
                return Works;
            }

            public bool RunInTerminal(string line)
            {
                Lines.Add(line);
                return Works;
            }

            public void Copy(string text)
            {
                Copied = text;
            }

            public void ToggleTile(string moduleId)
            {
                Toggled.Add(moduleId);
            }

            public void OpenPage(string moduleId)
            {
                Pages.Add(moduleId);
            }
        }

        /// <summary>Offers everything and does nothing.</summary>
        private sealed class Commands : ISystemCommands
        {
            public bool Offers(SystemCommand command)
            {
                return true;
            }

            public bool Run(SystemCommand command)
            {
                return true;
            }
        }
    }
}
