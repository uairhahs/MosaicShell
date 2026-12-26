using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Modules.Widgets;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;

namespace MosaicShell.Host.Tests
{
    /// <summary>The Pulse widget's window: as big as its drawing, and following the settings while it is open.</summary>
    public sealed class PulseTileTests : HeadlessHostTest
    {
        private static void Save(string style, Action<PulseSettings>? change = null)
        {
            PulseSettings settings = ModuleSettingsStore.Load(ModuleIds.Pulse, () => new PulseSettings());
            PulsePreset.For(style).ApplyTo(settings);
            change?.Invoke(settings);
            ModuleSettingsStore.Save(ModuleIds.Pulse, settings);
        }

        private static TileOverlayWindow Open(HostServices? services = null)
        {
            return WidgetWindows.Open(ModuleIds.Pulse, services: services);
        }

        [AvaloniaFact]
        public void The_window_is_as_big_as_the_drawing_and_follows_a_saved_change()
        {
            Save("Regular", s => (s.Bands, s.Height) = (20, 200));
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 300);
            double before = window.ClientSize.Width;

            Save("Regular", s => (s.Bands, s.Height) = (30, 200));

            // Ten more bars of 10, each with a gap of 5.
            _ = HeadlessPump.Until(() => Math.Abs(window.ClientSize.Width - before - 150) < 1);
            _ = (window.ClientSize.Width - before).Should().BeApproximately(150, 1);
            window.Close();
        }

        [AvaloniaFact]
        public void System_accent_colours_are_the_desktops_and_follow_a_change()
        {
            Save("Regular", s => (s.Palette, s.FadeWithLoudness) = (PulsePalettes.Accent, false));
            FakeSystemAccent accent = new() { Current = (255, 146, 110, 228) };
            using HostServices services = HostServicesFakes.Create(accent: accent);
            TileOverlayWindow window = Open(services);
            Tiles.Surfaces.PulseTileView pulse = window.GetVisualDescendants().OfType<Tiles.Surfaces.PulseTileView>().Single();
            _ = FirstBarColour(pulse).Should().Be(Color.FromRgb(146, 110, 228));

            accent.Current = (255, 10, 20, 30);

            _ = HeadlessPump.Until(() => FirstBarColour(pulse) == Color.FromRgb(10, 20, 30)).Should().BeTrue();
            window.Close();
        }

        /// <summary>Sound that can be switched off.</summary>
        private sealed class SwitchedSound : IAudioLevelService
        {
            private readonly FakeAudioLevelService _tone = new();

            public bool IsOn { get; set; }
            public int SampleRate => _tone.SampleRate;

            public void CopyLatest(Span<float> mono)
            {
                mono.Clear();
                if (IsOn)
                {
                    _tone.CopyLatest(mono);
                }
            }

            public void Start() { }
            public void Stop() { }
            public void Dispose() { }
        }

        [AvaloniaTheory]
        [InlineData("Regular")]
        [InlineData("Circ")]
        [InlineData("Smooth")]
        [InlineData("Screen")]
        [InlineData("Boxes")]
        public void Without_sound_nothing_is_left_of_it_and_sound_brings_it_back(string style)
        {
            Save(style, s => (s.HideInSilence, s.Background) = (true, WidgetBackgrounds.Solid));
            SwitchedSound sound = new() { IsOn = true };
            using HostServices services = HostServicesFakes.Create();
            Tiles.Surfaces.PulseTileView pulse = new(sound, services.Media, new FakeSystemAccent());
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Pulse, pulse);
            _ = HeadlessPump.Until(() => pulse.Presence == 1 && window.Backdrop == WidgetBackdrop.Solid).Should().BeTrue();

            sound.IsOn = false;
            _ = HeadlessPump.Until(() => pulse.Presence == 0).Should().BeTrue();
            _ = window.Backdrop.Should().Be(WidgetBackdrop.None);
            _ = Drawn(pulse).Should().BeEmpty();

