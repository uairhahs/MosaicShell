using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>
    /// The <see cref="DismissPill"/> under a Tessera flyout cluster or an overlay. Its own small window, because theirs
    /// are clipped to their cards and the pill sits outside the card.
    /// </summary>
    internal sealed class FlyoutDismissLink : Window
    {
        private readonly StackPanel _row;

        public DismissPill Pill { get; } = new();

        /// <param name="before">What stands left of it, if anything.</param>
        public FlyoutDismissLink(Control? before = null)
        {
            _row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = TesseraFlyoutDismissSpec.GapDip,
                // Windows makes no window this low, and the rest of the height must not push it down.
                VerticalAlignment = VerticalAlignment.Top,
            };
            if (before is not null)
            {
                _row.Children.Add(before);
            }

            _row.Children.Add(Pill);
            Title = "MosaicShell - Dismiss";
            WindowDecorations = WindowDecorations.None;
            CanResize = false;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            X11WindowState.ReassertOnShow(this);
            X11WindowState.DeclareOverlay(this);
            SizeToContent = SizeToContent.WidthAndHeight;
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
            Background = Brushes.Transparent;
            Content = _row;
            Opacity = 0;
            Transitions =
            [
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(TesseraFlyoutDismissSpec.FadeMs),
                },
            ];
        }

        /// <summary>
        /// Shows it by <paramref name="cluster"/>, at <paramref name="scale"/>, on the screen <paramref name="beside"/> is on;
        /// faded out unless <paramref name="shown"/>. Without <paramref name="dismiss"/> only what stands before the pill
        /// is there, and in the same place.
        /// </summary>
        public void ShowUnder(TesseraFlyoutDismissSpec.PanelBounds cluster, Window beside, double scale = 1, bool shown = true, bool dismiss = true)
        {
            double monitorScale = beside.RenderScaling > 0.1 ? beside.RenderScaling : 1.0;
            Pill.ApplyScale(scale);
            // Measured on the content itself: a window that has never been shown measures 0x0.
            Pill.IsVisible = true;
            _row.Measure(Size.Infinity);
            PixelRect work = beside.Screens?.ScreenFromWindow(beside)?.WorkingArea ?? new PixelRect(0, 0, int.MaxValue / 2, int.MaxValue / 2);
            (int x, int y) = TesseraFlyoutDismissSpec.ResolvePlacement(
                cluster,
                (int)Math.Ceiling(_row.DesiredSize.Width * monitorScale),
                (int)Math.Ceiling(_row.DesiredSize.Height * monitorScale),
                (int)Math.Round(TesseraFlyoutDismissSpec.GapDip * scale * monitorScale),
                work.Y,
                work.Bottom);
            Pill.IsVisible = dismiss;
            PixelPoint at = new(x, y);
            if (Position != at)
            {
                Position = at;
            }

            if (!IsVisible)
            {
                Show();
            }

            Opacity = shown ? 1 : 0;
        }
    }
}
