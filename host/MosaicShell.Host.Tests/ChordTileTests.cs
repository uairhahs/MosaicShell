using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>Chord on screen, driven from the keyboard and the mouse.</summary>
    public sealed class ChordTileTests : HeadlessHostTest
    {
        private readonly List<string> _opened = [];
        private FakeRunningApps _running = new();
        private bool _opens = true;
        private bool _closed;

        private TileOverlayWindow Open(string style = ChordLook.Grid, params string[] names)
        {
            ModuleSettingsStore.Save(ModuleIds.Chord, new ChordSettings
            {
                Version = 1,
                Style = style,
                Actions = [.. names.Select(n => new ChordAction { Name = n, Target = "/apps/" + n.ToLowerInvariant() })],
            });
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Chord, new ChordTileView(HostServicesFakes.Create().Accent, new NoAppIcons(), _running, target =>
            {
                _opened.Add(target);
                return _opens;
            }));
            window.Closed += (_, _) => _closed = true;
            HeadlessPump.For(60);
            return window;
        }

        private static void Press(TileOverlayWindow window, params Key[] keys)
        {
            foreach (Key key in keys)
            {
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
                HeadlessPump.For(20);
            }
        }

        private static void Type(TileOverlayWindow window, string text)
        {
            window.KeyTextInput(text);
            HeadlessPump.For(40);
        }

        private static Button Tile(TileOverlayWindow window, string name)
        {
            return window.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == name);
        }

        [AvaloniaTheory]
        [InlineData(ChordLook.Grid)]
        [InlineData(ChordLook.Dock)]
        public void Typing_right_away_and_pressing_Enter_opens_the_match_and_closes(string style)
        {
            TileOverlayWindow window = Open(style, "Browser", "Files", "Calculator");

            Type(window, "cal");
            _ = Tile(window, "Browser").Opacity.Should().BeLessThan(0.5);
            _ = Tile(window, "Calculator").Opacity.Should().Be(1);
            Press(window, Key.Enter);

            _ = _opened.Should().Equal("/apps/calculator");
            _ = _closed.Should().BeTrue();
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_app_that_is_open_is_shown_and_not_started_again(bool click)
        {
            _running = new() { Open = { "/apps/files" } };
            TileOverlayWindow window = Open(ChordLook.Grid, "Files", "Browser");

            if (click)
            {
                Button files = Tile(window, "Files");
                Point at = files.TranslatePoint(new Point(files.Bounds.Width / 2, files.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                HeadlessPump.For(30);
            }
            else
            {
                Press(window, Key.Enter);
            }

            _ = _running.Shown.Should().Equal("/apps/files");
            _ = _opened.Should().BeEmpty();
            _ = _closed.Should().BeTrue();
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void Ctrl_N_opens_another_window_where_windows_can_be_shown(bool canShow)
        {
            _running = new() { Open = { "/apps/files" }, CanShow = canShow };
            TileOverlayWindow window = Open(ChordLook.Grid, "Files");

            window.KeyPress(Key.N, RawInputModifiers.Control, PhysicalKey.None, null);
            HeadlessPump.For(30);

            _ = _running.Shown.Should().BeEmpty();
            _ = _opened.Should().HaveCount(canShow ? 1 : 0);
            _ = _closed.Should().Be(canShow);
        }

        [AvaloniaFact]
        public void The_arrow_keys_move_through_the_grid()
        {
            TileOverlayWindow window = Open(ChordLook.Grid, "A", "B", "C", "D", "E", "F");

            Press(window, Key.Right, Key.Down, Key.Enter);

            _ = _opened.Should().Equal("/apps/f");
        }

        [AvaloniaFact]
        public void A_click_opens_a_tile_and_a_failure_is_said()
        {
            _opens = false;
            TileOverlayWindow window = Open(ChordLook.Grid, "Browser", "Files");
            Button files = Tile(window, "Files");
            Point at = files.TranslatePoint(new Point(files.Bounds.Width / 2, files.Bounds.Height / 2), window)!.Value;

            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            HeadlessPump.For(30);

            _ = _opened.Should().Equal("/apps/files");
            _ = _closed.Should().BeFalse();
            _ = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text).Should().Contain("Files could not be opened");
            window.Close();
        }

        [AvaloniaFact]
        public void A_tile_shows_the_shortcut_of_its_action()
        {
            ModuleSettingsStore.Save(ModuleIds.Chord, new ChordSettings
            {
                Version = 1,
                Actions = [new() { Name = "Browser", Target = "b", Shortcut = "Ctrl+Alt+B" }, new() { Name = "Files", Target = "f" }],
            });
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Chord);
            HeadlessPump.For(60);

            _ = Tile(window, "Browser").GetVisualDescendants().OfType<TextBlock>().Should().Contain(t => t.IsVisible && t.Text == "Ctrl Alt B");
            _ = Tile(window, "Files").Bounds.Size.Should().Be(Tile(window, "Browser").Bounds.Size);
            window.Close();
        }

        [AvaloniaTheory]
        [InlineData(ChordNotices.Bottom)]
        [InlineData(ChordNotices.Centre)]
        [InlineData(ChordNotices.Side)]
        public void The_notice_of_a_shortcut_names_what_opened_and_goes_by_itself(string place)
        {
            LaunchNoticeWindow window = new(new LaunchNotice("Files", "files", place, Opened: true), new NoAppIcons(), HostServicesFakes.Create().Accent, reducedMotion: true);
            bool closed = false;
            window.Closed += (_, _) => closed = true;

            window.Appear();
            HeadlessPump.For(60);

            _ = window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).Should().Contain("Files");
            _ = (window.ShowActivated, window.IsHitTestVisible).Should().Be((false, false));
            PixelRect screen = window.Screens.Primary!.Bounds;
            _ = screen.Contains(new PixelRect(window.Position, PixelSize.FromSize(window.ClientSize, 1))).Should().BeTrue();
            _ = (window.ClientSize.Width >= screen.Width).Should().Be(place == ChordNotices.Centre);
            _ = HeadlessPump.Until(() => closed).Should().BeTrue();
        }

        [AvaloniaFact]
        public void What_fits_nothing_opens_as_it_was_typed()
        {
            TileOverlayWindow window = Open(ChordLook.Grid, "Browser");

            Type(window, "/home/photos");
            Press(window, Key.Enter);

            _ = _opened.Should().Equal("/home/photos");
        }

        [AvaloniaFact]
        public void It_opens_in_the_middle_or_at_the_bottom_and_stays_centred_as_it_grows()
        {
            foreach (string style in new[] { ChordLook.Grid, ChordLook.Dock })
            {
                TileOverlayWindow window = Open(style, "A", "B");
                PixelRect screen = window.Screens.Primary!.WorkingArea;
                void IsPlaced()
                {
                    PixelRect at = new(window.Position, PixelSize.FromSize(window.ClientSize, window.RenderScaling));
                    _ = Math.Abs(at.Center.X - screen.Center.X).Should().BeLessThanOrEqualTo(1);
                    _ = (style == ChordLook.Dock ? Math.Abs(screen.Bottom - 16 - at.Bottom) : Math.Abs(at.Center.Y - screen.Center.Y)).Should().BeLessThanOrEqualTo(1);
                }

                IsPlaced();
                double before = window.ClientSize.Height;
                Type(window, "nothing");
                _ = window.ClientSize.Height.Should().BeGreaterThan(before);
                IsPlaced();
                window.Close();
            }
        }

        [AvaloniaFact]
        public void A_change_of_style_shows_while_it_is_open()
        {
            TileOverlayWindow window = Open(ChordLook.Grid, "A", "B", "C", "D", "E", "F");
            double grid = window.ClientSize.Width;

            ChordSettings settings = ModuleSettingsStore.Load(ModuleIds.Chord, () => new ChordSettings());
            settings.Style = ChordLook.Dock;
            ModuleSettingsStore.Save(ModuleIds.Chord, settings);
            HeadlessPump.For(80);

            _ = window.ClientSize.Width.Should().BeGreaterThan(grid);
            _ = window.Position.Y.Should().BeGreaterThan(window.Screens.Primary!.WorkingArea.Height / 2);
            Type(window, "f");
            Press(window, Key.Enter);
            _ = _opened.Should().Equal("/apps/f");
        }

        [AvaloniaTheory]
        [InlineData(ChordLook.Grid, 300, 200, true)]
        [InlineData(ChordLook.Dock, 300, 200, false)]
        [InlineData(ChordLook.Grid, 90000, 200, false)]
        public void It_goes_back_to_where_it_was_moved_in_the_same_style(string style, int x, int y, bool stays)
        {
            Open(style, "A", "B").Close();
            ChordTileView view = new(HostServicesFakes.Create().Accent, new NoAppIcons(), _running, _ => true);
            _ = ModuleCatalog.TryGet(ModuleIds.Chord, out ModuleInfo? info);
            TileOverlayWindow window = new(info!, view, NullHostUiBridge.Instance, HostServicesFakes.Create().TransparencyEffects);
            window.PutBack(new TileSessionState(ModuleIds.Chord, x, y, 100, 100) { MovedFrom = nameof(AlignPreset.Center) });
            window.Show();
            HeadlessPump.For(60);

            _ = (window.Position == new PixelPoint(x, y)).Should().Be(stays);
            _ = window.CurrentPlace?.MovedFrom.Should().Be(nameof(AlignPreset.Center));
            _ = (window.CurrentPlace is null).Should().Be(style == ChordLook.Dock, "it is where Dock always opens");
            _ = window.Screens.Primary!.WorkingArea.Contains(new PixelRect(window.Position, PixelSize.FromSize(window.ClientSize, 1))).Should().BeTrue();
            window.Close();
        }

        [AvaloniaFact]
        public void Put_back_at_the_edge_it_makes_room_as_it_grows_and_returns()
        {
            TileOverlayWindow window = Open(ChordLook.Dock, "A", "B");
            PixelRect screen = window.Screens.Primary!.WorkingArea;
            PixelPoint at = new(40, screen.Bottom - (int)Math.Ceiling(window.ClientSize.Height));
            window.PutBack(new TileSessionState(ModuleIds.Chord, at.X, at.Y, 0, 0) { MovedFrom = nameof(AlignPreset.BottomCenter) });

            Type(window, "a");
            _ = (window.Position.Y + window.ClientSize.Height).Should().BeLessThanOrEqualTo(screen.Bottom);
            _ = window.Position.Y.Should().BeLessThan(at.Y);
            Press(window, Key.Back);
            _ = window.Position.Should().Be(at);
            window.Close();
        }

        [AvaloniaFact]
        public void Without_actions_it_leads_to_the_Hub()
        {
            ModuleSettingsStore.Save(ModuleIds.Chord, new ChordSettings { Version = 1, Actions = [] });
            ChordTileView view = new(HostServicesFakes.Create().Accent, new NoAppIcons(), _running, _ => true);
            int asked = 0;
            view.ConfigureRequested += (_, _) => asked++;
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Chord, view);
            HeadlessPump.For(60);

            Press(window, Key.Enter);

            _ = asked.Should().Be(1);
            window.Close();
        }

        [AvaloniaFact]
        public void Many_actions_scroll_to_the_highlighted_one()
        {
            TileOverlayWindow window = Open(ChordLook.Grid, [.. Enumerable.Range(1, 40).Select(i => "App " + i)]);
            ScrollViewer view = window.GetVisualDescendants().OfType<ScrollViewer>().First();

            Press(window, [.. Enumerable.Repeat(Key.Down, 9)]);
            HeadlessPump.For(60);

            _ = view.Offset.Y.Should().BeGreaterThan(0);
            _ = view.Bounds.Height.Should().BeLessThan(500);
            Press(window, Key.Enter);
            _ = _opened.Should().Equal("/apps/app 37");
        }
    }
}