            sound.IsOn = true;
            _ = HeadlessPump.Until(() => pulse.Presence == 1).Should().BeTrue();
            _ = window.Backdrop.Should().Be(WidgetBackdrop.Solid);
            _ = Drawn(pulse).Should().NotBeEmpty();
            window.Close();
        }

        [AvaloniaFact]
        public void It_stays_without_sound_unless_told_to_go()
        {
            Save("Regular");
            using HostServices services = HostServicesFakes.Create();
            Tiles.Surfaces.PulseTileView pulse = new(new SwitchedSound(), services.Media, new FakeSystemAccent());
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Pulse, pulse);

            HeadlessPump.For(800);

            _ = pulse.Presence.Should().Be(1);
            window.Close();
        }

        private static Color FirstBarColour(Tiles.Surfaces.PulseTileView pulse)
        {
            return Drawn(pulse).Select(d => d.Brush).OfType<ISolidColorBrush>().First().Color;
        }

        /// <summary>What it draws, apart from the invisible fill that takes the clicks.</summary>
        private static List<GeometryDrawing> Drawn(Tiles.Surfaces.PulseTileView pulse)
        {
            DrawingGroup drawn = new();
            using (DrawingContext context = drawn.Open())
            {
                pulse.Render(context);
            }

            return [.. Flat(drawn).Where(d => d.Brush is not ISolidColorBrush { Color.A: 0 })];
        }

        private static IEnumerable<GeometryDrawing> Flat(Drawing drawing)
        {
            return drawing is DrawingGroup group ? group.Children.SelectMany(Flat) : drawing is GeometryDrawing one ? [one] : [];
        }

        [AvaloniaFact]
        public void Resized_by_hand_the_drawing_scales_and_the_window_fits_it_again()
        {
            Save("Regular", s => (s.Bands, s.Height) = (20, 200));
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 300);
            Avalonia.Size before = window.ClientSize;

            // What a drag of the corner leaves behind: a fixed size, wider than the drawing's shape needs.
            window.SizeToContent = Avalonia.Controls.SizeToContent.Manual;
            window.Width = (before.Width * 2) + 200;
            window.Height = before.Height * 2;
            _ = HeadlessPump.Until(() => window.ClientSize.Height > before.Height * 1.9);
            window.MouseMove(new Avalonia.Point(100, 100));

            _ = HeadlessPump.Until(() => window.SizeToContent == Avalonia.Controls.SizeToContent.WidthAndHeight
                && window.ClientSize.Width < before.Width * 2.2).Should().BeTrue();
            int scale = ModuleSettingsStore.Load(ModuleIds.Pulse, () => new PulseSettings()).Scale;
            _ = scale.Should().BeInRange(200, 220);
            _ = (window.ClientSize.Width / before.Width).Should().BeApproximately(scale / 100.0, 0.1);
            window.Close();
        }

        /// <summary>A drawing too wide for the screen, in a window the window manager has shrunk further still.</summary>
        private static TileOverlayWindow OpenShrunk()
        {
            Save("Regular", s => (s.Bands, s.BarWidth, s.Height) = (240, 60, 200));
            TileOverlayWindow window = Open();
            double screen = window.Screens.Primary!.WorkingArea.Width / window.Screens.Primary.Scaling;
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 200 && window.ClientSize.Width <= screen);
            Shrink(window);
            return window;
        }

        private static void Shrink(TileOverlayWindow window)
        {
            Avalonia.Size before = window.ClientSize;
            window.SizeToContent = Avalonia.Controls.SizeToContent.Manual;
            window.Width = before.Width - 40;
            window.Height = before.Height;
            _ = HeadlessPump.Until(() => window.ClientSize.Width < before.Width - 30).Should().BeTrue();
        }

        private static int SavedScale()
        {
            return ModuleSettingsStore.Load(ModuleIds.Pulse, () => new PulseSettings()).Scale;
        }

        [AvaloniaFact]
        public void Shrunk_to_fit_the_screen_the_saved_scale_stays()
        {
            TileOverlayWindow window = OpenShrunk();

            window.MouseMove(new Avalonia.Point(100, 50));
            HeadlessPump.For(100);

            _ = SavedScale().Should().Be(100);
            window.Close();
        }

        [AvaloniaFact]
        public void Shrunk_to_fit_the_screen_the_window_still_follows_a_saved_change()
        {
            TileOverlayWindow window = OpenShrunk();

            Save("Regular", s => (s.Bands, s.BarWidth, s.Height) = (20, 10, 200));
            _ = HeadlessPump.Until(() => window.ClientSize.Width < 400).Should().BeTrue();
            window.MouseMove(new Avalonia.Point(100, 50));
            HeadlessPump.For(100);

            _ = SavedScale().Should().Be(100);
            window.Close();
        }

        [AvaloniaFact]
        public void Dragging_an_edge_of_a_drawing_too_big_for_the_screen_saves_its_scale()
        {
            TileOverlayWindow window = OpenShrunk();

            Avalonia.Point corner = new(window.ClientSize.Width - 2, window.ClientSize.Height - 2);
            window.MouseDown(corner, Avalonia.Input.MouseButton.Left);
            Shrink(window);
            window.MouseUp(corner, Avalonia.Input.MouseButton.Left);
            window.MouseMove(new Avalonia.Point(100, 50));
            HeadlessPump.For(100);

            _ = SavedScale().Should().BeLessThan(100);
            window.Close();
        }

        /// <summary>Drags an edge or corner and leaves the pointer outside the widget, as a drag inwards does.</summary>
        private static void Drag(TileOverlayWindow window, Avalonia.Point from, double width, double height)
        {
            window.MouseMove(from);
            window.MouseDown(from, Avalonia.Input.MouseButton.Left);
            window.SizeToContent = Avalonia.Controls.SizeToContent.Manual;
            window.Width = width;
            window.Height = height;
            _ = HeadlessPump.Until(() => Math.Abs(window.ClientSize.Width - width) < 1 && Math.Abs(window.ClientSize.Height - height) < 1)
                .Should().BeTrue();
        }

        private static Avalonia.Point Corner(TileOverlayWindow window)
        {
            return new(window.ClientSize.Width - 2, window.ClientSize.Height - 2);
        }

        [AvaloniaFact]
        public void A_dragged_size_is_saved_even_if_the_pointer_never_comes_back()
        {
            Save("Regular", s => (s.Bands, s.Height) = (20, 200));
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 300);

            Drag(window, Corner(window), window.ClientSize.Width * 2, window.ClientSize.Height * 2);

            _ = HeadlessPump.Until(() => SavedScale() > 190).Should().BeTrue();
            window.Close();
        }

        [AvaloniaFact]
        public void Quitting_right_after_a_drag_saves_its_size()
        {
            Save("Regular", s => (s.Bands, s.Height) = (20, 200));
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 300);

            Drag(window, Corner(window), window.ClientSize.Width * 2, window.ClientSize.Height * 2);
            window.Close();

            _ = SavedScale().Should().BeGreaterThan(190);
        }

        [AvaloniaFact]
        public void Dragging_one_side_outwards_makes_the_drawing_bigger()
        {
            Save("Regular", s => (s.Bands, s.Height) = (20, 200));
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 300);

            Drag(window, new(window.ClientSize.Width - 2, window.ClientSize.Height / 2), window.ClientSize.Width * 1.5, window.ClientSize.Height);

            _ = HeadlessPump.Until(() => SavedScale() > 140).Should().BeTrue();
            window.Close();
        }

        [AvaloniaFact]
        public void A_wide_drawing_can_be_dragged_small()
        {
            Save("Regular", s => (s.Bands, s.BarWidth, s.Height) = (50, 40, 600));
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 300);

            Drag(window, Corner(window), 300, 200);
            window.MouseUp(new(100, 100), Avalonia.Input.MouseButton.Left);
            window.MouseMove(new(100, 100));

            _ = HeadlessPump.Until(() => window.SizeToContent == Avalonia.Controls.SizeToContent.WidthAndHeight
                && window.ClientSize.Width <= 301).Should().BeTrue();
            window.Close();
        }

        [AvaloniaFact]
        public void The_pointer_shows_where_the_widget_can_be_resized()
        {
            TileOverlayWindow window = Open();
            _ = HeadlessPump.Until(() => window.ClientSize.Width > 160);

            window.MouseMove(new Avalonia.Point(window.ClientSize.Width - 2, window.ClientSize.Height - 2));
            _ = window.Cursor.Should().NotBeNull();

            window.MouseMove(new Avalonia.Point(window.ClientSize.Width / 2, window.ClientSize.Height / 2));
            _ = window.Cursor.Should().BeNull();
            window.Close();
        }

        [AvaloniaFact]
        public void A_drawing_wider_than_the_screen_is_shrunk_to_fit()
        {
            Save("Regular", s => (s.Bands, s.BarWidth) = (240, 60));
            TileOverlayWindow window = Open();
            double screen = window.Screens.Primary!.WorkingArea.Width / window.Screens.Primary.Scaling;

            _ = HeadlessPump.Until(() => window.ClientSize.Width <= screen);

            _ = window.ClientSize.Width.Should().BeInRange(200, screen);
            window.Close();
        }
    }
}
