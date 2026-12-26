using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Pulse
{
    /// <summary>One bar of the <see cref="PulseShapes.Bar"/> shape. <paramref name="Band"/> is the level it shows.</summary>
    public readonly record struct PulseBar(double X, double Y, double Width, double Height, int Band, bool IsReflection);

    /// <summary>One bar of the <see cref="PulseShapes.Round"/> shape, from its inner to its outer end.</summary>
    public readonly record struct PulseSpoke(double InnerX, double InnerY, double OuterX, double OuterY, int Band);

    /// <summary>One layer of the <see cref="PulseShapes.Wave"/> shape: how high it is, how finely it follows the sound, how solid it is.</summary>
    public readonly record struct PulseWaveLayer(double HeightShare, int BandFactor, double Opacity);

    /// <summary>Where Pulse draws, in units of the widget before tilting and fitting to the screen.</summary>
    public static class PulseGeometry
    {
        /// <summary>The space between the two halves of a vertical mirror or reflection.</summary>
        private const double HalfGap = 5;

        private const double ReflectionShare = 0.5;

        /// <summary>The wave's layers, back to front.</summary>
        public static IReadOnlyList<PulseWaveLayer> WaveLayers { get; } = [new(1, 1, 0.12), new(0.4, 2, 0.42), new(1.0 / 6, 4, 1)];

        /// <summary>The untilted drawing's size.</summary>
        public static (double Width, double Height) Size(PulseSettings settings)
        {
            PulsePreset preset = PulsePreset.For(settings.Style);
            double reach = settings.Height + preset.Shortest + preset.Lift;
            switch (settings.VisualizerType)
            {
                case PulseShapes.Round:
                    double across = (2 * (settings.Radius + reach)) + settings.BarWidth;
                    return (across, across);
                case PulseShapes.Wave:
                    return (settings.WaveWidth, settings.Height + preset.Shortest);
                default:
                    double side = (settings.Bands * (settings.BarWidth + settings.Gap)) - settings.Gap;
                    double lower = settings.Mirror switch
                    {
                        PulseMirrors.Reflection => HalfGap + (reach * ReflectionShare),
                        PulseMirrors.Vertical or PulseMirrors.Both => HalfGap + reach,
                        _ => 0,
                    };
                    return (MirrorsSideways(settings) ? (2 * side) + settings.Gap : side, reach + lower);
            }
        }

        /// <summary>The size of the box the drawing needs once it is tilted.</summary>
        public static (double Width, double Height) TiltedSize(PulseSettings settings)
        {
            (double width, double height) = Size(settings);
            (double sin, double cos) = Math.SinCos(Tilt(settings) * Math.PI / 180);
            return ((width * Math.Abs(cos)) + (height * Math.Abs(sin)), (width * Math.Abs(sin)) + (height * Math.Abs(cos)));
        }

        /// <summary>The <see cref="PulseSettings.Scale"/> at which the drawing just fits a box of this size.</summary>
        public static int ScaleToFit(PulseSettings settings, double width, double height)
        {
            (double fullWidth, double fullHeight) = TiltedSize(settings);
            double fit = Math.Min(width / fullWidth, height / fullHeight);
            return (int)Math.Clamp(Math.Round(fit * 100), PulseSettings.MinScale, PulseSettings.MaxScale);
        }

        /// <summary>Degrees clockwise; only bars tilt.</summary>
        public static double Tilt(PulseSettings settings)
        {
            return settings.VisualizerType is PulseShapes.Round or PulseShapes.Wave ? 0 : PulsePreset.For(settings.Style).Tilt;
        }

        public static IEnumerable<PulseBar> Bars(PulseSettings settings, IReadOnlyList<double> levels)
        {
            PulsePreset preset = PulsePreset.For(settings.Style);
            double pitch = settings.BarWidth + settings.Gap;
            double baseLine = settings.Height + preset.Shortest + preset.Lift;
            bool sideways = MirrorsSideways(settings);
            double right = sideways ? levels.Count * pitch : 0;
            for (int band = 0; band < levels.Count; band++)
            {
                // Mirrored sideways, the bass meets in the middle.
                double[] columns = sideways
                    ? [right + (band * pitch), (levels.Count - 1 - band) * pitch]
                    : [band * pitch];
                double length = preset.Shortest + (settings.Height * levels[band]);
                double lift = preset.Lift * levels[band];
                foreach (double x in columns)
                {
                    yield return new PulseBar(x, baseLine - lift - length, settings.BarWidth, length, band, false);
                    if (settings.Mirror is PulseMirrors.Vertical or PulseMirrors.Both)
                    {
                        yield return new PulseBar(x, baseLine + HalfGap + lift, settings.BarWidth, length, band, false);
                    }
                    else if (settings.Mirror == PulseMirrors.Reflection)
                    {
                        yield return new PulseBar(
                            x, baseLine + HalfGap + (lift * ReflectionShare), settings.BarWidth, length * ReflectionShare, band, true);
                    }
                }
            }
        }

        public static IEnumerable<PulseSpoke> Spokes(PulseSettings settings, IReadOnlyList<double> levels)
        {
            PulsePreset preset = PulsePreset.For(settings.Style);
            double centre = Size(settings).Width / 2;
            for (int band = 0; band < levels.Count; band++)
            {
                double degrees = preset.StartAngle + (band * preset.Sweep / levels.Count);
                (double sin, double cos) = Math.SinCos(degrees * Math.PI / 180);
                double inner = settings.Radius + (preset.Lift * levels[band]);
                double outer = inner + preset.Shortest + (settings.Height * levels[band]);
                yield return new PulseSpoke(
                    centre - (cos * inner), centre - (sin * inner), centre - (cos * outer), centre - (sin * outer), band);
            }
        }

        /// <summary>The top edge of a wave layer, left to right.</summary>
        public static IEnumerable<(double X, double Y)> Wave(PulseSettings settings, PulseWaveLayer layer, IReadOnlyList<double> levels)
        {
            (double width, double height) = Size(settings);
            double shortest = PulsePreset.For(settings.Style).Shortest;
            for (int i = 0; i < levels.Count; i++)
            {
                yield return (width * i / (levels.Count - 1), height - shortest - (settings.Height * layer.HeightShare * levels[i]));
            }
        }

        private static bool MirrorsSideways(PulseSettings settings)
        {
            return settings.Mirror is PulseMirrors.Horizontal or PulseMirrors.Both;
        }
    }
}
