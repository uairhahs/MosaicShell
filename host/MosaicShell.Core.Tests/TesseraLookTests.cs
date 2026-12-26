using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    /// <summary>Fluent and Meter have settings where Tessera used to have near copies of them as styles.</summary>
    public sealed class TesseraLookTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicTesseraLook_" + Guid.NewGuid().ToString("N"));

        public TesseraLookTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        [Theory]
        [InlineData(TesseraVolumePlaces.Beside, false, true, StyleIds.Fluent)]
        [InlineData(TesseraVolumePlaces.Beside, true, false, StyleIds.FluentSplit)]
        [InlineData(TesseraVolumePlaces.Above, false, true, StyleIds.FluentTop)]
        [InlineData(TesseraVolumePlaces.Above, false, false, StyleIds.FluentTopShort)]
        [InlineData(TesseraVolumePlaces.Above, true, true, StyleIds.FluentTopSplit)]
        [InlineData(TesseraVolumePlaces.Above, true, false, StyleIds.FluentTopSplitShort)]
        public void Fluent_is_arranged_by_its_settings(string place, bool split, bool progress, string expected)
        {
            TesseraSettings settings = new() { VolumePlace = place, SplitPanels = split, ShowProgress = progress };

            _ = TesseraLook.LayoutFor(settings).Should().Be(expected);
        }

        [Theory]
        [InlineData(TesseraBarShapes.Pill, StyleIds.Meter)]
        [InlineData(TesseraBarShapes.Wide, StyleIds.MeterWide)]
        [InlineData(TesseraBarShapes.Square, StyleIds.MeterSquare)]
        [InlineData(TesseraBarShapes.Circle, StyleIds.MeterCircle)]
        [InlineData("Hexagon", StyleIds.Meter)]
        public void Meter_takes_the_chosen_bar_shape(string shape, string expected)
        {
            _ = TesseraLook.LayoutFor(new TesseraSettings { Style = StyleIds.Meter, BarShape = shape }).Should().Be(expected);
        }

        [Fact]
        public void Settings_of_one_style_do_not_change_another()
        {
            TesseraSettings settings = new()
            {
                Style = StyleIds.Radial,
                VolumePlace = TesseraVolumePlaces.Above,
                SplitPanels = true,
                BarShape = TesseraBarShapes.Circle,
            };

            _ = TesseraLook.LayoutFor(settings).Should().Be(StyleIds.Radial);
        }

        [Theory]
        [InlineData("Windows11", StyleIds.FluentTop, TesseraArtworkPlaces.Right)]
        [InlineData("Win11", StyleIds.FluentTop, TesseraArtworkPlaces.Right)]
        [InlineData("ModernFlyouts", StyleIds.FluentTopSplit, TesseraArtworkPlaces.Right)]
        [InlineData("Compact", StyleIds.FluentTopSplitShort, TesseraArtworkPlaces.Left)]
        public void A_saved_style_that_Fluent_replaced_becomes_Fluent_set_up_like_it(string saved, string layout, string artwork)
        {
            TesseraSettings settings = LoadSaved($$"""{ "Style": "{{saved}}", "FlyoutScalePercent": 120, "ShowMediaStripOnVolume": true }""");

            _ = settings.Style.Should().Be(StyleIds.Fluent);
            _ = TesseraLook.LayoutFor(settings).Should().Be(layout);
            _ = settings.ArtworkPlace.Should().Be(artwork);
            _ = (settings.FlyoutScalePercent, settings.ShowMediaStripOnVolume).Should().Be((120, true));
        }

        [Fact]
        public void A_saved_Square_becomes_Meters_square_bar_without_the_player()
        {
            TesseraSettings settings = LoadSaved("""{ "Style": "Square", "Position": "TL" }""");

            _ = TesseraLook.LayoutFor(settings).Should().Be(StyleIds.MeterSquare);
            _ = settings.ShowMediaStripOnVolume.Should().BeFalse();
            _ = settings.Position.Should().Be("TL");
        }

        [Fact]
        public void A_replaced_style_is_changed_once_and_later_choices_stay()
        {
            TesseraSettings settings = LoadSaved("""{ "Style": "Square" }""");
            settings.BarShape = TesseraBarShapes.Wide;
            settings.ShowMediaStripOnVolume = true;
            ModuleSettingsStore.Save(ModuleIds.Tessera, settings);

            TesseraSettings again = ModuleSettingsStore.Load(ModuleIds.Tessera, () => new TesseraSettings());

            _ = (again.BarShape, again.ShowMediaStripOnVolume).Should().Be((TesseraBarShapes.Wide, true));
        }

        [Fact]
        public void A_style_Tessera_never_had_becomes_Fluent()
        {
            _ = LoadSaved("""{ "Style": "NoSuchStyle" }""").Style.Should().Be(StyleIds.Fluent);
        }

        [Theory]
        [InlineData(StyleIds.Fluent, "VolumePlace,SplitPanels,ShowProgress,ArtworkPlace")]
        [InlineData(StyleIds.Meter, "BarShape")]
        [InlineData(StyleIds.Radial, "")]
        public void The_page_says_which_look_settings_a_style_uses(string style, string used)
        {
            ModuleSettingsStore.Save(ModuleIds.Tessera, new TesseraSettings { Style = style });
            ModuleSettingsDocument page = ModuleSettingsSchemas.Tessera.Open();
            string[] keys = ["VolumePlace", "SplitPanels", "ShowProgress", "ArtworkPlace", "BarShape"];

            _ = keys.Where(k => page.WhyUnused(page.Schema.Row(k)) is null)
                .Should().Equal(used.Split(',', StringSplitOptions.RemoveEmptyEntries));
        }

        [Fact]
        public void Every_layout_has_its_own_motion_and_size()
        {
            foreach (string layout in TesseraLayoutIds.All)
            {
                TesseraFlyoutStyleProfile profile = TesseraFlyoutTweenTargetCatalog.ResolveProfile(layout);
                _ = profile.RevealKind.Should().NotBe(TesseraFlyoutRevealKind.None, layout);
                _ = profile.VolumeWidthDip.Should().BeGreaterThan(1, layout);
            }

            _ = TesseraLayoutIds.All.Should().HaveCount(15);
        }

        private static TesseraSettings LoadSaved(string json)
        {
            string path = ModuleSettingsStore.PathFor(ModuleIds.Tessera);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
            return ModuleSettingsStore.Load(ModuleIds.Tessera, () => new TesseraSettings());
        }
    }
}
