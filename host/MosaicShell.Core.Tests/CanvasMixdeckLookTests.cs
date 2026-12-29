using FluentAssertions;
using MosaicShell.Core.Modules.Canvas;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Core.Styles;

namespace MosaicShell.Core.Tests
{
    [Collection("AppPathsIsolation")]
    public sealed class CanvasMixdeckLookTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MosaicLooks_" + Guid.NewGuid().ToString("N"));

        public CanvasMixdeckLookTests()
        {
            AppPaths.SetRootOverride(_root);
            AppPaths.EnsureLayout();
        }

        public void Dispose()
        {
            AppPaths.ClearRootOverride();
            try { Directory.Delete(_root, true); } catch { /* ignore */ }
        }

        private static T FromFile<T>(string id, string json) where T : class, new()
        {
            string path = ModuleSettingsStore.PathFor(id);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
            return ModuleSettingsStore.Load(id, () => new T());
        }

        [Fact]
        public void Faders_and_Trend_come_first()
        {
            _ = StyleCatalog.IdsFor("Mixdeck").Should().Equal("Faders", "Lines", "Fluent", "FullScreen");
            _ = StyleCatalog.IdsFor("Canvas").Should().Equal("Trend", "Text", "Plain");
            _ = new MixdeckSettings().Style.Should().Be(StyleCatalog.DefaultFor("Mixdeck"));
            _ = new CanvasSettings().Style.Should().Be(StyleCatalog.DefaultFor("Canvas"));
        }

        [Theory]
        [InlineData("Fluent", "Default", "Faders", 20, "NativeTranslucency", false)]
        [InlineData("Square", "Midnight", "Faders", 20, "NativeTranslucency", false)]
        [InlineData("Rounded", "Light", "Faders", 28, "NativeTranslucency", true)]
        [InlineData("Solid", "Frost", "Faders", 4, "Solid", true)]
        [InlineData("Fluent10", "Dark", "Fluent", 4, "NativeTranslucency", false)]
        [InlineData("Fluent11", "Accent", "Fluent", 12, "NativeTranslucency", false)]
        public void A_saved_mixer_opens_as_the_closest_style(string saved, string scheme, string style, int corner, string background, bool light)
        {
            MixdeckSettings now = FromFile<MixdeckSettings>("Mixdeck", $$"""{"Style":"{{saved}}","ColorScheme":"{{scheme}}","HotkeyGesture":"Ctrl+Alt+M"}""");

            _ = (now.Style, now.Corner, now.Background, now.Light).Should().Be((style, corner, background, light));
            _ = now.HotkeyGesture.Should().Be("Ctrl+Alt+M");
            _ = File.ReadAllText(ModuleSettingsStore.PathFor("Mixdeck")).Should().NotContain("ColorScheme");
        }

        [Fact]
        public void Fluent_chosen_now_stays()
        {
            MixdeckSettings settings = new();
            MixdeckLook.Choose(settings, "Fluent");
            settings.Version = 1;
            ModuleSettingsStore.Save("Mixdeck", settings);

            _ = ModuleSettingsStore.Load("Mixdeck", () => new MixdeckSettings()).Style.Should().Be("Fluent");
        }

        [Theory]
        [InlineData("DEFAULT", false)]
        [InlineData("Compact", true)]
        public void A_saved_Canvas_opens_as_Trend(string saved, bool compact)
        {
            CanvasSettings now = FromFile<CanvasSettings>("Canvas", $$"""{"Style":"{{saved}}","Background":"Solid","ShowDisk":false}""");

            _ = (now.Style, now.Compact, now.Background, now.ShowDisk).Should().Be(("Trend", compact, "Solid", false));
        }

        [Fact]
        public void Plain_is_drawn_on_the_wallpaper_and_the_others_on_a_card()
        {
            CanvasSettings settings = new() { Background = "Frosted" };

            CanvasLook.Choose(settings, "Plain");
            _ = settings.Background.Should().Be("None");
            CanvasLook.Choose(settings, "Text");
            _ = settings.Background.Should().Be("NativeTranslucency");
        }

        [Theory]
        [InlineData(68, 931, 92.7, "68 GB free")]
        [InlineData(1240, 2000, 38, "1.2 TB free")]
        [InlineData(10, 0, 0, "10 GB free")]
        public void A_drive_says_how_full_it_is(double free, double total, double used, string says)
        {
            DiskMetric drive = new("C:", free, total);

            _ = CanvasFigures.UsedPercent(drive).Should().BeApproximately(used, 0.1);
            _ = CanvasFigures.Free(drive).Replace(',', '.').Should().Be(says);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(50, 12)]
        [InlineData(100, 24)]
        public void A_bar_of_slashes_always_has_a_start(double percent, int lit)
        {
            _ = CanvasFigures.Lit(percent, 24).Should().Be(lit);
        }

        [Fact]
        public void A_history_looks_back_as_far_as_it_is_asked_to()
        {
            FigureHistory history = new();
            DateTimeOffset start = DateTimeOffset.UnixEpoch.AddDays(1);
            for (int second = 0; second < 4000; second++)
            {
                // Busy for the last ten minutes.
                history.Add(start.AddSeconds(second), second >= 3400 ? 80 : 20);
            }

            _ = history.Last(1).Should().HaveCount(60).And.OnlyContain(p => p.Value == 80);
            _ = history.Last(5).Should().HaveCount(60).And.OnlyContain(p => p.Value == 80);
            IReadOnlyList<(double At, double Value)> hour = history.Last(60);
            _ = hour.Should().HaveCountGreaterThanOrEqualTo(59);
            _ = (hour[^1].At, hour[^1].Value, hour[0].Value).Should().Be((1, 80, 20));
            _ = hour.Select(p => p.At).Should().BeInAscendingOrder();
        }

        [Fact]
        public void A_history_leaves_out_what_it_did_not_see_and_starts_again_when_the_clock_is_set_back()
        {
            FigureHistory history = new();
            DateTimeOffset start = DateTimeOffset.UnixEpoch.AddDays(1);
            history.Add(start, 10);
            history.Add(start.AddMinutes(30), 30);
            _ = history.Last(60).Should().HaveCount(2);
            _ = history.Last(1).Should().Equal((1, 30));

            history.Add(start.AddMinutes(-90), 50);
            _ = history.Last(60).Should().Equal((1, 50));
        }

        [Theory]
        [InlineData(15, 15)]
        [InlineData(7, 1)]
        public void Canvas_looks_back_over_one_of_its_spans(int saved, int now)
        {
            _ = FromFile<CanvasSettings>("Canvas", $$"""{"Version":1,"Style":"Trend","Minutes":{{saved}}}""").Minutes.Should().Be(now);
        }
    }
}
