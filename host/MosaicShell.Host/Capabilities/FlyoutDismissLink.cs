using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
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
        public DismissPill Pill { get; } = new();

        public FlyoutDismissLink()
        {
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
            Content = Pill;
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
        /// Shows it by <paramref name="cluster"/>, at <paramref name="scale"/>, on the screen <paramref name="beside"/> is on.
        /// </summary>
        public void ShowUnder(TesseraFlyoutDismissSpec.PanelBounds cluster, Window beside, double scale = 1)
        {
            double monitorScale = beside.RenderScaling > 0.1 ? beside.RenderScaling : 1.0;
            Pill.ApplyScale(scale);
            // Measured on the pill itself: a window that has never been shown measures 0x0.
            Pill.Measure(Size.Infinity);
            PixelRect work = beside.Screens?.ScreenFromWindow(beside)?.WorkingArea ?? new PixelRect(0, 0, int.MaxValue / 2, int.MaxValue / 2);
            (int x, int y) = TesseraFlyoutDismissSpec.ResolvePlacement(
                cluster,
                (int)Math.Ceiling(Pill.DesiredSize.Width * monitorScale),
                (int)Math.Ceiling(Pill.DesiredSize.Height * monitorScale),
                (int)Math.Round(TesseraFlyoutDismissSpec.GapDip * scale * monitorScale),
                work.Y,
                work.Bottom);
            PixelPoint at = new(x, y);
            if (Position != at)
            {
                Position = at;
            }

            if (!IsVisible)
            {
                Show();
            }

            Opacity = 1;
        }
    }
}
