using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    /// <summary>Pulse's styles, what choosing one does to the settings, and where each shape draws.</summary>
    public sealed class PulseLookTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "PulseLook_" + Guid.NewGuid().ToString("N"));

        public PulseLookTests()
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

        private static PulseSettings Load()
        {
            return ModuleSettingsStore.Load(ModuleIds.Pulse, () => new PulseSettings());
        }

        private static PulseSettings Look(string style)
        {
            PulseSettings settings = new();
            PulsePreset.For(style).ApplyTo(settings);
            return settings;
        }

        private static void WriteFile(string json)
        {
            string path = ModuleSettingsStore.PathFor(ModuleIds.Pulse);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }

        [Fact]
        public void Every_style_on_offer_has_a_look_of_its_own()
        {
            _ = PulsePreset.All.Select(p => p.Id).Should().Equal(StyleCatalog.IdsFor(ModuleIds.Pulse));
            _ = PulsePreset.All.Select(p => p with { Id = "" }).Should().OnlyHaveUniqueItems();
        }

        [Fact]
        public void Choosing_a_style_fills_in_the_other_settings_and_leaves_the_sound_level()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Pulse, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            page.Set("Sensitivity", 80);

            page.Set("Style", "Chroma");

            _ = page.Get<string>("VisualizerType").Should().Be(PulseShapes.Round);
            _ = page.Get<string>("Palette").Should().Be(PulsePalettes.Rainbow);
            _ = page.Get<double>("BarWidth").Should().Be(5);
            _ = page.Get<double>("Sensitivity").Should().Be(80);
        }

        [Fact]
        public void Settings_the_shape_makes_no_use_of_are_greyed_out_with_a_reason()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Pulse, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            List<string> Used()
            {
                return [.. schema.Rows.Where(r => page.WhyUnused(r) is null).Select(r => r.Key)];
            }

            _ = Used().Should().Contain(["Mirror", "Gap", "Rounding"]).And.NotContain(["Radius", "WaveWidth"]);
            page.Set("VisualizerType", PulseShapes.Round);
            _ = Used().Should().Contain(["Radius", "BarWidth"]).And.NotContain(["Mirror", "Gap", "WaveWidth"]);
            page.Set("VisualizerType", PulseShapes.Wave);
            _ = Used().Should().Contain("WaveWidth").And.NotContain(["Radius", "BarWidth", "FadeWithLoudness"]);
            _ = page.WhyUnused(schema.Row("Gap")).Should().Be("Only for bars.");
        }

        [Fact]
        public void The_colour_pickers_are_for_custom_colours()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Pulse, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();

            _ = page.WhyUnused(schema.Row("FirstColor")).Should().NotBeNull();
            page.Set("Palette", PulsePalettes.Custom);
            _ = page.WhyUnused(schema.Row("FirstColor")).Should().BeNull();
            _ = page.WhyUnused(schema.Row("LastColor")).Should().BeNull();
        }

        [Theory]
        [InlineData("Boxes", false)]
        [InlineData("Regular", true)]
        [InlineData("Smooth", true)]
        public void Waves_are_not_offered_for_a_style_that_only_lights_up(string style, bool offered)
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Pulse, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            page.Set("Style", style);

            IReadOnlyDictionary<string, string> reasons = page.WhyNot(schema.Row("VisualizerType"));

            _ = reasons.Keys.Should().Equal(offered ? [] : [PulseShapes.Wave]);
            if (!offered)
            {
                _ = page.Invoking(p => p.Set("VisualizerType", PulseShapes.Wave)).Should().Throw<ArgumentException>();
            }
        }

        [Fact]
        public void A_saved_shape_the_style_cannot_have_goes_back_to_its_own()
        {
            WriteFile("""{ "Version": 1, "Style": "Boxes", "VisualizerType": "Wave" }""");

            _ = Load().VisualizerType.Should().Be(PulseShapes.Bar);
        }

        [Theory]
        [InlineData("Gradient", "Bar", "Gradient", PulseShapes.Bar, PulsePalettes.Ice)]
        [InlineData("Circ", "Bar", "Circ", PulseShapes.Round, PulsePalettes.White)]
        [InlineData("Regular", "Round", "Regular", PulseShapes.Round, PulsePalettes.White)]
        [InlineData("DEFAULT", "Bar", "Regular", PulseShapes.Bar, PulsePalettes.White)]
        public void A_file_from_before_the_looks_existed_gets_the_look_of_its_style(
            string style, string shape, string expectedStyle, string expectedShape, string palette)
        {
            WriteFile($$"""{ "Style": "{{style}}", "VisualizerType": "{{shape}}" }""");

            PulseSettings settings = Load();

            _ = settings.Style.Should().Be(expectedStyle);
            _ = settings.VisualizerType.Should().Be(expectedShape);
            _ = settings.Palette.Should().Be(palette);
            _ = settings.Bands.Should().BeGreaterThan(0);
        }

        [Fact]
        public void A_look_that_was_dropped_becomes_Regular_with_bars_that_can_be_seen()
        {
            WriteFile("""{ "Version": 1, "Style": "Tech", "VisualizerType": "Bar", "Bands": 10, "Height": 0, "BarWidth": 50, "Sensitivity": 80 }""");

            PulseSettings settings = Load();

            _ = (settings.Style, settings.Height, settings.Bands, settings.BarWidth).Should().Be(("Regular", 400, 50, 10));
            _ = settings.Sensitivity.Should().Be(80);
        }

        [Fact]
        public void A_change_made_after_choosing_a_style_is_kept()
        {
            PulseSettings settings = Load();
            settings.Bands = 77;
            ModuleSettingsStore.Save(ModuleIds.Pulse, settings);

            _ = Load().Bands.Should().Be(77);
        }

        [Fact]
        public void Numbers_edited_by_hand_are_kept_within_range()
        {
            WriteFile("""{ "Version": 1, "Bands": -5, "BarWidth": 100000, "Smoothing": -1, "Radius": 0 }""");

            PulseSettings settings = Load();

            _ = settings.Bands.Should().Be(PulseSettings.MinBands);
            _ = settings.BarWidth.Should().Be(PulseSettings.MaxBarWidth);
            _ = settings.Smoothing.Should().Be(0);
            _ = settings.Radius.Should().Be(PulseSettings.MinRadius);
        }

        [Fact]
        public void Saving_settings_says_whose_they_are()
        {
            List<string> saved = [];
            ModuleSettingsStore.Saved += saved.Add;
            try
            {
                ModuleSettingsStore.Save(ModuleIds.Pulse, new PulseSettings());
            }
            finally
            {
                ModuleSettingsStore.Saved -= saved.Add;
            }

            _ = saved.Should().Contain(ModuleIds.Pulse);
        }

        public static TheoryData<string, string> BarLooks()
        {
            TheoryData<string, string> looks = [];
            foreach (PulsePreset preset in PulsePreset.All.Where(p => p.Shape == PulseShapes.Bar))
            {
                foreach (string mirror in new[] { PulseMirrors.None, PulseMirrors.Horizontal, PulseMirrors.Vertical, PulseMirrors.Both, PulseMirrors.Reflection })
                {
                    looks.Add(preset.Id, mirror);
                }
            }

            return looks;
        }

        [Theory]
        [MemberData(nameof(BarLooks))]
        public void Bars_fill_their_box_and_never_leave_it(string style, string mirror)
        {
            PulseSettings settings = Look(style);
            settings.Mirror = mirror;
            (double width, double height) = PulseGeometry.Size(settings);

            // Quiet bars rest on the base line; loud ones reach the edges, and some styles lift them off the line.
            List<PulseBar> bars =
            [
                .. PulseGeometry.Bars(settings, new double[settings.Bands]),
                .. PulseGeometry.Bars(settings, [.. Enumerable.Repeat(1.0, settings.Bands)]),
            ];

            _ = bars.Min(b => b.X).Should().BeApproximately(0, 1e-6);
            _ = bars.Max(b => b.X + b.Width).Should().BeApproximately(width, 1e-6);
            _ = bars.Min(b => b.Y).Should().BeApproximately(0, 1e-6);
            _ = bars.Max(b => b.Y + b.Height).Should().BeApproximately(height, 1e-6);
        }

        [Fact]
        public void Mirrored_sideways_the_bass_meets_in_the_middle()
        {
            PulseSettings settings = Look("Regular");
            settings.Mirror = PulseMirrors.Horizontal;
            double middle = PulseGeometry.Size(settings).Width / 2;

            List<PulseBar> bass = [.. PulseGeometry.Bars(settings, new double[settings.Bands]).Where(b => b.Band == 0)];

            _ = bass.Should().HaveCount(2);
            _ = bass.Should().OnlyContain(b => Math.Abs(b.X + (b.Width / 2) - middle) <= settings.BarWidth + settings.Gap);
        }

        [Fact]
        public void A_circle_reaches_its_radius_plus_its_height()
        {
            PulseSettings settings = Look("Circ");
            double centre = PulseGeometry.Size(settings).Width / 2;

            PulseSpoke first = PulseGeometry.Spokes(settings, [.. Enumerable.Repeat(1.0, settings.Bands)]).First();

            _ = (centre - first.InnerX).Should().BeApproximately(settings.Radius, 1e-6, "the first bar points left");
            _ = (centre - first.OuterX).Should().BeApproximately(settings.Radius + 10 + settings.Height, 1e-6);
        }

        [Fact]
        public void A_wave_spans_the_width_and_its_loudest_point_reaches_the_top()
        {
            PulseSettings settings = Look("Screen");

            List<(double X, double Y)> edge = [.. PulseGeometry.Wave(settings, PulseGeometry.WaveLayers[0], [0, 1, 0])];

            _ = edge.Select(p => p.X).Should().Equal(0, settings.WaveWidth / 2.0, settings.WaveWidth);
            _ = edge[1].Y.Should().BeApproximately(0, 1e-6);
        }

        [Theory]
        [InlineData(1, 1, 100)]
        [InlineData(2, 2, 200)]
        [InlineData(2, 0.5, 50)]
        [InlineData(9, 9, PulseSettings.MaxScale)]
        [InlineData(0.01, 0.01, PulseSettings.MinScale)]
        public void Resizing_the_widget_scales_the_drawing_to_what_fits(double across, double down, int percent)
        {
            PulseSettings settings = Look("Boxes");
            (double width, double height) = PulseGeometry.TiltedSize(settings);

            _ = PulseGeometry.ScaleToFit(settings, width * across, height * down).Should().Be(percent);
        }

        [Fact]
        public void Choosing_a_style_keeps_the_overall_size()
        {
            PulseSettings settings = Look("Regular");
            settings.Scale = 150;

            PulsePreset.For("Circ").ApplyTo(settings);

            _ = settings.Scale.Should().Be(150);
        }

        [Fact]
        public void Colours_blend_from_the_first_bar_to_the_last()
        {
            _ = PulsePalettes.At(new() { Palette = PulsePalettes.Ice }, 0, default).Should().Be((234, 234, 234));
            _ = PulsePalettes.At(new() { Palette = PulsePalettes.Ice }, 1, default).Should().Be((108, 230, 255));
            _ = PulsePalettes.At(new() { Palette = PulsePalettes.Ice }, 0.5, default).Should().Be((171, 232, 244));
            _ = PulsePalettes.At(new() { Palette = PulsePalettes.Accent }, 0.5, (1, 2, 3)).Should().Be((1, 2, 3));
        }

        [Fact]
        public void Custom_colours_run_from_the_first_to_the_last()
        {
            PulseSettings settings = new() { Palette = PulsePalettes.Custom, FirstColor = "#000000", LastColor = "#6480FF" };

            _ = PulsePalettes.At(settings, 0, default).Should().Be((0, 0, 0));
            _ = PulsePalettes.At(settings, 0.5, default).Should().Be((50, 64, 128));
            _ = PulsePalettes.At(settings, 1, default).Should().Be((100, 128, 255));

            settings.LastColor = "nonsense";
            _ = PulsePalettes.At(settings, 1, (1, 2, 3)).Should().Be((1, 2, 3));
        }
    }
}
