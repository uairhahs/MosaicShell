using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Pulse
{
    /// <summary>
    /// One box of the mosaic. <paramref name="Position"/> is where its colour is on the palette, <paramref name="Shade"/>
    /// how bright it is at rest and <paramref name="Energy"/> how much sound is in it, all from 0 to 1.
    /// </summary>
    public readonly record struct PulseBox(double X, double Y, double Width, double Height, double Energy, double Position, double Shade);

    /// <summary>
    /// The <see cref="PulseShapes.Mosaic"/> shape: boxes of mixed sizes packed into a rectangle. Sound puts energy into a
    /// box, which swells, passes the energy to the boxes it touches and takes room from the quieter ones for good. So the
    /// mosaic starts the same for the same settings, never plays the same way twice, and rests where the sound left it.
    /// </summary>
    public sealed class PulseMosaic
    {
        private const int MaxDetail = 40;

        /// <summary>A box's share of the room is its own room times this at rest, and more with energy.</summary>
        private const double Quiet = 0.4;
        private const double Swell = 2.6;

        /// <summary>How long energy takes to enter a box, to even out with the boxes it touches, and to fade.</summary>
        private const double EnterMs = 25;
        private const double SpreadMs = 260;
        private const double FadeMs = 350;

        /// <summary>Less energy than this cannot be seen, and is none.</summary>
        private const double LeastEnergy = 0.002;

        /// <summary>The share of its room a box can lose to a neighbour in a second, and how much of that is chance.</summary>
        private const double TradePerSecond = 0.5;
        private const double Chance = 1.5;

        /// <summary>The least and most room a box can end up with, as a multiple of what it started with.</summary>
        private const double LeastRoom = 0.3;
        private const double MostRoom = 4;

        /// <summary>How far the colours and the bands wander over the mosaic in a second of full sound.</summary>
        private const double DriftPerSecond = 0.25;

        /// <summary>A longer pause than this between two steps, such as after sleep, counts as this long.</summary>
        private const double LongestStepMs = 100;

        private readonly double _width;
        private readonly double _height;
        private readonly int _bands;
        private readonly Node _root;
        private readonly List<Node> _boxes = [];
        private readonly List<(Node One, Node Other)> _touching = [];
        private double _drift;

        public PulseMosaic(PulseSettings settings)
        {
            (_width, _height) = PulseGeometry.Size(settings);
            _bands = settings.Bands;
            double side = _width / Math.Min(_bands, MaxDetail);
            _root = Split(new Random(20), 0, 0, _width, _height, side * side);
            for (int i = 0; i < _boxes.Count; i++)
            {
                for (int j = i + 1; j < _boxes.Count; j++)
                {
                    if (Touch(_boxes[i], _boxes[j]))
                    {
                        _touching.Add((_boxes[i], _boxes[j]));
                    }
                }
            }
        }

        /// <summary>Whether any box still has energy. Without it nothing changes until there is sound.</summary>
        public bool IsMoving => _boxes.Any(b => b.Energy > 0);

        /// <summary>Whether this mosaic can go on under <paramref name="settings"/>, or a new one has to start.</summary>
        public bool Fits(PulseSettings settings)
        {
            return _bands == settings.Bands && PulseGeometry.Size(settings) == (_width, _height);
        }

        /// <summary>Moves the mosaic on by <paramref name="elapsedMs"/> with this much sound in each band.</summary>
        public void Step(IReadOnlyList<double> levels, double elapsedMs)
        {
            double ms = Math.Clamp(elapsedMs, 0, LongestStepMs);
            _drift += levels.Average() * DriftPerSecond * ms / 1000;
            double enter = 1 - Math.Exp(-ms / EnterMs);
            double keep = Math.Exp(-ms / FadeMs);
            foreach (Node box in _boxes)
            {
                double level = levels[(int)Math.Round(Field(box.Across, box.Down, _drift) * (_bands - 1))];
                box.Energy = level > box.Energy ? box.Energy + ((level - box.Energy) * enter) : box.Energy * keep;
                box.Gain = 0;
            }

            // What one box gives, the other gets: energy flows to the quieter box, room to the louder one.
            double spread = Math.Min(ms / SpreadMs, 0.5);
            foreach ((Node one, Node other) in _touching)
            {
                double difference = one.Energy - other.Energy;
                double passed = difference * spread / Math.Max(one.Neighbours, other.Neighbours);
                one.Gain -= passed;
                other.Gain += passed;

                double kick = (Random.Shared.NextDouble() - 0.5) * Chance * (one.Energy + other.Energy);
                Trade(one, other, (difference + kick) * TradePerSecond * ms / 1000);
            }

            foreach (Node box in _boxes)
            {
                double energy = Math.Clamp(box.Energy + box.Gain, 0, 1);
                box.Energy = energy < LeastEnergy ? 0 : energy;
            }
        }

        public IEnumerable<PulseBox> Boxes()
        {
            _ = _root.Weigh();
            return Place(_root, 0, 0, _width, _height);
        }

        private static void Trade(Node one, Node other, double share)
        {
            (Node taker, Node giver) = share > 0 ? (one, other) : (other, one);

            // Trading slows down as either box nears its limit.
            double wanted = 1 - (taker.Room / (taker.Area * MostRoom));
            double spare = 1 - (giver.Area * LeastRoom / giver.Room);
            double room = Math.Abs(share) * wanted * spare * Math.Min(taker.Room, giver.Room);
            taker.Room += room;
            giver.Room -= room;
        }

        private static bool Touch(Node one, Node other)
        {
            const double Near = 1e-6;
            double across = Math.Min(one.Right, other.Right) - Math.Max(one.Left, other.Left);
            double down = Math.Min(one.Bottom, other.Bottom) - Math.Max(one.Top, other.Top);
            bool touch = across > -Near && down > -Near && Math.Max(across, down) > Near;
            if (touch)
            {
                one.Neighbours++;
                other.Neighbours++;
            }

            return touch;
        }

        private Node Split(Random random, double x, double y, double width, double height, double cell)
        {
            // Most boxes stop near the cell size; a few stop earlier and stay big.
            double stopAt = cell * (random.NextDouble() < 0.12 ? 7 : 1.7);
            if (width * height <= stopAt)
            {
                Node box = new()
                {
                    Left = x,
                    Top = y,
                    Right = x + width,
                    Bottom = y + height,
                    Across = (x + (width / 2)) / _width,
                    Down = (y + (height / 2)) / _height,
                    Area = width * height,
                    Room = width * height,
                    Tint = (random.NextDouble() - 0.5) * 0.3,
                    Shade = 0.45 + (0.55 * random.NextDouble()),
                };
                _boxes.Add(box);
                return box;
            }

            bool sideways = width > height;
            double share = 0.35 + (0.3 * random.NextDouble());
            return new Node
            {
                Sideways = sideways,
                First = sideways
                    ? Split(random, x, y, width * share, height, cell)
                    : Split(random, x, y, width, height * share, cell),
                Second = sideways
                    ? Split(random, x + (width * share), y, width * (1 - share), height, cell)
                    : Split(random, x, y + (height * share), width, height * (1 - share), cell),
            };
        }

        /// <summary>A soft pattern from 0 to 1, so boxes near each other share a colour and move together.</summary>
        private static double Field(double x, double y, double shift)
        {
            double waves = Math.Sin((x * 5.1) + (y * 2.3) + shift) + Math.Sin((y * 6.2) - (x * 3.4) + (shift * 1.7));
            return Math.Clamp(0.5 + (waves / 4), 0, 1);
        }

        private IEnumerable<PulseBox> Place(Node node, double x, double y, double width, double height)
        {
            if (node.First is null || node.Second is null)
            {
                double position = Math.Clamp(Field(node.Across, node.Down, 2.1 + _drift) + node.Tint, 0, 1);
                return [new PulseBox(x, y, width, height, node.Energy, position, node.Shade)];
            }

            double share = node.First.Weight / node.Weight;
            return node.Sideways
                ? Place(node.First, x, y, width * share, height).Concat(Place(node.Second, x + (width * share), y, width * (1 - share), height))
                : Place(node.First, x, y, width, height * share).Concat(Place(node.Second, x, y + (height * share), width, height * (1 - share)));
        }

        /// <summary>A box, or a rectangle split into two others.</summary>
        private sealed class Node
        {
            public Node? First { get; init; }
            public Node? Second { get; init; }
            public bool Sideways { get; init; }
            public double Left { get; init; }
            public double Top { get; init; }
            public double Right { get; init; }
            public double Bottom { get; init; }
            public double Across { get; init; }
            public double Down { get; init; }

            /// <summary>The room the box started with, and the room it has won or lost its way to.</summary>
            public double Area { get; init; }
            public double Room { get; set; }

            public double Tint { get; init; }
            public double Shade { get; init; }
            public int Neighbours { get; set; }
            public double Energy { get; set; }

            /// <summary>The energy its neighbours pass to it in this step.</summary>
            public double Gain { get; set; }

            public double Weight { get; private set; }

            public double Weigh()
            {
                Weight = First is null || Second is null ? Room * (Quiet + (Swell * Energy)) : First.Weigh() + Second.Weigh();
                return Weight;
            }
        }
    }
}
