using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chrono;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    /// <summary>Chrono's styles, what choosing one does to the settings, and what its clocks say and when.</summary>
    public sealed class ChronoLookTests : IDisposable
    {
        private static readonly DateTime Moment = new(2026, 12, 26, 21, 5, 15, 500);
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ChronoLook_" + Guid.NewGuid().ToString("N"));

        public ChronoLookTests()
        {
            AppPaths.SetRootOverride(_root);
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private static ChronoSettings Look(string style, Action<ChronoSettings>? change = null)
        {
            ChronoSettings settings = new();
            ChronoPreset.For(style).ApplyTo(settings);
            change?.Invoke(settings);
            return settings;
        }

        private static ChronoSettings LoadFile(string json)
        {
            string path = ModuleSettingsStore.PathFor(ModuleIds.Chrono);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
            return ModuleSettingsStore.Load(ModuleIds.Chrono, () => new ChronoSettings());
        }

        [Fact]
        public void Every_style_on_offer_has_a_clock()
        {
            _ = ChronoPreset.All.Select(p => p.Id).Should().BeEquivalentTo(StyleCatalog.IdsFor(ModuleIds.Chrono));
        }

        [Fact]
        public void Choosing_a_style_fills_in_its_colours_and_keeps_the_rest()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Chrono, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            page.Set("TwentyFourHour", false);
            page.Set("Scale", 150d);

            page.Set("Style", "Measure");

            ChronoSettings saved = ModuleSettingsStore.Load(ModuleIds.Chrono, () => new ChronoSettings());
            _ = (saved.Style, saved.TextColor, saved.AccentColor).Should().Be(("Measure", "#FFFFFF", "#FFFFFF"));
            _ = (saved.TwentyFourHour, saved.Scale).Should().Be((false, 150));
        }

        [Fact]
        public void A_file_from_before_the_clocks_gets_its_styles_colours_and_keeps_its_choices()
        {
            ChronoSettings settings = LoadFile("""{"Style":"Measure","TwentyFourHour":false,"ShowSeconds":false}""");

            _ = (settings.FillColor, settings.TwentyFourHour, settings.ShowSeconds).Should().Be(("#101010", false, false));
        }

        [Fact]
        public void Measure_with_two_colours_looks_the_same_with_three()
        {
            ChronoSettings settings = LoadFile("""{"Version":1,"Style":"Measure","TextColor":"#FFE637","AccentColor":"#203040"}""");

            _ = (settings.TextColor, settings.AccentColor, settings.FillColor).Should().Be(("#FFE637", "#FFE637", "#203040"));
            _ = settings.Upgrade().Should().BeFalse("it is only done once");
        }

        [Theory]
        [InlineData("Arc", ChronoRings.Date, ChronoDigits.None)]
        [InlineData("Graph", ChronoRings.Clock, ChronoDigits.Inside)]
        [InlineData("Square", ChronoRings.Clock, ChronoDigits.None)]
        public void A_clock_saved_before_the_redraw_opens_as_close_to_it_as_it_can(string style, string ring, string digits)
        {
            ChronoSettings settings = LoadFile($$"""{"Version":1,"Style":"{{style}}"}""");
            _ = (settings.RingAround, settings.Digits).Should().Be((ring, digits));

            (settings.RingAround, settings.Digits) = (ChronoRings.Clock, ChronoDigits.Below);
            ModuleSettingsStore.Save(ModuleIds.Chrono, settings);
            ChronoSettings again = ModuleSettingsStore.Load(ModuleIds.Chrono, () => new ChronoSettings());
            _ = (again.RingAround, again.Digits).Should().Be((ChronoRings.Clock, ChronoDigits.Below));
        }

        [Fact]
        public void The_clock_grows_for_an_arc_over_the_date_and_for_digits_below()
        {
            _ = ChronoLayout.Size(Look("Arc", s => s.RingAround = ChronoRings.Date)).Height.Should().BeGreaterThan(ChronoLayout.Size(Look("Arc")).Height);
            _ = ChronoLayout.Size(Look("Graph", s => s.Digits = ChronoDigits.Below)).Height.Should().BeGreaterThan(ChronoLayout.Size(Look("Graph")).Height);
            _ = ChronoLayout.Size(Look("Graph", s => s.Digits = ChronoDigits.Inside)).Should().Be(ChronoLayout.Size(Look("Graph")));
        }

        [Fact]
        public void The_24_hour_choice_matters_to_Graph_only_with_digits()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Chrono, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            page.Set("Style", "Graph");
            _ = page.WhyUnused(schema.Row("TwentyFourHour")).Should().NotBeNull();

            page.Set("Digits", ChronoDigits.Below);

            _ = page.WhyUnused(schema.Row("TwentyFourHour")).Should().BeNull();
        }

        [Fact]
        public void Sixteen_becomes_Smart_with_the_date_above()
        {
            ChronoSettings settings = LoadFile("""{"Version":1,"Style":"16","TextColor":"#FFE637","ShowDate":false,"Scale":150}""");

            _ = (settings.Style, settings.DateAbove, settings.TextColor, settings.ShowDate, settings.Scale)
                .Should().Be(("Smart", true, "#FFE637", false, 150));
        }

        [Fact]
        public void A_changed_colour_is_kept_when_the_file_is_read_again()
        {
            ChronoSettings settings = Look("Measure", s => s.TextColor = "#102030");
            _ = settings.Upgrade();
            settings.TextColor = "#102030";
            ModuleSettingsStore.Save(ModuleIds.Chrono, settings);

            _ = ModuleSettingsStore.Load(ModuleIds.Chrono, () => new ChronoSettings()).TextColor.Should().Be("#102030");
        }

        [Theory]
        [InlineData("Tech")]
        [InlineData("CircTech")]
        public void A_clock_that_was_dropped_becomes_a_white_Square_and_keeps_its_choices(string dropped)
        {
            ChronoSettings settings = LoadFile($$"""
                {"Version":1,"Style":"{{dropped}}","TextColor":"#FFE637","AccentColor":"#C8362E","Scale":150,"TwentyFourHour":false}
                """);

            _ = (settings.Style, settings.TextColor, settings.AccentColor).Should().Be(("Square", "#FFFFFF", "#FFFFFF"));
            _ = (settings.Scale, settings.TwentyFourHour).Should().Be((150, false));
        }

        [Fact]
        public void An_unknown_style_and_a_size_out_of_range_are_put_right()
        {
            ChronoSettings settings = LoadFile("""{"Version":1,"Style":"Sundial","Scale":9000}""");

            _ = (settings.Style, settings.Scale).Should().Be(("Square", ChronoSettings.MaxScale));
        }

        [Theory]
        [InlineData("Square", "ShowSeconds", true)]
        [InlineData("Smart", "ShowSeconds", false)]
        [InlineData("Graph", "ShowDate", true)]
        [InlineData("Arc", "ShowDate", false)]
        [InlineData("Square", "AccentColor", true)]
        [InlineData("Arc", "AccentColor", false)]
        [InlineData("Measure", "FillColor", false)]
        [InlineData("Arc", "FillColor", true)]
        [InlineData("Smart", "DateAbove", false)]
        [InlineData("Arc", "DateAbove", true)]
        [InlineData("Arc", "RingAround", false)]
        [InlineData("Graph", "RingAround", true)]
        [InlineData("Graph", "Digits", false)]
        [InlineData("Arc", "Digits", true)]
        [InlineData("Graph", "TwentyFourHour", true)]
        [InlineData("Arc", "Upright", true)]
        [InlineData("Measure", "Upright", false)]
        [InlineData("Text", "SmoothMotion", true)]
        [InlineData("Measure", "SmoothMotion", false)]
        public void A_setting_the_style_does_not_use_is_greyed_out_with_the_reason(string style, string key, bool unused)
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Chrono, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            page.Set("Style", style);

            _ = (page.WhyUnused(schema.Row(key)) is not null).Should().Be(unused);
        }

        [Theory]
        [InlineData(true, "21", "05")]
        [InlineData(false, "09", "05")]
        public void The_digits_follow_the_clock_choice(bool twentyFourHour, string hour, string minute)
        {
            _ = ChronoText.Digits(Moment, twentyFourHour).Should().Be((hour, minute));
        }

        [Fact]
        public void The_time_in_words_has_a_quiet_hour_and_a_capital_minute()
        {
            _ = ChronoText.Words(new DateTime(2026, 1, 1, 23, 55, 0)).Should().Be(("eleven", "Fifty-five"));
            _ = ChronoText.Words(new DateTime(2026, 1, 1, 8, 0, 0)).Should().Be(("eight", "O'clock"));
        }

        [Fact]
        public void Hands_point_where_a_clocks_do()
        {
            ChronoHands hands = ChronoLayout.Hands(new DateTime(2026, 1, 1, 15, 30, 45), smooth: false);

            _ = (hands.Hour, hands.Minute, hands.Second).Should().Be((105, 180, 270));
        }

        [Fact]
        public void The_minute_fills_smoothly_or_once_a_second()
        {
            _ = ChronoLayout.MinutePassed(Moment, smooth: true).Should().BeApproximately(15.5 / 60, 1e-9);
            _ = ChronoLayout.MinutePassed(Moment, smooth: false).Should().BeApproximately(15.0 / 60, 1e-9);
        }

        [Fact]
        public void Only_a_moving_style_is_drawn_many_times_a_second()
        {
            _ = ChronoLayout.WaitMs(Look("Measure"), Moment, reducedMotion: false).Should().BeLessThan(50);
            _ = ChronoLayout.WaitMs(Look("Measure"), Moment, reducedMotion: true).Should().BeInRange(500, 520);
            _ = ChronoLayout.WaitMs(Look("Measure", s => s.SmoothMotion = false), Moment, reducedMotion: false).Should().BeInRange(500, 520);
            _ = ChronoLayout.WaitMs(Look("Square"), Moment, reducedMotion: false).Should().BeInRange(500, 520);
        }

        [Fact]
        public void A_style_without_seconds_is_drawn_again_only_when_the_minute_changes()
        {
            ChronoSettings square = Look("Square");
            ChronoSettings smart = Look("Smart", s => s.ShowSeconds = true);

            _ = ChronoLayout.LooksTheSame(square, Moment, Moment.AddSeconds(1)).Should().BeTrue();
            _ = ChronoLayout.LooksTheSame(square, Moment, Moment.AddMinutes(1)).Should().BeFalse();
            _ = ChronoLayout.LooksTheSame(smart, Moment, Moment.AddSeconds(1)).Should().BeFalse();
            _ = ChronoLayout.LooksTheSame(Look("Measure"), Moment, Moment.AddMilliseconds(33)).Should().BeFalse();
        }

        [Fact]
        public void Clock_hands_without_the_seconds_stand_still()
        {
            ChronoSettings settings = Look("Graph", s => s.ShowSeconds = false);

            _ = ChronoLayout.WaitMs(settings, Moment, reducedMotion: false).Should().BeInRange(500, 520);
            _ = ChronoLayout.LooksTheSame(settings, Moment, Moment.AddSeconds(1)).Should().BeTrue();
        }

        [Fact]
        public void Showing_the_seconds_makes_the_clock_wider()
        {
            ChronoSettings less = Look("Smart", s => s.ShowSeconds = false);
            ChronoSettings more = Look("Smart", s => s.ShowSeconds = true);

            _ = ChronoLayout.Size(more).Width.Should().BeGreaterThan(ChronoLayout.Size(less).Width);
        }

        [Fact]
        public void A_lying_measure_is_the_upright_one_turned()
        {
            (double width, double height) = ChronoLayout.Size(Look("Measure"));

            _ = ChronoLayout.Size(Look("Measure", s => s.Upright = false)).Should().Be((height, width));
        }

        [Fact]
        public void Resizing_picks_the_scale_that_fits_the_room()
        {
            ChronoSettings settings = Look("Square");
            (double width, double height) = ChronoLayout.Size(settings);

            _ = ChronoLayout.ScaleToFit(settings, width * 2, height * 3).Should().Be(200);
            _ = ChronoLayout.ScaleToFit(settings, 1, 1).Should().Be(ChronoSettings.MinScale);
        }
    }
}
