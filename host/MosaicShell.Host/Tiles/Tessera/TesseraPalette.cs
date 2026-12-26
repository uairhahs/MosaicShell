using Avalonia.Media;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;

namespace MosaicShell.Host.Tiles.Tessera
{
    /// <summary>YourFlyouts Fluent palette: accent from settings or the system accent; shell alpha from soft-frost material.</summary>
    public static class TesseraPalette
    {
        public static void ApplyMaterial(TesseraFlyoutMaterial material)
        {
            ShellAlpha = material.ShellAlpha;
            UseEdgeBlend = material.UseEdgeBlend;
            Material = material;
        }

        /// <summary>The material last applied; the default frost until a flyout applies one.</summary>
        public static TesseraFlyoutMaterial Material { get; private set; } = TesseraFlyoutMaterialFactory.Create(useAcrylic: true);

        public static byte ShellAlpha { get; private set; } = TesseraFlyoutMaterialFactory.SoftFrostShellAlpha;
        public static bool UseEdgeBlend { get; private set; } = true;

        public static Color Primary => Color.FromArgb(ShellAlpha, 0x11, 0x11, 0x1b);
        public static Color PrimarySolid => Color.FromArgb(
            (byte)Math.Min(255, ShellAlpha + 20), 0x11, 0x11, 0x1b);
        public static Color Font { get; } = Color.FromRgb(255, 255, 255);
        public static Color FontMuted { get; } = Color.FromRgb(150, 150, 150);
        public static Color TrackBack { get; } = Color.FromArgb(50, 255, 255, 255);
        public static Color Accent { get; private set; } = Color.FromRgb(2, 115, 205);
        public static Color OnAccent { get; private set; } = Color.FromRgb(255, 255, 255);

        /// <summary>
        /// Apply the configured accent, or the system accent when none is set. Each flyout build calls this, so an accent
        /// changed on the desktop shows on the next flyout.
        /// </summary>
        public static void ApplyAccentFromSettings(string? accentColor, ISystemAccent system)
        {
            if (TesseraAccentColor.TryParse(accentColor, out byte r, out byte g, out byte b))
            {
                SetAccent(Color.FromRgb(r, g, b));
            }
            else
            {
                (byte a, r, g, b) = system.Current;
                SetAccent(Color.FromArgb(a, r, g, b));
            }
        }

        public static Color LightenAccent(double amount)
        {
            return Lighten(Accent, amount);
        }

        public static Color Lighten(Color c, double amount)
        {
            static byte L(byte v, double a)
            {
                return (byte)Math.Clamp(v + ((255 - v) * a), 0, 255);
            }

            return Color.FromRgb(L(c.R, amount), L(c.G, amount), L(c.B, amount));
        }

        private static void SetAccent(Color color)
        {
            Accent = color;
            OnAccent = ContrastOn(color);
        }

        private static Color ContrastOn(Color c)
        {
            double lum = (0.299 * c.R) + (0.587 * c.G) + (0.114 * c.B);
            return lum > 150 ? Color.FromRgb(27, 27, 30) : Color.FromRgb(255, 255, 255);
        }
        public static IBrush FontBrush => new SolidColorBrush(Font);
        public static IBrush FontMutedBrush => new SolidColorBrush(FontMuted);
        public static IBrush AccentBrush => new SolidColorBrush(Accent);
        public static IBrush OnAccentBrush => new SolidColorBrush(OnAccent);
        public static IBrush TrackBackBrush => new SolidColorBrush(TrackBack);
        public static IBrush StrokeBrush => new SolidColorBrush(Color.FromArgb(90, 255, 255, 255));
    }
}
