using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Host.Capabilities
{
    /// <summary>
    /// A <see cref="PillButton"/> under a Tessera flyout cluster or an overlay. Its own small window, because theirs are
    /// clipped to their cards and the pill sits outside the card.
    /// </summary>
    internal sealed class PillLink : Window
    {
        private readonly PillButton _pill;

        public PillLink(PillButton pill, string title)
        {
            _pill = pill;
            // Windows makes no window this low, and the rest of the height must not push it down.
            _pill.VerticalAlignment = VerticalAlignment.Top;
            Title = "MosaicShell - " + title;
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
            Content = _pill;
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
        /// faded out unless <paramref name="shown"/>, and <paramref name="inset"/> units left of the cluster's right edge.
        /// </summary>
        public void ShowUnder(TesseraFlyoutDismissSpec.PanelBounds cluster, Window beside, double scale = 1, bool shown = true, double inset = 0)
        {
            double monitorScale = beside.RenderScaling > 0.1 ? beside.RenderScaling : 1.0;
            _pill.ApplyScale(scale);
            // Measured on the content itself: a window that has never been shown measures 0x0.
            _pill.Measure(Size.Infinity);
            PixelRect work = beside.Screens?.ScreenFromWindow(beside)?.WorkingArea ?? new PixelRect(0, 0, int.MaxValue / 2, int.MaxValue / 2);
            (int x, int y) = TesseraFlyoutDismissSpec.ResolvePlacement(
                cluster,
                (int)Math.Ceiling((_pill.DesiredSize.Width + inset) * monitorScale),
                (int)Math.Ceiling(_pill.DesiredSize.Height * monitorScale),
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

            Opacity = shown ? 1 : 0;
        }
    }
}
