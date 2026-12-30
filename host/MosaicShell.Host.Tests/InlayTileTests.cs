using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>Inlay's palette on screen, driven from the keyboard and the mouse.</summary>
    public sealed class InlayTileTests : HeadlessHostTest
    {
        private static readonly IReadOnlyList<LaunchTarget> Apps =
        [
            new("Files", "/apps/files", ""),
            new("Firefox", "/apps/firefox", ""),
            new("Calculator", "/apps/calc", ""),
            .. Enumerable.Range(1, 12).Select(n => new LaunchTarget($"Editor {n}", $"/apps/editor{n}", "")),
        ];

        private readonly List<string> _opened = [];
        private readonly HostServices _services = HostServicesFakes.Create();
        private readonly InlayMemory _memory = new();
        private bool _opens = true;
        private bool _closed;

        private TileOverlayWindow Open(Action<InlaySettings>? change = null)
        {
            InlaySettings settings = new() { Version = 1, Pins = ["/apps/files", "/apps/firefox"] };
            change?.Invoke(settings);
            ModuleSettingsStore.Save(ModuleIds.Inlay, settings);
            _closed = false;
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Inlay, new InlayTileView(_services, _memory, Apps, target =>
            {
                _opened.Add(target);
                return _opens;
            }), _services);
            window.Closed += (_, _) => _closed = true;
            HeadlessPump.For(60);
            return window;
        }

        private static void Press(TileOverlayWindow window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, null);
            HeadlessPump.For(20);
        }

        private static void Type(TileOverlayWindow window, string text)
        {
            window.KeyTextInput(text);
            HeadlessPump.For(40);
        }

        private static string Typed(TileOverlayWindow window)
        {
            return window.GetVisualDescendants().OfType<TextBox>().Single().Text ?? "";
        }

        private static bool Shows(TileOverlayWindow window, string text)
        {
            return window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && (t.Text ?? t.Inlines?.Text) == text);
        }

        private static bool Has(TileOverlayWindow window, string name)
        {
            return window.GetVisualDescendants().OfType<Button>().Any(b => AutomationProperties.GetName(b) == name);
        }

        [AvaloniaFact]
        public void Typing_right_away_and_pressing_Enter_opens_the_best_match_and_closes()
        {
            TileOverlayWindow window = Open();

            Type(window, "calc");
            _ = Has(window, "Calculator, App").Should().BeTrue();
            Press(window, Key.Enter);

            _ = _opened.Should().Equal("/apps/calc");
            _ = _closed.Should().BeTrue();
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void Its_settings_open_from_the_foot_and_with_Ctrl_comma(bool byMouse)
        {
            TileOverlayWindow window = Open();
            int asked = 0;
            InlayTileView view = window.GetVisualDescendants().OfType<InlayTileView>().Single();
            view.ConfigureRequested += (_, _) => asked++;
            Button cog = window.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Inlay settings");
            Point at = cog.TranslatePoint(new Point(cog.Bounds.Width / 2, cog.Bounds.Height / 2), view)!.Value;
            _ = at.X.Should().BeLessThan(view.Bounds.Width / 4);
            _ = at.Y.Should().BeGreaterThan(view.Bounds.Height - 44);

            if (byMouse)
            {
                Point press = cog.TranslatePoint(new Point(cog.Bounds.Width / 2, cog.Bounds.Height / 2), window)!.Value;
                window.MouseDown(press, MouseButton.Left);
                window.MouseUp(press, MouseButton.Left);
                HeadlessPump.For(20);
            }
            else
            {
                Press(window, Key.OemComma, RawInputModifiers.Control);
            }

            _ = asked.Should().Be(1);
            window.Close();
        }

        [AvaloniaFact]
        public void MosaicShells_logo_stands_before_the_search_text()
        {
            TileOverlayWindow window = Open();

            CardSearch field = window.GetVisualDescendants().OfType<CardSearch>().Single();
            _ = field.GetVisualDescendants().OfType<Image>().Single().Source.Should().NotBeNull();
            window.Close();
        }

        [AvaloniaFact]
        public void Pinned_apps_come_first_and_the_arrow_keys_move_among_them()
        {
            TileOverlayWindow window = Open();

            Press(window, Key.Right);
            Press(window, Key.Enter);

            _ = _opened.Should().Equal("/apps/firefox");
        }

        [AvaloniaFact]
        public void Down_leaves_the_pins_for_the_list_and_Up_returns()
        {
            TileOverlayWindow window = Open();

            Press(window, Key.Down);
            Press(window, Key.Up);
            Press(window, Key.Enter);

            _ = _opened.Should().Equal("/apps/files");
        }

        [AvaloniaFact]
        public void An_app_that_does_not_start_is_named_and_the_palette_stays()
        {
            _opens = false;
            TileOverlayWindow window = Open();

            Type(window, "calc");
            Press(window, Key.Enter);

            _ = _closed.Should().BeFalse();
            _ = Shows(window, "Calculator could not be opened").Should().BeTrue();
            window.Close();
        }

        [AvaloniaFact]
        public void The_volume_changes_in_the_list()
        {
            _services.Audio.MasterVolume = 0.5;
            TileOverlayWindow window = Open();

            Type(window, "volume");
            Press(window, Key.Right);
            _ = _services.Audio.MasterVolume.Should().BeApproximately(0.52, 0.001);
            Press(window, Key.Enter);

            _ = _services.Audio.IsMuted.Should().BeTrue();
            _ = _closed.Should().BeFalse();
            window.Close();
        }

        [AvaloniaFact]
        public void The_menu_lists_the_other_actions_and_Esc_closes_only_the_menu()
        {
            TileOverlayWindow window = Open();
            Type(window, "calc");

            Press(window, Key.K, RawInputModifiers.Control);
            _ = Has(window, "Pin").Should().BeTrue();
            Press(window, Key.Escape);
            _ = Has(window, "Pin").Should().BeFalse();
            _ = _closed.Should().BeFalse();

            Press(window, Key.K, RawInputModifiers.Control);
            Press(window, Key.Down);
            Press(window, Key.Enter);
            _ = ModuleSettingsStore.Load(ModuleIds.Inlay, () => new InlaySettings()).Pins.Should().Contain("/apps/calc");
            window.Close();
        }

        [AvaloniaFact]
        public void An_action_runs_by_its_own_keys()
        {
            TileOverlayWindow window = Open();
            Type(window, "calc");

            Press(window, Key.P, RawInputModifiers.Control);

            _ = ModuleSettingsStore.Load(ModuleIds.Inlay, () => new InlaySettings()).Pins.Should().Contain("/apps/calc");
            _ = Typed(window).Should().Be("calc", "the search stays as it was");
            window.Close();
        }

        [AvaloniaTheory]
        [InlineData(false, 0)]
        [InlineData(true, 1)]
        public void What_could_lose_work_starts_on_Cancel(bool confirmed, int runs)
        {
            Commands system = new();
            HostServices services = WithSystem(system);
            ModuleSettingsStore.Save(ModuleIds.Inlay, new InlaySettings { Version = 1 });
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Inlay, new InlayTileView(services, _memory, Apps, _ => true), services);
            HeadlessPump.For(60);
            Type(window, "restart");
            Press(window, Key.Enter);
            _ = Shows(window, "Restart the computer now? Save your work first.").Should().BeTrue();
            _ = system.Ran.Should().BeEmpty();

            if (confirmed)
            {
                Press(window, Key.Down);
            }

            Press(window, Key.Enter);
            _ = system.Ran.Should().HaveCount(runs);
            window.Close();
        }

        [AvaloniaFact]
        public void Esc_empties_the_search_first_where_that_is_chosen()
        {
            TileOverlayWindow window = Open(s => s.EscClearsFirst = true);
            Type(window, "calc");

            Press(window, Key.Escape);
            _ = Typed(window).Should().BeEmpty();
            _ = _closed.Should().BeFalse();

            Press(window, Key.Escape);
            _ = _closed.Should().BeTrue();
        }

        [AvaloniaTheory]
        [InlineData(0, "")]
        [InlineData(90, "calc")]
        public void The_last_search_is_kept_only_where_that_is_chosen(int seconds, string expected)
        {
            TileOverlayWindow window = Open(s => s.KeepSearchSeconds = seconds);
            Type(window, "calc");
            window.Close();

            window = Open(s => s.KeepSearchSeconds = seconds);

            _ = Typed(window).Should().Be(expected);
            window.Close();
        }

        [AvaloniaFact]
        public void It_can_start_with_only_the_search_field()
        {
            TileOverlayWindow window = Open(s => s.StartSmall = true);
            double small = window.Bounds.Height;
            _ = Has(window, "Files").Should().BeFalse();

            Type(window, "f");

            _ = window.Bounds.Height.Should().BeGreaterThan(small + 80);
            window.Close();
        }

        [AvaloniaFact]
        public void Its_top_stays_where_it_is_while_the_results_change()
        {
            TileOverlayWindow window = Open();
            int top = window.Position.Y;

            Type(window, "calc");
            _ = window.Position.Y.Should().Be(top);
            Type(window, "zzz");
            _ = window.Position.Y.Should().Be(top);
            window.Close();
        }

        [AvaloniaFact]
        public void A_size_that_the_user_did_not_drag_is_never_saved()
        {
            TileOverlayWindow window = Open();
            Size full = window.ClientSize;

            // What a late word from the window manager does.
            (window.SizeToContent, window.Width, window.Height) = (SizeToContent.Manual, full.Width, full.Height - 80);
            HeadlessPump.For(60);
            window.MouseMove(new Point(30, 30));
            HeadlessPump.For(60);

            _ = window.SizeToContent.Should().Be(SizeToContent.WidthAndHeight);
            _ = window.ClientSize.Should().Be(full);
            _ = ModuleSettingsStore.Load(ModuleIds.Inlay, () => new InlaySettings()).Scale.Should().Be(100);
            window.Close();
        }

        [AvaloniaTheory]
        [InlineData("fi")]
        [InlineData("e")]
        public void Every_result_shows_its_whole_width(string typed)
        {
            TileOverlayWindow window = Open();
            Type(window, typed);

            List<InlayRow> rows = [.. window.GetVisualDescendants().OfType<InlayRow>()];
            _ = (rows.Count > 8).Should().Be(typed == "e", "a longer list scrolls");
            StackPanel list = (StackPanel)rows[0].Parent!;
            ScrollViewer? scroll = list.FindAncestorOfType<ScrollViewer>();
            double room = scroll?.Bounds.Width ?? list.Bounds.Width;
            foreach (InlayRow row in rows)
            {
                double left = row.TranslatePoint(default, scroll ?? (Visual)list)!.Value.X;
                _ = left.Should().BeGreaterThanOrEqualTo(0);
                _ = (left + row.Bounds.Width).Should().BeLessThanOrEqualTo(room);
            }
        }

        [AvaloniaTheory]
        [InlineData(0, false)]
        [InlineData(40, true)]
        public void The_accent_tints_the_card_only_where_that_is_chosen(int percent, bool tinted)
        {
            TileOverlayWindow window = Open(s => s.AccentTint = percent);

            // The window's frame has a gradient of its own.
            InlayTileView palette = window.GetVisualDescendants().OfType<InlayTileView>().Single();
            _ = palette.GetVisualDescendants().OfType<Border>().Any(b => b.Background is LinearGradientBrush).Should().Be(tinted);
        }

        private static HostServices WithSystem(ISystemCommands system)
        {
            return HostServicesFakes.Create(systemCommands: system);
        }

        /// <summary>Writes down what it was asked for, and does none of it.</summary>
        private sealed class Commands : ISystemCommands
        {
            public List<SystemCommand> Ran { get; } = [];

            public bool Offers(SystemCommand command)
            {
                return true;
            }

            public bool Run(SystemCommand command)
            {
                Ran.Add(command);
                return true;
            }
        }
    }
}
