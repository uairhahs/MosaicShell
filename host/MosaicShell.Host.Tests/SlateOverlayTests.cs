using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Slate;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Slate;

namespace MosaicShell.Host.Tests
{
    /// <summary>Slate on screen: what it shows, and that any sign of life closes it.</summary>
    public sealed class SlateOverlayTests : HeadlessHostTest
    {
        private int _closed;

        private static void Save(string style, Action<SlateSettings>? change = null)
        {
            SlateSettings settings = new();
            _ = settings.Upgrade();
            SlatePreset.For(style).ApplyTo(settings);
            change?.Invoke(settings);
            ModuleSettingsStore.Save(ModuleIds.Slate, settings);
        }

        private SlateOverlay Open(HostServices services)
        {
            SlateOverlay overlay = new(services, () => _closed++);
            overlay.Show();
            HeadlessPump.For(50);
            return overlay;
        }

        [AvaloniaTheory]
        [InlineData("Square")]
        [InlineData("Ninety")]
        [InlineData("String")]
        [InlineData("CoreUI")]
        [InlineData("Picture")]
        public void Every_style_opens_with_its_lines_and_fills_the_screen(string style)
        {
            Save(style, s => (s.FirstLine, s.SecondLine) = (SlateLines.Greeting, SlateLines.Battery));
            using HostServices services = HostServicesFakes.Create();
            SlateOverlay overlay = Open(services);

            SlateWindow window = overlay.Windows.Should().ContainSingle().Subject;
            _ = window.Face!.Lines.First.Should().StartWith("Good ");
            _ = window.Face.Lines.Second.Should().BeEmpty("this computer has no battery");
            Avalonia.Platform.Screen screen = window.Screens.Primary!;
            _ = window.Bounds.Size.Should().Be(new Avalonia.Size(screen.Bounds.Width, screen.Bounds.Height));

            overlay.Close(fade: false);
            _ = overlay.IsOpen.Should().BeFalse();
            _ = _closed.Should().Be(1);
        }

        [AvaloniaFact]
        public void Escape_closes_it_after_a_fade()
        {
            Save("Square");
            using HostServices services = HostServicesFakes.Create();
            SlateOverlay overlay = Open(services);

            overlay.Windows[0].KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

            _ = overlay.IsOpen.Should().BeTrue("it fades first");
            _ = HeadlessPump.Until(() => !overlay.IsOpen).Should().BeTrue();
            _ = _closed.Should().Be(1);
        }

        [AvaloniaFact]
        public void The_keys_of_the_shortcut_that_opened_it_do_not_close_it()
        {
            Save("Square");
            using HostServices services = HostServicesFakes.Create();
            SlateOverlay overlay = Open(services);

            overlay.Windows[0].KeyPress(Key.L, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.L, null);
            HeadlessPump.For(700);
            _ = overlay.IsOpen.Should().BeTrue();

            overlay.Windows[0].KeyPress(Key.A, RawInputModifiers.None, PhysicalKey.A, null);
            _ = HeadlessPump.Until(() => !overlay.IsOpen).Should().BeTrue();
        }

        [AvaloniaFact]
        public void Input_it_did_not_see_itself_closes_it()
        {
            Save("Square");
            using HostServices services = HostServicesFakes.Create();
            FakeIdleService idle = (FakeIdleService)services.Idle;
            idle.IdleTime = TimeSpan.FromMinutes(5);
            SlateOverlay overlay = Open(services);

            idle.IdleTime = TimeSpan.Zero;

            _ = HeadlessPump.Until(() => !overlay.IsOpen).Should().BeTrue();
        }

        [AvaloniaFact]
        public void The_tile_host_opens_it_and_keeps_it_out_of_the_saved_widgets()
        {
            Save("Square");
            using HostServices services = HostServicesFakes.Create();
            string? closed = null;
            AvaloniaTileSurfaceHost host = new(services, NullHostUiBridge.Instance, id => closed = id);

            _ = host.Show(ModuleIds.Slate, out string? error).Should().BeTrue(error);
            host.PersistAll();
            _ = SessionStore.Load().Should().BeEmpty();

            host.Close(ModuleIds.Slate);
            _ = closed.Should().Be(ModuleIds.Slate);
        }

        [AvaloniaFact]
        public void A_picture_that_cannot_be_read_leaves_the_background()
        {
            Save("Picture", s => s.Picture = Path.Combine(AppPaths.RootDirectory, "gone.png"));
            using HostServices services = HostServicesFakes.Create();
            SlateOverlay overlay = Open(services);

            _ = overlay.Windows[0].GetVisualDescendants().OfType<Avalonia.Controls.Image>().Should().BeEmpty();
            overlay.Close(fade: false);
        }
    }
}
