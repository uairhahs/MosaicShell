using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Pulse
{
    /// <summary>
    /// Turns a spectrum into one level from 0 to 1 per bar, bass first: equal steps of pitch, a decibel scale, an instant
    /// rise, a gradual fall and a blend with the neighbouring bars.
    /// </summary>
    public sealed class PulseLevels(int bands)
    {
        public const double LowestHz = 20;
        public const double HighestHz = 16000;

        /// <summary>The loudness, in decibels, of an empty and of a full bar at the middle sensitivity.</summary>
        public const double QuietDb = -50;

        public const double LoudDb = -3;

        /// <summary>How many decibels one step of the sensitivity setting adds.</summary>
        private const double DbPerSensitivity = 0.4;

        /// <summary>Levels are scaled as if there were this many bars, so more bars do not mean lower ones.</summary>
        private const double ReferenceBands = 30;

        /// <summary>A falling bar lower than this is less than a pixel, and at rest.</summary>
        private const double Lowest = 0.001;

        private readonly double[] _falling = new double[bands];
        private readonly double[] _levels = new double[bands];

        public IReadOnlyList<double> Values => _levels;

        /// <summary>Moves the levels on by <paramref name="elapsedMs"/> towards what <paramref name="spectrum"/> says.</summary>
        public void Update(AudioSpectrum spectrum, int sampleRate, PulseSettings settings, double elapsedMs)
        {
            double keep = settings.FallMs <= 0 ? 0 : Math.Exp(-elapsedMs / settings.FallMs);
            double gain = (settings.Sensitivity - 50) * DbPerSensitivity;
            for (int i = 0; i < bands; i++)
            {
                double power = spectrum.Power(Edge(i), Edge(i + 1), sampleRate) * bands / ReferenceBands;
                double db = (10 * Math.Log10(power + 1e-12)) + gain;
                double level = Math.Clamp((db - QuietDb) / (LoudDb - QuietDb), 0, 1);
                double fallen = level + ((_falling[i] - level) * keep);
                _falling[i] = level >= _falling[i] ? level : fallen < Lowest ? 0 : fallen;
            }

            for (int i = 0; i < bands; i++)
            {
                int from = Math.Max(0, i - settings.Smoothing);
                int to = Math.Min(bands - 1, i + settings.Smoothing);
                double sum = 0;
                for (int j = from; j <= to; j++)
                {
                    sum += _falling[j];
                }

                _levels[i] = sum / (to - from + 1);
            }
        }

        private double Edge(int index)
        {
            return LowestHz * Math.Pow(HighestHz / LowestHz, (double)index / bands);
        }
    }
}
