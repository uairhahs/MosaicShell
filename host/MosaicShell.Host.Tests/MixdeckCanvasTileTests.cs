using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Canvas;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>Mixdeck and Canvas on screen: levels that follow the hand and the system, and windows that fit what they show.</summary>
    public sealed class MixdeckCanvasTileTests : HeadlessHostTest
    {
        private readonly HostServices _services = HostServicesFakes.Create();

        private FakeAppAudioService Apps => (FakeAppAudioService)_services.AppAudio;

        private TileOverlayWindow Open(string id)
        {
            TileOverlayWindow window = WidgetWindows.Open(id, services: _services);
            HeadlessPump.For(50);
            return window;
        }

        private static T Named<T>(TileOverlayWindow window, string name) where T : Control
        {
            return window.GetVisualDescendants().OfType<T>().Single(c => AutomationProperties.GetName(c) == name);
        }

        private static Point On(TileOverlayWindow window, Control control, double x, double y)
        {
            return control.TranslatePoint(new Point(control.Bounds.Width * x, control.Bounds.Height * y), window)!.Value;
        }

        private static void Style(string style)
        {
            MixdeckSettings settings = ModuleSettingsStore.Load(ModuleIds.Mixdeck, () => new MixdeckSettings());
            MixdeckLook.Choose(settings, style);
            ModuleSettingsStore.Save(ModuleIds.Mixdeck, settings);
        }

        [AvaloniaTheory]
        [InlineData("Faders", 0.5, 0.0)]
        [InlineData("Lines", 1.0, 0.5)]
        [InlineData("Fluent", 1.0, 0.5)]
        public void Dragging_an_apps_level_to_its_end_sets_it_full(string style, double x, double y)
        {
            Apps.Sessions.AddRange([new("a", "Browser", 0.3, false), new("b", "Music", 0.4, false)]);
            Style(style);
            TileOverlayWindow window = Open(ModuleIds.Mixdeck);
            LevelLine line = Named<LevelLine>(window, "Music volume");

            window.MouseDown(On(window, line, 0.5, 0.5), MouseButton.Left);
            window.MouseMove(On(window, line, x, y));
            HeadlessPump.For(30);
            // The list is asked again while the hand still holds the level.
            Apps.SetVolume("a", 0.9);
            HeadlessPump.For(30);
            window.MouseUp(On(window, line, x, y), MouseButton.Left);

            _ = Apps.Sessions[1].Volume.Should().Be(1);
            _ = Named<LevelLine>(window, "Browser volume").Value.Should().Be(0.9);
            window.Close();
        }

        [AvaloniaFact]
        public void The_keyboard_moves_a_level_and_an_icon_mutes()
        {
            Apps.Sessions.Add(new("a", "Browser", 0.3, false));
            TileOverlayWindow window = Open(ModuleIds.Mixdeck);

            _ = Named<LevelLine>(window, "Volume").Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            _ = _services.Audio.MasterVolume.Should().BeApproximately(0.55, 0.001);

            Point mute = On(window, Named<Button>(window, "Mute Browser"), 0.5, 0.5);
            window.MouseDown(mute, MouseButton.Left);
            window.MouseUp(mute, MouseButton.Left);
            HeadlessPump.For(30);
            _ = Apps.Sessions[0].IsMuted.Should().BeTrue();
            _ = Named<Button>(window, "Unmute Browser").Should().NotBeNull();
            window.Close();
        }

        [AvaloniaFact]
        public void The_mixer_grows_with_the_apps_until_they_scroll()
        {
            TileOverlayWindow window = Open(ModuleIds.Mixdeck);
            double Width(int apps)
            {
                Apps.Sessions.Clear();
                Apps.Sessions.AddRange(Enumerable.Range(0, apps).Select(i => new AppAudioSession("s" + i, "App " + i, 0.5, false)));
                // Any change makes the mixer ask for the list again.
                _services.Audio.MasterVolume = 0.5;
                HeadlessPump.For(60);
                return window.ClientSize.Width;
            }

            double three = Width(3);
            _ = Width(5).Should().BeGreaterThan(three);
            _ = Width(20).Should().Be(Width(12));
            window.Close();
        }

        [AvaloniaFact]
        public void Canvas_says_how_far_back_its_lines_go()
        {
            TileOverlayWindow window = Open(ModuleIds.Canvas);
            ModuleSettingsStore.Save(ModuleIds.Canvas, new CanvasSettings { Version = 1, Minutes = 60 });
            HeadlessPump.For(60);

            _ = window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).Should().Contain("last hour");
            window.Close();
        }

        [AvaloniaFact]
        public void Canvas_is_as_tall_as_the_sections_it_shows()
        {
            TileOverlayWindow window = Open(ModuleIds.Canvas);
            double all = window.ClientSize.Height;

            ModuleSettingsStore.Save(ModuleIds.Canvas, new CanvasSettings { Version = 1, ShowDisk = false, ShowRam = false });
            HeadlessPump.For(60);

            _ = window.ClientSize.Height.Should().BeLessThan(all);
            window.Close();
        }

        [AvaloniaTheory]
        [InlineData("Trend", false)]
        [InlineData("Text", false)]
        [InlineData("Plain", false)]
        [InlineData("Trend", true)]
        [InlineData("Plain", true)]
        public void Every_Canvas_look_shows_the_processor(string style, bool compact)
        {
            CanvasSettings settings = new() { Version = 1, Compact = compact };
            CanvasLook.Choose(settings, style);
            ModuleSettingsStore.Save(ModuleIds.Canvas, settings);
            TileOverlayWindow window = Open(ModuleIds.Canvas);

            _ = window.GetVisualDescendants().OfType<TextBlock>()
                .Select(t => t.Inlines is { Count: > 0 } parts ? parts.Text : t.Text)
                .Should().Contain(t => t != null && t.Contains("10%"));
            window.Close();
        }
    }
}
