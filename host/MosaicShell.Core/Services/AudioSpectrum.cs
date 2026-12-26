namespace MosaicShell.Core.Services
{
    /// <summary>
    /// How the power of a stretch of sound is spread over its frequencies: a windowed Fourier transform whose result is
    /// read by frequency range, so ranges narrower than one step of the transform still get their share.
    /// </summary>
    public sealed class AudioSpectrum
    {
        /// <summary>Samples per transform; a power of two. At 48 kHz that is 85 ms, in steps of 12 Hz.</summary>
        public const int Size = 4096;

        private readonly double[] _window = new double[Size];
        private readonly double[] _re = new double[Size];
        private readonly double[] _im = new double[Size];
        private readonly double[] _powerBelow = new double[(Size / 2) + 2];
        private readonly double _scale;

        public AudioSpectrum()
        {
            double sum = 0;
            for (int i = 0; i < Size; i++)
            {
                _window[i] = 0.5 - (0.5 * Math.Cos(2 * Math.PI * i / Size));
                sum += _window[i] * _window[i];
            }

            _scale = 4 / (Size * sum);
        }

        /// <summary>Takes <see cref="Size"/> samples, oldest first.</summary>
        public void Analyze(ReadOnlySpan<float> samples)
        {
            for (int i = 0; i < Size; i++)
            {
                _re[i] = samples[i] * _window[i];
                _im[i] = 0;
            }

            Transform(_re, _im);
            for (int k = 0; k <= Size / 2; k++)
            {
                _powerBelow[k + 1] = _powerBelow[k] + (((_re[k] * _re[k]) + (_im[k] * _im[k])) * _scale);
            }
        }

        /// <summary>The power between two frequencies; a full-scale sine wave inside them is 1.</summary>
        public double Power(double fromHz, double toHz, int sampleRate)
        {
            return Below(toHz, sampleRate) - Below(fromHz, sampleRate);
        }

        private double Below(double hz, int sampleRate)
        {
            // Step k stands for the frequencies half a step either side of it.
            double position = Math.Clamp((hz * Size / sampleRate) + 0.5, 0, (Size / 2) + 1);
            int whole = Math.Min((int)position, Size / 2);
            return _powerBelow[whole] + ((position - whole) * (_powerBelow[whole + 1] - _powerBelow[whole]));
        }

        /// <summary>In-place radix-2 fast Fourier transform.</summary>
        private static void Transform(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1)
                {
                    j ^= bit;
                }

                j ^= bit;
                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }

            for (int length = 2; length <= n; length <<= 1)
            {
                int half = length / 2;
                for (int k = 0; k < half; k++)
                {
                    (double sin, double cos) = Math.SinCos(-2 * Math.PI * k / length);
                    for (int a = k; a < n; a += length)
                    {
                        int b = a + half;
                        double r = (re[b] * cos) - (im[b] * sin);
                        double i = (re[b] * sin) + (im[b] * cos);
                        (re[b], im[b]) = (re[a] - r, im[a] - i);
                        (re[a], im[a]) = (re[a] + r, im[a] + i);
                    }
                }
            }
        }
    }
}
