using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Modules;
using MosaicShell.Host.Capabilities;
using MosaicShell.Host.Tiles.Surfaces;

namespace MosaicShell.Host.Tiles
{
    /// <summary>
    /// A tile over a whole screen (<see cref="IScreenTile"/>): the desktop behind it is dimmed and blurred. It goes with
    /// Esc, a click beside the tile, or when another window is used.
    /// </summary>
    public sealed class ScreenTileWindow : Window
    {
        private static readonly TimeSpan Motion = TimeSpan.FromMilliseconds(320);
        private static readonly Thickness Margins = new(36, 32);

        private readonly Control _surface;
        private readonly Border _place;
        private readonly Panel _root;
        private readonly TransformOperations _away;
        private readonly bool _reducedMotion;
        private bool _leaving;

        public ScreenTileWindow(ModuleInfo info, Control surface, ScreenLook look, IHostUiBridge hostUi, bool reducedMotion)
        {
            (_surface, _reducedMotion) = (surface, reducedMotion);
            Title = $"MosaicShell: {info.DisplayName}";
            WindowDecorations = WindowDecorations.None;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            X11WindowState.ReassertOnShow(this);
            TransparencyLevelHint = look.Blur
                ? [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent]
                : [WindowTransparencyLevel.Transparent];
            Background = Brushes.Transparent;
            TransparencyBackgroundFallback = CardInk.Dim(1);

            bool atSide = look.Place == AlignPreset.TopRight;
            DismissPill dismiss = new()
            {
                Label = ModuleOverlaySettings.DismissPrompt(info.Id, hasFocus: true),
                HorizontalAlignment = atSide ? HorizontalAlignment.Right : HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0),
                [DockPanel.DockProperty] = Dock.Bottom,
            };
            dismiss.Clicked += Leave;
            _place = new Border
            {
                // The tile keeps the height that is left, so that a long one still scrolls.
                Child = new DockPanel { Children = { dismiss, surface } },
                HorizontalAlignment = atSide ? HorizontalAlignment.Right : HorizontalAlignment.Center,
                VerticalAlignment = atSide ? VerticalAlignment.Top : VerticalAlignment.Center,
            };
            _root = new Panel { Background = CardInk.Dim(look.Dim), Children = { _place } };
            Content = _root;
            _away = TransformOperations.Parse(atSide ? "translateX(80px)" : "scale(0.97)");
            if (!reducedMotion)
            {
                _root.Opacity = 0;
                _place.RenderTransform = _away;
                Move(new CubicEaseOut());
            }

            Opened += (_, _) =>
            {
                Win32WindowChrome.StandAlone(this);
                _root.Opacity = 1;
                _place.RenderTransform = TransformOperations.Identity;
                Activate();
            };
            Deactivated += (_, _) => Leave();
            _root.PointerPressed += (_, e) =>
            {
                if (e.Source is not Visual pressed || !(pressed == _surface || _surface.IsVisualAncestorOf(pressed)))
                {
                    Leave();
                }
            };
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && ModuleOverlaySettings.CloseOnEscape(info.Id))
                {
                    e.Handled = true;
                    Leave();
                }
            };
            if (surface is IConfigurableTile configurable)
            {
                configurable.ConfigureRequested += (_, _) =>
                {
                    Leave();
                    hostUi.OpenModuleConfig(info.Id);
                };
            }

            if (surface is IModuleLinks links)
            {
                links.ModuleRequested += (_, moduleId) =>
                {
                    Leave();
                    _ = hostUi.OpenOverlayAsync(moduleId);
                };
            }
        }

        /// <summary>Shows it over the primary screen.</summary>
        public void Appear()
        {
            Screen? screen = Screens.Primary;
            ScreenCover.Fill(this, screen);
            _place.Margin = Margins + ScreenCover.Panels(screen);
            Show();
        }

        /// <summary>One curve for the slide and the fade, as the flyouts have: a fade ahead of the slide hides it.</summary>
        private void Move(Easing curve)
        {
            _root.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = Motion, Easing = curve }];
            _place.Transitions = [new TransformOperationsTransition { Property = RenderTransformProperty, Duration = Motion, Easing = curve }];
        }

        /// <summary>Closes it the way it came, backwards.</summary>
        public void Leave()
        {
            if (_leaving)
            {
                return;
            }

            _leaving = true;
            if (_reducedMotion || !IsVisible)
            {
                Close();
                return;
            }

            _root.IsHitTestVisible = false;
            Move(new CubicEaseIn());
            _root.Opacity = 0;
            _place.RenderTransform = _away;
            _ = DispatcherTimer.RunOnce(Close, Motion);
        }
    }
}
