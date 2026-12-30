using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Mixdeck;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;
using MosaicShell.Host.Tiles.Tessera;

namespace MosaicShell.Host.Tests
{
    /// <summary>The tiles that cover the screen: Substrate's shade and Mixdeck's Full screen style.</summary>
    public sealed class ScreenTileTests : HeadlessHostTest
    {
        private readonly SilentAudio _audio = new();
        private readonly CountedBrightness _watch = new();
        private readonly HostServices _services;
        private readonly List<string> _asked = [];
        private bool _closed;

        public ScreenTileTests()
        {
            _services = HostServicesFakes.Create(audio: _audio, brightnessChanges: _watch);
        }

        private ScreenTileWindow Shade(Action<SubstrateSettings>? change = null, Func<string, bool>? isInstalled = null)
        {
            SubstrateSettings settings = new();
            change?.Invoke(settings);
            ModuleSettingsStore.Save(ModuleIds.Substrate, settings);
            SubstrateTileView view = new(_services, isInstalled ?? (_ => true));
            view.ModuleRequested += (_, id) => _asked.Add(id);
            _ = ModuleCatalog.TryGet(ModuleIds.Substrate, out ModuleInfo? info);
            ScreenTileWindow window = new(info!, view, view.Look!, NullHostUiBridge.Instance, reducedMotion: true);
            window.Closed += (_, _) => _closed = true;
            window.Appear();
            HeadlessPump.For(60);
            return window;
        }

        private static T Named<T>(Window window, string name) where T : Control
        {
            return window.GetVisualDescendants().OfType<T>().Single(c => AutomationProperties.GetName(c) == name);
        }

        private static void Click(Window window, Point at)
        {
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            HeadlessPump.For(40);
        }

        private static Point On(Window window, Control control, double x = 0.5)
        {
            return control.TranslatePoint(new Point(control.Bounds.Width * x, control.Bounds.Height / 2), window)!.Value;
        }

        private static IEnumerable<string?> Words(Window window)
        {
            return window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text);
        }

        [AvaloniaFact]
        public void The_shade_covers_the_screen_with_its_cards_at_the_top_right()
        {
            ScreenTileWindow window = Shade();
            PixelRect screen = window.Screens.Primary!.Bounds;
            SubstrateTileView view = window.GetVisualDescendants().OfType<SubstrateTileView>().Single();
            Rect at = new(view.TranslatePoint(default, window)!.Value, view.Bounds.Size);

            _ = window.ClientSize.Should().Be(new Size(screen.Width, screen.Height));
            _ = (window.WindowState, window.CanResize).Should().Be((WindowState.Normal, false), "full screen would switch adaptive sync");
            _ = at.Right.Should().BeInRange(screen.Width - 60, screen.Width - 20);
            _ = at.Y.Should().BeLessThan(100);
            window.Close();
        }

        [AvaloniaFact]
        public void Its_bars_and_mute_follow_the_hand()
        {
            ScreenTileWindow window = Shade();

            Click(window, On(window, Named<LevelLine>(window, "Volume"), 0.25));
            _ = _services.Audio.MasterVolume.Should().BeApproximately(0.25, 0.02);
            Click(window, On(window, Named<LevelLine>(window, "Brightness"), 0.75));
            _ = _services.Brightness.Brightness.Should().BeApproximately(0.75, 0.02);
            Click(window, On(window, Named<Button>(window, "Mute")));
            _ = _services.Audio.IsMuted.Should().BeTrue();
            _ = Words(window).Should().Contain("Muted");
            _ = _closed.Should().BeFalse();
            window.Close();
        }

        [AvaloniaFact]
        public void Its_bars_follow_the_volume_and_brightness_keys()
        {
            ScreenTileWindow window = Shade();

            // As Tessera answers the volume keys: MosaicShell's own change, which is no Changed.
            _audio.MasterVolume = 0.3;
            _services.Brightness.Brightness = 0.6;
            _watch.Tell();
            HeadlessPump.For(40);

            _ = Words(window).Should().Contain(["30%", "60%"]);
            window.Close();
            HeadlessPump.For(40);
            _ = _watch.Uses.Should().Be(0);
        }

        [AvaloniaFact]
        public void The_volume_is_next_to_the_player()
        {
            ScreenTileWindow window = Shade();

            _ = On(window, Named<LevelLine>(window, "Volume")).Y.Should().BeGreaterThan(On(window, Named<LevelLine>(window, "Brightness")).Y);
            window.Close();
        }

        [AvaloniaFact]
        public void Its_buttons_lead_to_the_modules_there_are()
        {
            ScreenTileWindow window = Shade(s => s.ShowMute = false, id => id != ModuleIds.Slate);

            _ = Words(window).Should().Contain(["Mixer", "Apps"]).And.NotContain(["Mute", "Slate"]);
            Click(window, On(window, Named<Button>(window, "Mixer")));

            _ = _asked.Should().Equal(ModuleIds.Mixdeck);
            _ = _closed.Should().BeTrue();
        }

        [AvaloniaFact]
        public void It_shows_what_plays_or_that_nothing_does()
        {
            ScreenTileWindow window = Shade();
            _ = Words(window).Should().Contain("Nothing playing");

            _services.Media.Should().BeOfType<FakeMediaSessionService>().Which.Current = new("Evening Light", "Sample Artist", "x", true, null, 30, 120);
            HeadlessPump.For(60);

            _ = Words(window).Should().Contain(["Evening Light", "Sample Artist"]).And.NotContain("Nothing playing");
            Click(window, On(window, Icon(window, MaterialIconKind.Pause)!));
            _ = _services.Media.Current!.IsPlaying.Should().BeFalse();
            window.Close();
        }

