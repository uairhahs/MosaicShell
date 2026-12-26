using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Pulse
{
    /// <summary>
    /// A Pulse style: the settings it fills in when it is chosen, which can then be changed one by one, and the details
    /// that always come from the style.
    /// </summary>
    /// <remarks>
    /// The values follow the presets of ModularVisualizer (https://github.com/Jax-Core/ModularVisualizer), Copyright (c)
    /// 2022 JaxCore, used under the MIT License. The full notice is in <c>Tiles/Pulse/README.md</c>.
    /// </remarks>
    public sealed record PulsePreset
    {
        public required string Id { get; init; }
        public string Shape { get; init; } = PulseShapes.Bar;

        /// <summary>
        /// False for a style whose bars light up in place: a wave drawn from it would be a flat line.
        /// </summary>
        public bool GrowsWithSound { get; init; } = true;

        public string Palette { get; init; } = PulsePalettes.White;
        public bool Fade { get; init; }
        public int Bands { get; init; } = 50;
        public int Height { get; init; } = 400;
        public int BarWidth { get; init; } = 10;
        public int Gap { get; init; } = 5;
        public int Rounding { get; init; }
        public string Mirror { get; init; } = PulseMirrors.None;
        public int Radius { get; init; } = 100;
        public int FallMs { get; init; } = 100;
        public int Smoothing { get; init; } = 2;

        /// <summary>How far a bar moves away from its base line at full level.</summary>
        public double Lift { get; init; }

        /// <summary>The length of a bar at level 0.</summary>
        public double Shortest { get; init; } = 1;

        /// <summary>How far the bars are turned, in degrees clockwise.</summary>
        public double Tilt { get; init; }

        /// <summary>Where a circle starts, in degrees clockwise from the left, and how much of it is drawn.</summary>
        public double StartAngle { get; init; }

        public double Sweep { get; init; } = 360;

        public bool RoundCaps { get; init; }

        public static IReadOnlyList<PulsePreset> All { get; } =
        [
            new() { Id = "Regular" },
            new() { Id = "Subtle", Fade = true, Height = 600, BarWidth = 20, Rounding = 5 },
            new() { Id = "Layered", Palette = PulsePalettes.Ember, BarWidth = 30, Rounding = 5 },
            new()
            {
                Id = "Gradient", Palette = PulsePalettes.Ice, Bands = 30, Height = 300, Rounding = 4,
                Mirror = PulseMirrors.Reflection, Lift = 40, Shortest = 10,
            },
            new()
            {
                Id = "Boxes", Palette = PulsePalettes.Accent, Fade = true, Bands = 15, Height = 0, BarWidth = 20, Gap = 0,
                Rounding = 2, Mirror = PulseMirrors.Both, Lift = 20, Shortest = 20, Tilt = 45, GrowsWithSound = false,
            },
            new()
            {
                Id = "Tech", Fade = true, Bands = 10, Height = 0, BarWidth = 50, Mirror = PulseMirrors.Vertical,
                Shortest = 10, FallMs = 0, Smoothing = 1, GrowsWithSound = false,
            },
            new() { Id = "Circ", Shape = PulseShapes.Round, Fade = true, Bands = 60, Height = 100, Radius = 250, Shortest = 10, RoundCaps = true },
            new() { Id = "Chroma", Shape = PulseShapes.Round, Palette = PulsePalettes.Rainbow, Bands = 60, Height = 100, BarWidth = 5, Radius = 60 },
            new()
            {
                Id = "Smooth", Shape = PulseShapes.Round, Palette = PulsePalettes.Flame, Fade = true, Bands = 240, Height = 200, Radius = 60,
                FallMs = 50, Smoothing = 10, Lift = 50, Shortest = 2, StartAngle = 315, Sweep = 270, RoundCaps = true,
            },
            new() { Id = "Screen", Shape = PulseShapes.Wave, Palette = PulsePalettes.Red, Bands = 20, Height = 300, Shortest = 4 },
        ];

        /// <summary>The style with that id, or Regular for one Pulse does not have.</summary>
        public static PulsePreset For(string? styleId)
        {
            return All.FirstOrDefault(p => p.Id.Equals(styleId, StringComparison.OrdinalIgnoreCase)) ?? All[0];
        }

        /// <summary>Whether the style can be drawn as <paramref name="shape"/>.</summary>
        public bool CanBe(string shape)
        {
            return GrowsWithSound || shape != PulseShapes.Wave;
        }

        /// <summary>Makes <paramref name="settings"/> look like this style. What is about sound level or behaviour stays.</summary>
        public void ApplyTo(PulseSettings settings)
        {
            settings.Style = Id;
            settings.VisualizerType = Shape;
            settings.Palette = Palette;
            settings.FadeWithLoudness = Fade;
            settings.Bands = Bands;
            settings.Height = Height;
            settings.BarWidth = BarWidth;
            settings.Gap = Gap;
            settings.Rounding = Rounding;
            settings.Mirror = Mirror;
            settings.Radius = Radius;
            settings.FallMs = FallMs;
            settings.Smoothing = Smoothing;
        }
    }

    /// <summary>What Pulse draws, as saved in <see cref="PulseSettings.VisualizerType"/>.</summary>
    public static class PulseShapes
    {
        public const string Bar = "Bar";
        public const string Round = "Round";
        public const string Wave = "Wave";
    }

    /// <summary>How the bars are repeated, as saved in <see cref="PulseSettings.Mirror"/>.</summary>
    public static class PulseMirrors
    {
        public const string None = "None";
        public const string Horizontal = "Horizontal";
        public const string Vertical = "Vertical";
        public const string Both = "Both";
        public const string Reflection = "Reflection";
    }

    /// <summary>Pulse's colours, blended from the first bar to the last.</summary>
    public static class PulsePalettes
    {
        public const string Accent = "Accent";
        public const string White = "White";
        public const string Ice = "Ice";
        public const string Ember = "Ember";
        public const string Flame = "Flame";
        public const string Red = "Red";
        public const string Rainbow = "Rainbow";

        /// <summary>From <see cref="PulseSettings.FirstColor"/> to <see cref="PulseSettings.LastColor"/>.</summary>
        public const string Custom = "Custom";

        private static readonly Dictionary<string, (byte R, byte G, byte B)[]> Stops = new(StringComparer.OrdinalIgnoreCase)
        {
            [White] = [(237, 237, 237)],
            [Ice] = [(234, 234, 234), (108, 230, 255)],
            [Ember] = [(253, 126, 74), (83, 0, 49)],
            [Flame] = [(244, 38, 77), (247, 158, 20), (244, 38, 77)],
            [Red] = [(255, 18, 22)],
            [Rainbow] = [(255, 0, 0), (255, 106, 0), (255, 221, 0), (60, 255, 0), (0, 132, 255), (195, 0, 255), (255, 0, 0)],
        };

        /// <summary>
        /// The colour at <paramref name="position"/>, from 0 (first bar) to 1 (last). <paramref name="accent"/> is the
        /// system accent, used for <see cref="Accent"/>, for a palette Pulse does not have and for a custom colour that
        /// does not parse.
        /// </summary>
        public static (byte R, byte G, byte B) At(PulseSettings settings, double position, (byte R, byte G, byte B) accent)
        {
            (byte R, byte G, byte B)[]? stops = settings.Palette == Custom
                ? [Parse(settings.FirstColor) ?? accent, Parse(settings.LastColor) ?? accent]
                : Stops.GetValueOrDefault(settings.Palette);
            if (stops is null)
            {
                return accent;
            }

            double at = Math.Clamp(position, 0, 1) * (stops.Length - 1);
            int from = (int)at;
            (byte r1, byte g1, byte b1) = stops[from];
            (byte r2, byte g2, byte b2) = stops[Math.Min(from + 1, stops.Length - 1)];
            byte Mix(byte x, byte y)
            {
                return (byte)Math.Round(x + ((y - x) * (at - from)));
            }

            return (Mix(r1, r2), Mix(g1, g2), Mix(b1, b2));
        }

        private static (byte R, byte G, byte B)? Parse(string color)
        {
            return TesseraAccentColor.TryParse(color, out byte r, out byte g, out byte b) ? (r, g, b) : null;
        }
    }
}
