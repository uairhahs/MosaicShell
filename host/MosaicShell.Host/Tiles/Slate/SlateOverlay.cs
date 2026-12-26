using Avalonia.Platform;
using Avalonia.Threading;
using MosaicShell.Core.Modules.Slate;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Host.Tiles.Slate
{
    /// <summary>
    /// Slate on screen: one window per monitor, opened and closed together. Any key, click or real pointer movement
    /// closes it, and so does input it did not see itself (<see cref="SlateWake"/>).
    /// </summary>
    /// <param name="services">Idle time and battery for the text lines.</param>
    /// <param name="closed">Called once each time every window has gone.</param>
    public sealed class SlateOverlay(HostServices services, Action closed)
    {
        private readonly List<SlateWindow> _windows = [];
        private SlateSettings _settings = new();
        private SlateWake _wake = new();
        private DispatcherTimer? _timer;
        private bool _closing;

        public bool IsOpen => _windows.Count > 0;

        public IReadOnlyList<SlateWindow> Windows => _windows;

        public void Show()
        {
            if (IsOpen)
            {
                Focus();
                return;
            }

            _settings = ModuleSettingsStore.Load("Slate", () => new SlateSettings());
            _wake = new SlateWake();
            _closing = false;

            SlateWindow first = new(_settings, Wake);
            List<Screen> screens = [.. first.Screens.All.OrderByDescending(s => s.IsPrimary)];
            for (int i = 0; i < Math.Max(1, screens.Count); i++)
            {
                SlateWindow window = i == 0 ? first : new SlateWindow(_settings, Wake);
                window.Cover(i < screens.Count ? screens[i] : null, SlateScreens.HasClock(_settings.ClockOn, i, screens.Count));
                window.Closed += OnWindowClosed;
                _windows.Add(window);
            }

            first.Screens.Changed += OnScreensChanged;
            Tick();
            foreach (SlateWindow window in _windows)
            {
                window.Show();
            }

            Focus();
            _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Normal, (_, _) => Tick());
            _timer.Start();
        }

        public void Focus()
        {
            if (IsOpen)
            {
                _windows[0].Activate();
            }
        }

        /// <summary>Closes at once, or after a fade.</summary>
        public void Close(bool fade)
        {
            if (!IsOpen || (_closing && fade))
            {
                return;
            }

            _closing = true;
            _timer?.Stop();
            foreach (SlateWindow window in _windows.ToList())
            {
                window.Leave(fade);
            }
        }

        private void Wake()
        {
            Close(fade: true);
        }

        private void OnScreensChanged(object? sender, EventArgs e)
        {
            Close(fade: false);
        }

        private void OnWindowClosed(object? sender, EventArgs e)
        {
            SlateWindow window = (SlateWindow)sender!;
            window.Closed -= OnWindowClosed;
            _ = _windows.Remove(window);
            if (IsOpen)
            {
                // One closed from outside, by Alt+F4 for example: the rest go too.
                Close(fade: false);
                return;
            }

            _timer?.Stop();
            closed();
        }

        private void Tick()
        {
            TimeSpan idle = services.Idle.IdleTime;
            if (_wake.Woke(idle))
            {
                Wake();
                return;
            }

            SlateMoment moment = new(DateTime.Now, idle, services.Battery.Read());
            foreach (SlateWindow window in _windows)
            {
                window.Tell(moment);
            }
        }
    }
}
