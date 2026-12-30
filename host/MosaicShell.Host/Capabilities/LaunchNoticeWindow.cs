using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using MosaicShell.Core.Modules.Chord;
using MosaicShell.Core.Services;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>
    /// Says for a moment what a shortcut opened (<see cref="ChordNotices"/>). It never takes a click or the keyboard,
    /// which belong to what is opening.
    /// </summary>
    internal sealed class LaunchNoticeWindow : Window
    {
        /// <summary>Room around a card for its way in.</summary>
        private const double Room = 24;
        private static readonly TimeSpan Move = TimeSpan.FromMilliseconds(220);
        private static readonly TimeSpan Stay = TimeSpan.FromMilliseconds(1300);

        private readonly string _place;
        private readonly Control _content;
        private readonly TransformOperations _away;

        public LaunchNoticeWindow(LaunchNotice notice, IAppIcons icons, ISystemAccent accent, bool reducedMotion)
        {
            _place = notice.Place == ChordNotices.None ? ChordNotices.Bottom : notice.Place;
            string text = notice.Opened ? notice.Name : $"{notice.Name} could not be opened";
            Title = "MosaicShell: " + text;
            WindowDecorations = WindowDecorations.None;
            CanResize = false;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
            Background = Brushes.Transparent;
            X11WindowState.ReassertOnShow(this);
            X11WindowState.DeclareOverlay(this);
            WindowStartupLocation = WindowStartupLocation.Manual;

            CardInk ink = CardInk.For(accent, light: false);
            _content = _place switch
            {
                ChordNotices.Centre => Centre(notice, text, ink, icons),
                ChordNotices.Side => Side(notice, text, ink, icons),
                _ => Bottom(notice, text, ink, icons),
            };
            AutomationProperties.SetName(_content, text);
            _away = TransformOperations.Parse(_place switch
            {
                ChordNotices.Side => "translateX(-60px)",
                ChordNotices.Centre => "scale(0.94)",
                _ => "translateY(24px)",
            });
            Content = _content;
            if (!reducedMotion)
            {
                _content.Opacity = 0;
                _content.RenderTransform = _away;
                _content.Transitions =
                [
                    new DoubleTransition { Property = OpacityProperty, Duration = Move },
                    new TransformOperationsTransition { Property = RenderTransformProperty, Duration = Move, Easing = new CubicEaseOut() },
                ];
            }

            Opened += (_, _) =>
            {
                Win32WindowChrome.StandAlone(this);
                _content.Opacity = 1;
                _content.RenderTransform = TransformOperations.Identity;
                _ = DispatcherTimer.RunOnce(() => Leave(reducedMotion), Stay);
            };
        }

        /// <summary>Shows it on the primary screen.</summary>
        public void Appear()
        {
            if (Screens.Primary is { } screen)
            {
                Put(screen);
            }

            // Before it is on screen, so that not even its first frame takes a click.
            if (OperatingSystem.IsWindows())
            {
                Win32WindowChrome.ApplyOverlayStylesNow(this, clickThrough: true);
            }
            else
            {
                _ = X11FocusDim.Apply(this);
            }

            Show();
        }

        private void Put(Screen screen)
        {
            double scale = screen.Scaling > 0.1 ? screen.Scaling : 1;
            if (_place == ChordNotices.Centre)
            {
                (Position, Width, Height) = (screen.Bounds.Position, screen.Bounds.Width / scale, screen.Bounds.Height / scale);
                return;
            }

            _content.Measure(Size.Infinity);
            (Width, Height) = (_content.DesiredSize.Width, _content.DesiredSize.Height);
            PixelRect area = screen.WorkingArea;
            PixelSize size = PixelSize.FromSize(new Size(Width, Height), scale);
            Position = _place == ChordNotices.Side
                ? new PixelPoint(area.X, area.Y + (area.Height / 8))
                : new PixelPoint(area.X + ((area.Width - size.Width) / 2), area.Bottom - size.Height);
        }

        private void Leave(bool atOnce)
        {
            if (atOnce)
            {
                Close();
                return;
            }

            _content.Opacity = 0;
            _content.RenderTransform = _away;
            _ = DispatcherTimer.RunOnce(Close, Move);
        }

        private static Border Bottom(LaunchNotice notice, string text, CardInk ink, IAppIcons icons)
        {
            return new Border
            {
                Margin = new Thickness(Room),
                Padding = new Thickness(10, 9, 20, 9),
                CornerRadius = new CornerRadius(16),
                Background = CardInk.DarkCard,
                BorderBrush = ink.Hair,
                BorderThickness = new Thickness(1),
                Child = Line(notice, text, 15, FontWeight.Medium, 32, 12, ink, icons),
            };
        }

        private static Border Side(LaunchNotice notice, string text, CardInk ink, IAppIcons icons)
        {
            return new Border
            {
                Margin = new Thickness(0, Room, Room, Room),
                Height = 48,
                Padding = new Thickness(18, 0, 17, 0),
                CornerRadius = new CornerRadius(0, 14, 14, 0),
                Background = CardInk.DarkCard,
                BorderBrush = ink.Accent,
                BorderThickness = new Thickness(0, 0, 3, 0),
                Child = Line(notice, text, 15, FontWeight.Medium, 30, 12, ink, icons),
            };
        }

        private static Border Centre(LaunchNotice notice, string text, CardInk ink, IAppIcons icons)
        {
            StackPanel line = Line(notice, text, 40, FontWeight.Light, 60, 20, ink, icons);
            line.HorizontalAlignment = HorizontalAlignment.Center;
            return new Border { Background = CardInk.Dim(0.55), Child = line };
        }

        /// <summary>The icon of what opened, or a tick for something that was only done.</summary>
        private static Control Mark(LaunchNotice notice, double side, CardInk ink, IAppIcons icons)
        {
            return notice.Target.Length > 0
                ? new AppMark(notice.Name, side, true, ink, icons, notice.Target)
                : new MaterialIcon { Kind = MaterialIconKind.Check, Width = side * 0.8, Height = side * 0.8, Foreground = ink.Accent };
        }

        private static StackPanel Line(LaunchNotice notice, string text, double size, FontWeight weight, double icon, double gap, CardInk ink, IAppIcons icons)
        {
            TextBlock name = CardInk.Write(size, ink.Text, weight, text);
            name.VerticalAlignment = VerticalAlignment.Center;
            name.MaxWidth = size * 24;
            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = gap,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { Mark(notice, icon, ink, icons), name },
            };
        }
    }
}
