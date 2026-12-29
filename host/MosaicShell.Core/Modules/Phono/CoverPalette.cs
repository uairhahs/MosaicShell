namespace MosaicShell.Core.Modules.Phono
{
    /// <summary>A colour of a cover.</summary>
    public readonly record struct CoverColor(byte R, byte G, byte B)
    {
        /// <summary>How light it is, from 0 to 1, as WCAG's contrast counts it.</summary>
        public double Luminance => (0.2126 * Linear(R)) + (0.7152 * Linear(G)) + (0.0722 * Linear(B));

        public double ContrastWith(CoverColor other)
        {
            (double light, double dark) = (Math.Max(Luminance, other.Luminance), Math.Min(Luminance, other.Luminance));
            return (light + 0.05) / (dark + 0.05);
        }

        internal CoverColor Toward(CoverColor other, double share)
        {
            return new(Mix(R, other.R, share), Mix(G, other.G, share), Mix(B, other.B, share));
        }

        internal int DistanceTo(CoverColor other)
        {
            return Math.Abs(R - other.R) + Math.Abs(G - other.G) + Math.Abs(B - other.B);
        }

        private static byte Mix(byte from, byte to, double share)
        {
            return (byte)Math.Round(from + ((to - from) * share));
        }

        private static double Linear(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }

    /// <summary>The colours Phono takes from a cover: two for the card, dark enough for white text, and a light one for its controls.</summary>
    public sealed record CoverPalette(CoverColor First, CoverColor Second, CoverColor Accent)
    {
        private const double TextContrast = 5.5;
        private const double AccentContrast = 3;
        private const int Apart = 90;
        private static readonly CoverColor White = new(255, 255, 255);
        private static readonly CoverColor Black = new(0, 0, 0);

        /// <summary>The palette of a small copy of the cover, or null without a pixel.</summary>
        public static CoverPalette? From(IReadOnlyCollection<CoverColor> pixels)
        {
            if (pixels.Count == 0)
            {
                return null;
            }

            // Similar pixels together, the most seen first.
            CoverColor[] seen =
            [
                .. pixels
                    .GroupBy(p => (p.R >> 5, p.G >> 5, p.B >> 5))
                    .OrderByDescending(g => g.Count())
                    .Take(12)
                    .Select(g => new CoverColor((byte)g.Average(p => p.R), (byte)g.Average(p => p.G), (byte)g.Average(p => p.B))),
            ];
            CoverColor first = seen[0];
            CoverColor second = seen.Skip(1).Where(c => c.DistanceTo(first) >= Apart).Append(first.Toward(Black, 0.4)).First();
            (first, second) = (DarkEnough(first), DarkEnough(second));
            CoverColor accent = seen.MaxBy(c => c.Luminance);
            while (accent.ContrastWith(first) < AccentContrast || accent.ContrastWith(second) < AccentContrast)
            {
                accent = accent.Toward(White, 0.15);
            }

            return new CoverPalette(first, second, accent);
        }

        private static CoverColor DarkEnough(CoverColor color)
        {
            while (color.ContrastWith(White) < TextContrast)
            {
                color = color.Toward(Black, 0.08);
            }

            return color;
        }
    }
}
