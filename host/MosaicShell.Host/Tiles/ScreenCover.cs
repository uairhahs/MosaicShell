using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;

namespace MosaicShell.Host.Tiles
{
    /// <summary>What the windows that take a whole screen share.</summary>
    internal static class ScreenCover
    {
        /// <summary>Fills <paramref name="screen"/>, its panels included; without one the window gets a usual screen's size.</summary>
        /// <remarks>
        /// Never as <see cref="WindowState.FullScreen"/>: KWin turns adaptive sync on for a focused full-screen window, and
        /// some monitors go dark or lose the signal each time it changes. A window of a fixed size may cover the panels.
        /// </remarks>
        public static void Fill(Window window, Screen? screen)
        {
            double scale = Scale(screen);
            PixelRect bounds = screen?.Bounds ?? new PixelRect(0, 0, 1920, 1080);
            window.CanResize = false;
            window.Position = bounds.Position;
            window.Width = bounds.Width / scale;
            window.Height = bounds.Height / scale;
        }

        /// <summary>How much of the screen its panels take at each side.</summary>
        public static Thickness Panels(Screen? screen)
        {
            if (screen is null)
            {
                return default;
            }

            double scale = Scale(screen);
            (PixelRect all, PixelRect free) = (screen.Bounds, screen.WorkingArea);
            return new Thickness(
                (free.X - all.X) / scale, (free.Y - all.Y) / scale, (all.Right - free.Right) / scale, (all.Bottom - free.Bottom) / scale);
        }

        private static double Scale(Screen? screen)
        {
            return screen is { Scaling: > 0.1 } ? screen.Scaling : 1;
        }
    }
}
