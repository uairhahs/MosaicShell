using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using MosaicShell.Core.Modules;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Tiles;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tests
{
    /// <summary>Inlay on screen, driven from the keyboard. Pins stand in for installed apps, which differ per computer.</summary>
    public sealed class InlayTileTests : HeadlessHostTest
    {
        private readonly List<string> _started = [];
        private bool _starts = true;

        private TileOverlayWindow Open(string style = "Windows11", params string[] pins)
        {
            ModuleSettingsStore.Save(ModuleIds.Inlay, new InlaySettings { Style = style, Pins = [.. pins] });
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Inlay, new InlayTileView(target =>
            {
                _started.Add(target);
                return _starts;
            }));
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        private static void Press(TileOverlayWindow window, params Key[] keys)
        {
            foreach (Key key in keys)
            {
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
                Dispatcher.UIThread.RunJobs();
            }
        }

        private static void Type(TileOverlayWindow window, string text)
        {
            window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        [AvaloniaTheory]
        [InlineData("Windows11")]
        [InlineData("Flat")]
        [InlineData("SideBar")]
        [InlineData("ClassicWavy")]
        public void Typing_right_away_and_pressing_Enter_starts_the_match_and_closes(string style)
        {
            TileOverlayWindow window = Open(style, "/apps/zzfirst", "/apps/zzsecond");

            Type(window, "zzsec");
            Press(window, Key.Enter);

            _ = _started.Should().Equal("/apps/zzsecond");
            _ = window.IsVisible.Should().BeFalse();
        }

        [AvaloniaFact]
        public void The_arrow_keys_move_the_highlight()
        {
            TileOverlayWindow window = Open(pins: ["/apps/zzone", "/apps/zztwo", "/apps/zzthree"]);

            Press(window, Key.Up, Key.Down, Key.Down, Key.Up, Key.Enter);

            _ = _started.Should().Equal("/apps/zztwo");
        }

        [AvaloniaFact]
        public void An_app_that_does_not_start_leaves_the_window_open_and_says_so()
        {
            _starts = false;
            TileOverlayWindow window = Open(pins: "/apps/zzbroken");

            Press(window, Key.Enter);

            _ = window.IsVisible.Should().BeTrue();
            _ = window.GetVisualDescendants().OfType<TextBlock>().Should()
                .Contain(t => t.IsVisible && t.Text == "zzbroken could not be started");
            window.Close();
        }

        [AvaloniaFact]
        public void What_matches_nothing_is_not_started_unless_it_is_a_path()
        {
            TileOverlayWindow window = Open();

            Type(window, "zz no such app");
            Press(window, Key.Enter);
            _ = _started.Should().BeEmpty();

            window.GetVisualDescendants().OfType<TextBox>().Single().Text = "/opt/zz/tool";
            Dispatcher.UIThread.RunJobs();
            Press(window, Key.Enter);
            _ = _started.Should().Equal("/opt/zz/tool");
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void Using_another_window_closes_it_if_the_setting_says_so(bool closes)
        {
            ModuleSettingsStore.Save(ModuleIds.Inlay, new InlaySettings { CloseOnClickAway = closes });
            TileOverlayWindow window = WidgetWindows.Open(ModuleIds.Inlay, new InlayTileView(_ => true));
            Dispatcher.UIThread.RunJobs();

            // The pretend desktop has no active window, so say what a real one says.
            window.GetVisualDescendants().OfType<InlayTileView>().Single().OnDeactivated(null, EventArgs.Empty);
            Dispatcher.UIThread.RunJobs();

            _ = window.IsVisible.Should().Be(!closes);
            window.Close();
        }
    }
}
