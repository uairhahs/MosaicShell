using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Pulse
{
    /// <summary>
    /// One box of the mosaic. <paramref name="Position"/> is where its colour is on the palette and
    /// <paramref name="Shade"/> how bright it is, both from 0 to 1.
    /// </summary>
    public readonly record struct PulseBox(double X, double Y, double Width, double Height, int Band, double Position, double Shade);

    /// <summary>
    /// The <see cref="PulseShapes.Mosaic"/> shape: boxes of mixed sizes packed into a rectangle. A loud box grows and its
    /// neighbours give way, so the rectangle stays full. The packing is the same every time for the same settings.
    /// </summary>
    public sealed class PulseMosaic
    {
        private const int MaxDetail = 40;

        /// <summary>A box's share of the room is its area at rest times this in silence, and more with sound.</summary>
        private const double Quiet = 0.4;
        private const double Swell = 2.6;

        private readonly double _width;
        private readonly double _height;
        private readonly Node _root;

        public PulseMosaic(PulseSettings settings)
        {
            (_width, _height) = PulseGeometry.Size(settings);
            double side = _width / Math.Min(settings.Bands, MaxDetail);
            _root = Split(new Random(20), 0, 0, _width, _height, side * side, settings.Bands);
        }

        public IEnumerable<PulseBox> Boxes(IReadOnlyList<double> levels)
        {
            _ = _root.Weigh(levels);
            return Place(_root, 0, 0, _width, _height);
        }

        private Node Split(Random random, double x, double y, double width, double height, double cell, int bands)
        {
            // Most boxes stop near the cell size; a few stop earlier and stay big.
            double stopAt = cell * (random.NextDouble() < 0.12 ? 7 : 1.7);
            if (width * height <= stopAt)
            {
                double across = (x + (width / 2)) / _width;
                double down = (y + (height / 2)) / _height;
                return new Node
                {
                    Area = width * height,
                    Band = (int)Math.Round(Field(across, down, 0) * (bands - 1)),
                    Position = Math.Clamp(Field(across, down, 2.1) + ((random.NextDouble() - 0.5) * 0.3), 0, 1),
                    Shade = 0.45 + (0.55 * random.NextDouble()),
                };
            }

            bool sideways = width > height;
            double share = 0.35 + (0.3 * random.NextDouble());
            return new Node
            {
                Sideways = sideways,
                First = sideways
                    ? Split(random, x, y, width * share, height, cell, bands)
                    : Split(random, x, y, width, height * share, cell, bands),
                Second = sideways
                    ? Split(random, x + (width * share), y, width * (1 - share), height, cell, bands)
                    : Split(random, x, y + (height * share), width, height * (1 - share), cell, bands),
            };
        }

        /// <summary>A soft pattern from 0 to 1, so boxes near each other share a colour and move together.</summary>
        private static double Field(double x, double y, double shift)
        {
            double waves = Math.Sin((x * 5.1) + (y * 2.3) + shift) + Math.Sin((y * 6.2) - (x * 3.4) + (shift * 1.7));
            return Math.Clamp(0.5 + (waves / 4), 0, 1);
        }

        private static IEnumerable<PulseBox> Place(Node node, double x, double y, double width, double height)
        {
            if (node.First is null || node.Second is null)
            {
                return [new PulseBox(x, y, width, height, node.Band, node.Position, node.Shade)];
            }

            double share = node.First.Weight / node.Weight;
            return node.Sideways
                ? Place(node.First, x, y, width * share, height).Concat(Place(node.Second, x + (width * share), y, width * (1 - share), height))
                : Place(node.First, x, y, width, height * share).Concat(Place(node.Second, x, y + (height * share), width, height * (1 - share)));
        }

        private sealed class Node
        {
            public Node? First { get; init; }
            public Node? Second { get; init; }
            public bool Sideways { get; init; }
            public double Area { get; init; }
            public int Band { get; init; }
            public double Position { get; init; }
            public double Shade { get; init; }
            public double Weight { get; private set; }

            public double Weigh(IReadOnlyList<double> levels)
            {
                Weight = First is null || Second is null
                    ? Area * (Quiet + (Swell * levels[Band]))
                    : First.Weigh(levels) + Second.Weigh(levels);
                return Weight;
            }
        }
    }
}
