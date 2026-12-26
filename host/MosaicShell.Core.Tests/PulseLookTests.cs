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

            page.Set("Style", "Smooth");

            _ = page.Get<string>("VisualizerType").Should().Be(PulseShapes.Orb);
            _ = page.Get<string>("Palette").Should().Be(PulsePalettes.Aurora);
            _ = page.Get<double>("Radius").Should().Be(150);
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
            page.Set("Style", "Screen");
            _ = Used().Should().Contain("WaveWidth").And.NotContain(["Radius", "BarWidth", "FadeWithLoudness", "CornerTopLeft"]);
            _ = page.WhyUnused(schema.Row("Gap")).Should().Be("Only for bars and mosaics.");
            page.Set("Style", "Smooth");
            _ = Used().Should().Contain("Radius").And.NotContain(["BarWidth", "Gap", "WaveWidth"]);
            page.Set("Style", "Boxes");
            _ = Used().Should().Contain(["Gap", "Rounding", "WaveWidth", "FadeWithLoudness", "CornerTopLeft", "CornerTopRight", "CornerBottomLeft", "CornerBottomRight"]).And.NotContain(["Radius", "BarWidth", "Mirror"]);
        }

        [Fact]
        public void A_style_that_is_a_shape_of_its_own_offers_no_other_shape()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Pulse, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            SettingRow shape = schema.Row("VisualizerType");

            foreach (string style in (string[])["Regular", "Gradient", "Circ"])
            {
                page.Set("Style", style);
                _ = page.WhyUnused(shape).Should().BeNull();
                _ = shape.Options.Select(o => o.Value).Except(page.WhyNot(shape).Keys).Should().Equal(PulseShapes.Bar, PulseShapes.Round);
            }

            foreach (string style in (string[])["Smooth", "Screen", "Boxes"])
            {
                page.Set("Style", style);
                _ = page.WhyUnused(shape).Should().StartWith(style);
            }
        }

        [Theory]
        [InlineData("Boxes", "Bar", "Boxes", PulseShapes.Mosaic)]
        [InlineData("Regular", "Wave", "Screen", PulseShapes.Wave)]
        [InlineData("Circ", "Bar", "Circ", PulseShapes.Bar)]
        public void A_saved_style_and_shape_that_do_not_go_together_are_brought_in_line(string style, string shape, string newStyle, string newShape)
        {
            WriteFile($$"""{ "Version": 2, "Style": "{{style}}", "VisualizerType": "{{shape}}", "Bands": 21 }""");

            PulseSettings settings = Load();

            _ = (settings.Style, settings.VisualizerType, settings.Bands).Should().Be((newStyle, newShape, 21));
        }

        [Fact]
        public void The_outer_corners_are_set_together_or_one_by_one()
        {
            _ = ModuleSettingsSchemas.TryGet(ModuleIds.Pulse, out ModuleSettingsSchema? schema).Should().BeTrue();
            ModuleSettingsDocument page = schema!.Open();
            page.Set("Style", "Boxes");
            string[] each = ["CornerTopLeft", "CornerTopRight", "CornerBottomLeft", "CornerBottomRight"];
            IEnumerable<string> Shown()
            {
                return schema.Rows.Where(page.IsShown).Select(r => r.Key).Where(k => k == "CornerAll" || each.Contains(k));
            }

            _ = Shown().Should().Equal("CornerAll");
            page.Set("CornerAll", 40);
            _ = each.Select(page.Get<double>).Should().Equal(40, 40, 40, 40);

            page.Set("Corners", PulseCorners.Each);
            _ = Shown().Should().Equal(each);
            page.Set("CornerTopRight", 80);
            _ = each.Select(page.Get<double>).Should().Equal(40, 80, 40, 40);

            page.Set("Corners", PulseCorners.Same);
            _ = each.Select(page.Get<double>).Should().Equal(40, 40, 40, 40);
        }

        [Theory]
        [InlineData(10, PulseCorners.Same)]
        [InlineData(60, PulseCorners.Each)]
        public void Corners_that_differ_in_the_file_stay_as_they_are(int topRight, string corners)
        {
            WriteFile($$"""{ "Version": 2, "Style": "Boxes", "VisualizerType": "Mosaic", "CornerTopLeft": 10, "CornerTopRight": {{topRight}}, "CornerBottomLeft": 10, "CornerBottomRight": 10 }""");

            PulseSettings settings = Load();

            _ = (settings.Corners, settings.CornerTopLeft, settings.CornerTopRight).Should().Be((corners, 10, topRight));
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

        [Fact]
        public void A_dropped_style_keeps_every_setting_it_had()
        {
            WriteFile("""{ "Version": 1, "Style": "Subtle", "VisualizerType": "Bar", "Bands": 33, "Height": 600, "FadeWithLoudness": true }""");

            PulseSettings settings = Load();

            _ = (settings.Style, settings.Bands, settings.Height, settings.FadeWithLoudness).Should().Be(("Regular", 33, 600, true));
        }

        [Theory]
        [InlineData("Smooth", PulseShapes.Orb)]
        [InlineData("Screen", PulseShapes.Wave)]
        [InlineData("Boxes", PulseShapes.Mosaic)]
        public void A_redrawn_style_starts_with_its_new_sizes_and_keeps_the_sound_level(string style, string shape)
        {
            WriteFile($$"""{ "Version": 1, "Style": "{{style}}", "VisualizerType": "Bar", "Bands": 99, "Sensitivity": 80, "Scale": 150 }""");

            PulseSettings settings = Load();

            _ = (settings.VisualizerType, settings.Bands).Should().Be((shape, PulsePreset.For(style).Bands));
            _ = (settings.Sensitivity, settings.Scale).Should().Be((80, 150));
        }

        [Fact]
        public void A_change_to_another_style_survives_the_redraw()
        {
            WriteFile("""{ "Version": 1, "Style": "Gradient", "VisualizerType": "Bar", "Bands": 99 }""");

            _ = Load().Bands.Should().Be(99);
        }

        private static void Play(PulseMosaic mosaic, IReadOnlyList<double> levels, double seconds)
        {
            for (int tick = 0; tick < seconds * 30; tick++)
            {
                mosaic.Step(levels, 1000.0 / 30);
            }
        }

        [Theory]
        [InlineData(0.0, 1)]
        [InlineData(1.0, 1)]
        [InlineData(null, 1)]
        [InlineData(null, 600)]
        public void The_mosaic_is_always_full_and_no_box_leaves_it(double? level, double seconds)
        {
            PulseSettings settings = Look("Boxes");
            (double width, double height) = PulseGeometry.Size(settings);
            PulseMosaic mosaic = new(settings);

            Play(mosaic, [.. Enumerable.Range(0, settings.Bands).Select(i => level ?? (i % 3 / 2.0))], seconds);
            List<PulseBox> boxes = [.. mosaic.Boxes()];

            _ = boxes.Should().HaveCountGreaterThan(100);
            _ = boxes.Sum(b => b.Width * b.Height).Should().BeApproximately(width * height, 1e-3);
            _ = boxes.Should().OnlyContain(b => b.X >= -1e-6 && b.Y >= -1e-6 && b.X + b.Width <= width + 1e-6 && b.Y + b.Height <= height + 1e-6);
            _ = boxes.Should().OnlyContain(b => b.Width > 1 && b.Height > 1 && b.Energy >= 0 && b.Energy <= 1);
            _ = boxes.Should().OnlyContain(b => b.Position >= 0 && b.Position <= 1);
        }

        [Fact]
        public void A_loud_box_grows_and_passes_its_energy_on()
        {
            PulseSettings settings = Look("Boxes");
            PulseMosaic mosaic = new(settings);
            double[] levels = new double[settings.Bands];
            List<PulseBox> before = [.. mosaic.Boxes()];
            levels[5] = 1;

            Play(mosaic, levels, 0.1);
            List<PulseBox> early = [.. mosaic.Boxes()];
            int reachedEarly = early.Count(b => b.Energy > 0.01);
            Play(mosaic, levels, 1);
            int reachedLater = mosaic.Boxes().Count(b => b.Energy > 0.01);

            int loudest = early.IndexOf(early.MaxBy(b => b.Energy));
            _ = (early[loudest].Width * early[loudest].Height).Should().BeGreaterThan(before[loudest].Width * before[loudest].Height * 1.2);
            _ = reachedLater.Should().BeGreaterThan(reachedEarly);
        }

        [Fact]
        public void The_mosaic_comes_to_rest_where_the_sound_left_it()
        {
            PulseSettings settings = Look("Boxes");
            PulseMosaic mosaic = new(settings);
            double[] silence = new double[settings.Bands];
            List<PulseBox> start = [.. mosaic.Boxes()];

            Play(mosaic, [.. Enumerable.Range(0, settings.Bands).Select(i => i < 6 ? 0.9 : 0.2)], 20);
            _ = mosaic.IsMoving.Should().BeTrue();
            Play(mosaic, silence, 10);
            List<PulseBox> rest = [.. mosaic.Boxes()];
            Play(mosaic, silence, 10);

            _ = mosaic.IsMoving.Should().BeFalse();
            _ = mosaic.Boxes().Should().Equal(rest);
            _ = rest.Zip(start).Average(p => Math.Abs((p.First.Width * p.First.Height / (p.Second.Width * p.Second.Height)) - 1)).Should().BeGreaterThan(0.2);
        }

        [Fact]
        public void Only_a_change_of_size_or_bands_needs_a_new_mosaic()
        {
            PulseSettings settings = Look("Boxes");
            PulseMosaic mosaic = new(settings);

            settings.Palette = PulsePalettes.Ice;
            settings.Sensitivity = 90;
            _ = mosaic.Fits(settings).Should().BeTrue();
            settings.Bands++;
            _ = mosaic.Fits(settings).Should().BeFalse();
        }

        [Fact]
        public void The_orb_is_the_same_on_both_sides_and_stays_inside_its_box()
        {
            PulseSettings settings = Look("Smooth");
            double width = PulseGeometry.Size(settings).Width;
            double[] levels = [.. Enumerable.Range(0, settings.Bands).Select(i => 1 - ((double)i / settings.Bands))];

            List<(double X, double Y)> around = [.. PulseGeometry.Orb(settings, PulseGeometry.OrbLayers[0], levels)];

            _ = around.Should().HaveCount(settings.Bands * 2);
            _ = (around[0].X + around[^1].X).Should().BeApproximately(width, 1e-6);
            _ = around[0].Y.Should().BeApproximately(around[^1].Y, 1e-6).And.BeGreaterThan(width / 2, "the bass is at the bottom");
            _ = around.Should().OnlyContain(p => p.X >= 0 && p.X <= width && p.Y >= 0 && p.Y <= width);
        }

        [Theory]
        [InlineData("Gradient", "Bar", "Gradient", PulseShapes.Bar, PulsePalettes.Ice)]
        [InlineData("Circ", "Bar", "Circ", PulseShapes.Round, PulsePalettes.White)]
        [InlineData("Layered", "Bar", "Regular", PulseShapes.Bar, PulsePalettes.Ember)]
        [InlineData("Chroma", "Bar", "Regular", PulseShapes.Round, PulsePalettes.Rainbow)]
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
            (double width, double height) = PulseGeometry.Size(settings);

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
