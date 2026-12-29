using FluentAssertions;
using MosaicShell.Core.Modules.Phono;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    [Collection("AppPathsIsolation")]
    public sealed class PhonoLookTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicPhono_" + Guid.NewGuid().ToString("N"));

        public PhonoLookTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        private static PhonoSettings Saved()
        {
            return ModuleSettingsStore.Load("Phono", () => new PhonoSettings());
        }

        private static PhonoSettings FromFile(string json)
        {
            string path = ModuleSettingsStore.PathFor("Phono");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
            return Saved();
        }

        [Fact]
        public void Only_the_two_redrawn_styles_are_offered()
        {
            _ = StyleCatalog.IdsFor("Phono").Should().Equal("Compact", "Square");
        }

        [Theory]
        [InlineData("Compact", "Compact", 16, false, false)]
        [InlineData("Square", "Square", 20, false, false)]
        [InlineData("BigCirc", "Square", 20, true, false)]
        [InlineData("DoubleCirc", "Square", 20, true, false)]
        [InlineData("Card", "Square", 20, false, false)]
        [InlineData("Windows11", "Square", 8, false, false)]
        [InlineData("Win11", "Square", 8, false, false)]
        [InlineData("Blur", "Compact", 16, false, true)]
        [InlineData("16", "Compact", 16, false, false)]
        [InlineData("Side", "Compact", 16, false, false)]
        [InlineData("Fortnite", "Compact", 16, false, false)]
        [InlineData("MIUI", "Compact", 16, false, false)]
        [InlineData("ModernFlyouts", "Compact", 16, false, false)]
        [InlineData("Neumorphism", "Compact", 16, false, false)]
        public void A_saved_style_opens_as_the_closest_of_the_two(string saved, string style, int corner, bool round, bool colours)
        {
            PhonoSettings now = FromFile($$"""{"Style":"{{saved}}","Background":"Solid","ShowArtist":false}""");

            _ = now.Style.Should().Be(style);
            _ = now.Corner.Should().Be(corner);
            _ = now.RoundCover.Should().Be(round);
            _ = now.CoverColors.Should().Be(colours);
            _ = now.Background.Should().Be("Solid");
            _ = now.ShowArtist.Should().BeFalse();
        }

        [Fact]
        public void A_file_is_brought_up_to_date_once()
        {
            _ = FromFile("""{"Style":"BigCirc"}""");
            PhonoSettings changed = Saved();
            (changed.RoundCover, changed.Corner) = (false, 3);
            ModuleSettingsStore.Save("Phono", changed);

            _ = Saved().RoundCover.Should().BeFalse();
            _ = Saved().Corner.Should().Be(3);
        }

        [Fact]
        public void Choosing_a_style_sets_its_corners_and_leaves_the_rest()
        {
            ModuleSettingsStore.Save("Phono", new PhonoSettings { Version = 1, Scale = 150, RoundCover = true, ShowProgress = false });
            _ = ModuleSettingsSchemas.TryGet("Phono", out ModuleSettingsSchema? page);

            page!.Open().Set("Style", "Square");

            PhonoSettings saved = Saved();
            _ = (saved.Style, saved.Corner, saved.Scale, saved.RoundCover, saved.ShowProgress).Should().Be(("Square", 20, 150, true, false));
        }

        [Fact]
        public void A_cover_gives_two_colours_dark_enough_for_white_text_and_a_light_one()
        {
            CoverColor orange = new(239, 122, 85), cream = new(249, 215, 149), purple = new(59, 47, 92);

            CoverPalette palette = CoverPalette.From(
                [.. Enumerable.Repeat(orange, 60), .. Enumerable.Repeat(purple, 50), .. Enumerable.Repeat(cream, 20)])!;

            CoverColor white = new(255, 255, 255);
            _ = palette.First.ContrastWith(white).Should().BeGreaterThan(4.5);
            _ = palette.Second.Should().Be(purple, "it is dark enough as it is");
            _ = palette.Accent.Should().Be(cream);
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(255, 255, 255)]
        [InlineData(128, 128, 128)]
        [InlineData(255, 255, 0)]
        [InlineData(0, 0, 255)]
        public void A_cover_of_one_colour_stays_readable(byte r, byte g, byte b)
        {
            CoverPalette palette = CoverPalette.From([new CoverColor(r, g, b)])!;

            _ = palette.First.ContrastWith(new CoverColor(255, 255, 255)).Should().BeGreaterThan(4.5);
            _ = palette.Accent.ContrastWith(palette.First).Should().BeGreaterThanOrEqualTo(3);
            _ = palette.Accent.ContrastWith(palette.Second).Should().BeGreaterThanOrEqualTo(3);
        }

        [Fact]
        public void No_pixels_give_no_palette()
        {
            _ = CoverPalette.From([]).Should().BeNull();
        }
    }
}
