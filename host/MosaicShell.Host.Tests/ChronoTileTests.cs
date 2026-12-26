using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chrono;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>The Chrono widget on screen: every style draws, at its own size, and a saved change shows at once.</summary>
    public sealed class ChronoTileTests : HeadlessHostTest
    {
        private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
        {
            public DateTimeOffset Time { get; set; } = now;

            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

            public override DateTimeOffset GetUtcNow()
            {
                return Time;
            }
        }

        private static readonly DateTimeOffset Moment = new(2026, 12, 26, 21, 45, 30, TimeSpan.Zero);

        private static void Save(string style, Action<ChronoSettings>? change = null)
        {
            ChronoSettings settings = ModuleSettingsStore.Load(ModuleIds.Chrono, () => new ChronoSettings());
            ChronoPreset.For(style).ApplyTo(settings);
            change?.Invoke(settings);
            ModuleSettingsStore.Save(ModuleIds.Chrono, settings);
        }

        private static int Drawings(ChronoTileView view)
        {
            DrawingGroup drawn = new();
            using (DrawingContext context = drawn.Open())
            {
                view.Render(context);
            }

            return Count(drawn);
        }

        private static int Count(Drawing drawing)
        {
            return drawing is DrawingGroup group ? group.Children.Sum(Count) : 1;
        }

        [AvaloniaFact]
        public void Every_style_draws_and_the_window_follows_from_one_to_the_next()
        {
            Tiles.TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Chrono, new ChronoTileView(new StoppedClock(Moment), () => false, new FakeSystemAccent()));
            ChronoTileView view = window.GetVisualDescendants().OfType<ChronoTileView>().Single();
            foreach (ChronoPreset preset in ChronoPreset.All)
            {
                Save(preset.Id);
                (double width, double height) = ChronoLayout.Size(ModuleSettingsStore.Load(ModuleIds.Chrono, () => new ChronoSettings()));

                _ = HeadlessPump.Until(() => Math.Abs(view.Bounds.Width - width) < 1 && Math.Abs(view.Bounds.Height - height) < 1)
                    .Should().BeTrue(preset.Id);
                // More than the fill that catches clicks.
                _ = Drawings(view).Should().BeGreaterThan(1, preset.Id);
            }

            window.Close();
        }

        [AvaloniaFact]
        public void A_smaller_scale_makes_a_smaller_window()
        {
            Save("Square");
            Tiles.TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Chrono, new ChronoTileView(new StoppedClock(Moment), () => false, new FakeSystemAccent()));
            _ = HeadlessPump.Until(() => window.ClientSize.Height > 250).Should().BeTrue();

            Save("Square", s => s.Scale = 50);

            _ = HeadlessPump.Until(() => window.ClientSize.Height < 170).Should().BeTrue();
            window.Close();
        }
    }
}
