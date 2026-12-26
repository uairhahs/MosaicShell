using FluentAssertions;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Modules.Slate;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    [Collection("AppPathsIsolation")]
    public sealed class SlateLookTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicSlate_" + Guid.NewGuid().ToString("N"));

        public SlateLookTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        private static ModuleSettingsDocument Page()
        {
            _ = ModuleSettingsSchemas.TryGet("Slate", out ModuleSettingsSchema? schema).Should().BeTrue();
            return schema!.Open();
        }

        private static SlateSettings Saved()
        {
            return ModuleSettingsStore.Load("Slate", () => new SlateSettings());
        }

        [Theory]
        [InlineData("Base")]
        [InlineData("String")]
        [InlineData("CoreUI")]
        [InlineData("Picture")]
        public void Choosing_a_style_fills_in_its_whole_look(string style)
        {
            Page().Set("Style", style);

            SlatePreset preset = SlatePreset.For(style);
            SlateSettings saved = Saved();
            _ = saved.Style.Should().Be(style);
            _ = saved.FirstLine.Should().Be(preset.FirstLine);
            _ = saved.SecondLine.Should().Be(preset.SecondLine);
            _ = saved.AccentColor.Should().Be(preset.AccentColor);
            _ = saved.BackgroundStrength.Should().Be(preset.BackgroundStrength);
        }

        [Fact]
        public void Choosing_a_style_leaves_when_it_shows_alone()
        {
            ModuleSettingsStore.Save("Slate", new SlateSettings { IdleSeconds = 90, PauseGesture = "Ctrl+Alt+P", Picture = "/tmp/a.png" });

            Page().Set("Style", "String");

            SlateSettings saved = Saved();
            _ = saved.IdleSeconds.Should().Be(90);
            _ = saved.PauseGesture.Should().Be("Ctrl+Alt+P");
            _ = saved.Picture.Should().Be("/tmp/a.png");
        }

        [Theory]
        [InlineData("CustomPaper", "Picture")]
        [InlineData("Center", "Base")]
        [InlineData("JD", "Base")]
        [InlineData("CustomVideo", "Base")]
        [InlineData("CustomGroup", "Base")]
        [InlineData("Square", "Base")]
        public void A_file_from_before_the_full_screen_Slate_gets_its_styles_look(string saved, string style)
        {
            _ = Directory.CreateDirectory(Path.Combine(AppPaths.ConfigDirectory, "modules"));
            File.WriteAllText(
                Path.Combine(AppPaths.ConfigDirectory, "modules", "Slate.json"),
                $$"""{ "Style": "{{saved}}", "IdleSeconds": 120, "HideOnFullscreen": false }""");

            SlateSettings loaded = Saved();

            _ = loaded.Style.Should().Be(style);
            _ = loaded.FirstLine.Should().Be(SlatePreset.For(style).FirstLine);
            _ = loaded.IdleSeconds.Should().Be(120);
            _ = loaded.HideOnFullscreen.Should().BeFalse();
        }

        private static void WriteFile(string json)
        {
            string path = ModuleSettingsStore.PathFor("Slate");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }

        [Fact]
        public void Square_is_now_called_Base_and_keeps_its_choices()
        {
            WriteFile("""{ "Version": 1, "Style": "Square", "AccentColor": "#123456", "FirstLine": "Battery" }""");

            SlateSettings loaded = Saved();

            _ = (loaded.Style, loaded.AccentColor, loaded.FirstLine).Should().Be(("Base", "#123456", "Battery"));
            _ = (loaded.ClockLayout, loaded.ClockWeight).Should().Be((SlateClockLayouts.Stacked, SlateClockWeights.Mixed));
        }

        [Theory]
        [InlineData(1, "#123456")]
        [InlineData(0, "#F23400")]
        public void Ninety_becomes_Base_with_a_bold_time_on_one_line(int version, string accent)
        {
            WriteFile($$"""{ "Version": {{version}}, "Style": "Ninety", "AccentColor": "#123456" }""");

            SlateSettings loaded = Saved();

            _ = (loaded.Style, loaded.ClockLayout, loaded.ClockWeight, loaded.AccentColor)
                .Should().Be(("Base", SlateClockLayouts.OneLine, SlateClockWeights.Bold, accent));
        }

        [Fact]
        public void The_clock_settings_are_for_Base()
        {
            ModuleSettingsDocument page = Page();
            foreach (string key in new[] { "ClockLayout", "ClockWeight", "ClockSize", "ClockPlace" })
            {
                page.Set("Style", "Base");
                _ = page.WhyUnused(page.Schema.Row(key)).Should().BeNull();
                page.Set("Style", "Picture");
                _ = page.WhyUnused(page.Schema.Row(key)).Should().Be("Not used by Picture.");
            }
        }

        [Fact]
        public void The_time_is_not_offered_as_a_line_under_a_clock()
        {
            ModuleSettingsDocument page = Page();
            page.Set("Style", "Base");
            _ = page.WhyNot(page.Schema.Row("FirstLine")).Keys.Should().Equal(SlateLines.Time);

            page.Set("Style", "CoreUI");
            _ = page.WhyNot(page.Schema.Row("FirstLine")).Should().BeEmpty();
        }

        [Fact]
        public void Every_style_has_a_layout()
        {
            _ = SlatePreset.All.Select(p => p.Style).Should().Equal(StyleCatalog.IdsFor("Slate"));
            _ = StyleCatalog.IdsFor("Slate").Should().Equal("Base", "String", "CoreUI", "Picture");
        }

        [Theory]
        [InlineData(20, 40, "EIGHT", "FORTY")]
        [InlineData(0, 0, "TWELVE", "O'CLOCK")]
        [InlineData(12, 5, "TWELVE", "OH FIVE")]
        [InlineData(13, 10, "ONE", "TEN")]
        [InlineData(23, 59, "ELEVEN", "FIFTY-NINE")]
        [InlineData(9, 21, "NINE", "TWENTY-ONE")]
        public void The_time_reads_as_words(int hour, int minute, string hourWord, string minuteWord)
        {
            _ = SlateText.InWords(new TimeOnly(hour, minute)).Should().Be((hourWord, minuteWord));
        }

        [Theory]
        [InlineData(4, "Good night")]
        [InlineData(5, "Good morning")]
        [InlineData(12, "Good afternoon")]
        [InlineData(18, "Good evening")]
        [InlineData(22, "Good night")]
        public void The_greeting_follows_the_hour(int hour, string greeting)
        {
            _ = Line(SlateLines.Greeting, hour: hour).Should().Be(greeting);
        }

        [Theory]
        [InlineData(20, "Idle for less than a minute")]
        [InlineData(60, "Idle for 1 minute")]
        [InlineData(780, "Idle for 13 minutes")]
        [InlineData(3600, "Idle for 1 hour")]
        [InlineData(7500, "Idle for 2 hours 5 minutes")]
        public void The_idle_line_says_how_long(int seconds, string text)
        {
            _ = Line(SlateLines.Idle, idle: TimeSpan.FromSeconds(seconds)).Should().Be(text);
        }

        [Fact]
        public void The_battery_line_says_the_charge_and_is_empty_without_a_battery()
        {
            _ = Line(SlateLines.Battery, battery: new BatteryStatus(64, false)).Should().Be("Battery 64%");
            _ = Line(SlateLines.Battery, battery: new BatteryStatus(64, true)).Should().Be("Battery 64%, charging");
            _ = Line(SlateLines.Battery).Should().BeEmpty();
        }

        [Fact]
        public void The_time_line_follows_the_clock_setting()
        {
            SlateMoment evening = new(new DateTime(2026, 1, 2, 20, 5, 0), TimeSpan.Zero, null);
            _ = SlateText.Line(SlateLines.Time, evening, twentyFourHour: true).Should().Be("20:05");
            _ = SlateText.Line(SlateLines.Time, evening, twentyFourHour: false).Should().Be("8:05 PM");
            _ = SlateText.HourAndMinute(evening.Now, twentyFourHour: true).Should().Be(("20", "05"));
            _ = SlateText.HourAndMinute(evening.Now, twentyFourHour: false).Should().Be(("8", "05"));
            _ = SlateText.Line(SlateLines.None, evening, twentyFourHour: true).Should().BeEmpty();
        }

        private static string Line(string kind, int hour = 9, TimeSpan idle = default, BatteryStatus? battery = null)
        {
            return SlateText.Line(kind, new SlateMoment(new DateTime(2026, 1, 2, hour, 0, 0), idle, battery), twentyFourHour: true);
        }

        [Fact]
        public void Input_after_a_quiet_time_wakes_it()
        {
            SlateWake wake = new();
            _ = wake.Woke(TimeSpan.FromSeconds(300)).Should().BeFalse();
            _ = wake.Woke(TimeSpan.FromSeconds(301)).Should().BeFalse();
            _ = wake.Woke(TimeSpan.Zero).Should().BeTrue();
        }

        [Fact]
        public void The_shortcut_that_opened_it_does_not_wake_it()
        {
            SlateWake wake = new();
            _ = wake.Woke(TimeSpan.FromSeconds(0.4)).Should().BeFalse("the shortcut was just pressed");
            _ = wake.Woke(TimeSpan.FromSeconds(0.1)).Should().BeFalse("and its keys are only now let go");
            _ = wake.Woke(TimeSpan.FromSeconds(1.1)).Should().BeFalse();
            _ = wake.Woke(TimeSpan.FromSeconds(0.2)).Should().BeTrue();
        }

        [Fact]
        public void A_desktop_that_reports_no_idle_time_does_not_wake_it()
        {
            SlateWake wake = new();
            _ = wake.Woke(TimeSpan.Zero).Should().BeFalse();
            _ = wake.Woke(TimeSpan.Zero).Should().BeFalse();
        }

        [Fact]
        public void The_pointer_wakes_it_only_once_it_really_moves()
        {
            SlateWake wake = new();
            _ = wake.PointerWoke(500, 500, TimeSpan.Zero).Should().BeFalse("a new window reports where the pointer already is");
            _ = wake.PointerWoke(560, 500, TimeSpan.FromSeconds(0.5)).Should().BeFalse("the hand that opened it is still moving");
            _ = wake.PointerWoke(563, 502, TimeSpan.FromSeconds(5)).Should().BeFalse();
            _ = wake.PointerWoke(590, 500, TimeSpan.FromSeconds(6)).Should().BeTrue();
        }

        [Theory]
        [InlineData("1", 0, 2, true)]
        [InlineData("1", 1, 2, false)]
        [InlineData("2", 1, 2, true)]
        [InlineData("3", 1, 2, true)]
        [InlineData("All", 1, 2, true)]
        [InlineData("nonsense", 0, 2, true)]
        public void The_clock_is_on_the_chosen_screen(string clockOn, int screen, int screens, bool shown)
        {
            _ = SlateScreens.HasClock(clockOn, screen, screens).Should().Be(shown);
        }

        [Fact]
        public void The_battery_is_read_from_the_power_supplies()
        {
            Dictionary<string, string> files = new()
            {
                ["AC/type"] = "Mains\n",
                ["hidpp_battery_0/type"] = "Battery\n",
                ["hidpp_battery_0/scope"] = "Device\n",
                ["hidpp_battery_0/capacity"] = "15\n",
                ["BAT1/type"] = "Battery\n",
                ["BAT1/capacity"] = "81\n",
                ["BAT1/status"] = "Charging\n",
            };

            _ = PowerSupplyPolicy.Read(["AC", "hidpp_battery_0", "BAT1"], (name, file) => files.GetValueOrDefault($"{name}/{file}"))
                .Should().Be(new BatteryStatus(81, true), "a mouse's battery is not the computer's");
            _ = PowerSupplyPolicy.Read(["AC"], (name, file) => files.GetValueOrDefault($"{name}/{file}")).Should().BeNull();
        }

        [Fact]
        public void An_optional_shortcut_can_be_empty_and_never_takes_the_modules_default()
        {
            ModuleSettingsDocument page = Page();
            _ = page.Get("PauseGesture").Should().Be("");

            page.Set("PauseGesture", "Ctrl+Alt+P");
            _ = Saved().PauseGesture.Should().Be("Ctrl+Alt+P");

            page.Set("PauseGesture", "Win+L");
            _ = Saved().PauseGesture.Should().BeEmpty("the OS keeps that one");
        }

        [Fact]
        public void The_picture_row_is_used_only_where_a_style_shows_one()
        {
            ModuleSettingsDocument page = Page();
            page.Set("Style", "Base");
            _ = page.WhyUnused(page.Schema.Row("Picture")).Should().NotBeNull();

            page.Set("Style", "Picture");
            _ = page.WhyUnused(page.Schema.Row("Picture")).Should().BeNull();
            page.Set("Picture", " /tmp/wall.png ");
            _ = Saved().Picture.Should().Be("/tmp/wall.png");
        }
    }
}