        [AvaloniaFact]
        public void Its_player_is_Tesseras_and_follows_the_track()
        {
            FakeMediaSessionService media = (FakeMediaSessionService)_services.Media;
            media.Current = new("First", "Sample Artist", "x", true, null, 30, 120);
            ScreenTileWindow window = Shade();
            _ = window.GetVisualDescendants().OfType<TesseraPlayer>().Should().ContainSingle();
            _ = Icon(window, MaterialIconKind.ThumbDownOutline).Should().BeNull("this player has no dislike");

            media.Current = new("Second", "Sample Artist", "x", true, null, 0, 120, Capabilities: BrowserMediaCapabilities.Rating | BrowserMediaCapabilities.Dislike);
            HeadlessPump.For(60);
            _ = Words(window).Should().Contain("Second").And.NotContain("First");
            Click(window, On(window, Icon(window, MaterialIconKind.ThumbDownOutline)!));
            _ = media.DislikeAsked.Should().BeTrue();
            _ = _closed.Should().BeFalse();
            window.Close();
        }

        private static MaterialIcon? Icon(Window window, MaterialIconKind kind)
        {
            return window.GetVisualDescendants().OfType<MaterialIcon>().SingleOrDefault(i => i.Kind == kind && i.IsEffectivelyVisible);
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void Esc_closes_it_when_it_may_and_a_click_beside_it_always(bool escape)
        {
            ScreenTileWindow window = Shade(s => s.CloseOnEscape = escape);

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
            HeadlessPump.For(40);
            _ = _closed.Should().Be(escape);
            if (!escape)
            {
                window.MouseDown(new Point(100, 500), MouseButton.Left);
                HeadlessPump.For(40);
                _ = _closed.Should().BeTrue();
            }
        }

        [AvaloniaFact]
        public void Mixdeck_moves_between_its_card_and_the_whole_screen_while_it_is_open()
        {
            ((FakeAppAudioService)_services.AppAudio).Sessions.Add(new("a", "Browser", 0.3, false));
            using IDisposable watch = WatchCovers(out List<ScreenTileWindow> covers);
            List<string> closed = [];
            AvaloniaTileSurfaceHost host = new(_services, NullHostUiBridge.Instance, closed.Add);
            Choose(MixdeckLook.Faders);
            _ = host.Show(ModuleIds.Mixdeck, out string? error).Should().BeTrue(error);
            _ = covers.Should().BeEmpty();

            Choose(MixdeckLook.FullScreen);
            _ = HeadlessPump.Until(() => covers.Count == 1).Should().BeTrue();

            Choose(MixdeckLook.Lines);
            _ = HeadlessPump.Until(() => covers.Count == 0).Should().BeTrue();
            HeadlessPump.For(300);
            _ = closed.Should().BeEmpty("it only moved");

            host.Close(ModuleIds.Mixdeck);
            _ = HeadlessPump.Until(() => closed.Count == 1).Should().BeTrue();
        }

        [AvaloniaFact]
        public void Opened_again_while_the_last_one_leaves_it_stays_open()
        {
            using IDisposable watch = WatchCovers(out List<ScreenTileWindow> covers);
            List<string> closed = [];
            AvaloniaTileSurfaceHost host = new(_services, NullHostUiBridge.Instance, closed.Add);
            _ = host.Show(ModuleIds.Substrate, out string? error).Should().BeTrue(error);
            HeadlessPump.For(60);

            host.Close(ModuleIds.Substrate);
            _ = host.Show(ModuleIds.Substrate, out error).Should().BeTrue(error);
            HeadlessPump.For(500);

            _ = covers.Should().ContainSingle();
            _ = closed.Should().BeEmpty();
            host.Close(ModuleIds.Substrate);
            _ = HeadlessPump.Until(() => closed.Count == 1).Should().BeTrue();
        }

        /// <summary>As the real services: what MosaicShell sets itself is only Adjusted.</summary>
        private sealed class SilentAudio : IAudioService
        {
            public double MasterVolume
            {
                get;
                set
                {
                    field = value;
                    Adjusted?.Invoke(this, EventArgs.Empty);
                }
            } = 0.5;

            public bool IsMuted { get; set; }

            public event EventHandler? Changed { add { } remove { } }

            public event EventHandler? Adjusted;

            public void Dispose() { }
        }

        /// <summary>Tells of a change only while someone has it started.</summary>
        private sealed class CountedBrightness : IBrightnessChangeSource
        {
            public int Uses { get; private set; }

            public event EventHandler? Changed;

            public void Start()
            {
                Uses++;
            }

            public void Stop()
            {
                Uses--;
            }

            public void Tell()
            {
                if (Uses > 0)
                {
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }

            public void Dispose() { }
        }

        /// <summary>Keeps <paramref name="covers"/> to the windows that cover a screen now, until disposed.</summary>
        private static IDisposable WatchCovers(out List<ScreenTileWindow> covers)
        {
            List<ScreenTileWindow> open = covers = [];
            return Window.WindowOpenedEvent.AddClassHandler<ScreenTileWindow>((window, _) =>
            {
                open.Add(window);
                window.Closed += (_, _) => open.Remove(window);
            });
        }

        private static void Choose(string style)
        {
            MixdeckSettings settings = ModuleSettingsStore.Load(ModuleIds.Mixdeck, () => new MixdeckSettings());
            MixdeckLook.Choose(settings, style);
            ModuleSettingsStore.Save(ModuleIds.Mixdeck, settings);
        }
    }
}
