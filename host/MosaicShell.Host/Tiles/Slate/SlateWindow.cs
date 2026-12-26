using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Threading;
using MosaicShell.Core.Modules.Slate;
using MosaicShell.Core.Settings;
using MosaicShell.Host.Capabilities;

namespace MosaicShell.Host.Tiles.Slate
{
    /// <summary>Slate on one monitor: the background, and the clock where it was asked for.</summary>
    public sealed class SlateWindow : Window
    {
        private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(450);

        /// <summary>The shortcut that opened Slate may still be held down.</summary>
        private static readonly TimeSpan KeyGrace = TimeSpan.FromMilliseconds(600);

        private readonly SlateSettings _settings;
        private readonly Action _wake;
        private readonly SlateWake _pointer = new();
        private readonly Stopwatch _shown = new();
        private readonly Panel _root = new() { Opacity = 0 };

        /// <param name="settings">Read once: any input closes Slate, so it never changes while open.</param>
        /// <param name="wake">Called when someone uses this window.</param>
        public SlateWindow(SlateSettings settings, Action wake)
        {
            _settings = settings;
            _wake = wake;
            Title = "MosaicShell: Slate";
            WindowDecorations = WindowDecorations.None;
            CanResize = false;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            X11WindowState.ReassertOnShow(this);
            Cursor = new Cursor(StandardCursorType.None);
            TransparencyLevelHint = settings.BlurDesktop
                ? [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent]
                : [WindowTransparencyLevel.Transparent];
            Background = Brushes.Transparent;
            TransparencyBackgroundFallback = new ImmutableSolidColorBrush(SlateFace.Parse(settings.BackgroundColor));
            _root.Transitions =
            [
                new DoubleTransition { Property = OpacityProperty, Duration = Fade, Easing = new SineEaseInOut() },
            ];
            Content = _root;
            Opened += (_, _) =>
            {
                _shown.Start();
                _root.Opacity = 1;
                Face?.Enter(Theming.ReducedMotion.IsOn);
            };
        }

        /// <summary>The clock, or null on a screen that shows only the background.</summary>
        public SlateFace? Face { get; private set; }

        /// <summary>Fills <paramref name="screen"/>; without one the window keeps a usual screen's size.</summary>
        public void Cover(Screen? screen, bool hasClock)
        {
            double scale = screen is { Scaling: > 0.1 } ? screen.Scaling : 1;
            PixelRect bounds = screen?.Bounds ?? new PixelRect(0, 0, 1920, 1080);
            Position = bounds.Position;
            Width = bounds.Width / scale;
            Height = bounds.Height / scale;
            if (screen is not null && !OperatingSystem.IsWindows())
            {
                // KWin keeps an ordinary window clear of the panels.
                WindowState = WindowState.FullScreen;
            }

            Size size = new(Width, Height);
            _root.Children.Clear();
            _root.Children.Add(SlateFace.CreateBackground(_settings, hasClock));
            Face = hasClock ? SlateFace.Create(_settings, size) : null;
            if (Face is not null)
            {
                _root.Children.Add(Face);
            }
        }

        public void Tell(SlateMoment moment)
        {
            Face?.Tell(moment);
        }

        /// <summary>Closes the window, after a fade when <paramref name="fade"/>.</summary>
        public void Leave(bool fade)
        {
            if (!fade || !IsVisible)
            {
                Close();
                return;
            }

            _root.Opacity = 0;
            _ = DispatcherTimer.RunOnce(Close, Fade);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == Key.Escape || _shown.Elapsed > KeyGrace)
            {
                e.Handled = true;
                _wake();
            }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            _wake();
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            Point at = e.GetPosition(this);
            if (_pointer.PointerWoke(at.X, at.Y, _shown.Elapsed))
            {
                _wake();
            }
        }
    }
}
