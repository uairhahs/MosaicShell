namespace MosaicShell.Core.Services
{
    /// <summary>Stable percent-space volume math: avoids float jitter (49.6% flipping between 49 and 50).</summary>
    public static class VolumePercent
    {
        public static int ToPercent(double v)
        {
            return (int)Math.Round(Math.Clamp(v, 0, 1) * 100, MidpointRounding.AwayFromZero);
        }

        public static double FromPercent(int percent)
        {
            return Math.Clamp(percent, 0, 100) / 100.0;
        }

        public static double Quantize(double v)
        {
            return FromPercent(ToPercent(v));
        }

        /// <summary>Step by whole percent points (for example +2, as Windows does).</summary>
        public static double Step(double v, int deltaPercent)
        {
            return FromPercent(ToPercent(v) + deltaPercent);
        }
    }
}
