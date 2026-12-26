using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Chrono
{
    /// <summary>What Arc's ring goes around.</summary>
    public static class ChronoRings
    {
        public const string Clock = "Clock";

        /// <summary>A short arc over the date, with the hour and the minutes above it.</summary>
        public const string Date = "Date";
    }

    /// <summary>Where Graph writes the time in digits.</summary>
    public static class ChronoDigits
    {
        public const string None = "None";
        public const string Inside = "Inside";
        public const string Below = "Below";
    }

    /// <summary>
    /// A Chrono style: the colours it fills in when it is chosen, which can then be changed, and what its clock can show.
    /// </summary>
    /// <remarks>
    /// The styles follow ModularClocks (https://github.com/Jax-Core/ModularClocks), Copyright (c) 2022 JaxCore, used
    /// under the MIT License. The full notice is in <c>Tiles/Chrono/README.md</c>.
    /// </remarks>
    public sealed record ChronoPreset
    {
        private const string White = "#FFFFFF";

        public required string Id { get; init; }

        /// <summary>The size of the drawing in its own units (<see cref="ChronoLayout.PixelsPerUnit"/>).</summary>
        public required double Width { get; init; }

        public required double Height { get; init; }

        /// <summary>The width its seconds add.</summary>
        public double SecondsWidth { get; init; }

        public string TextColor { get; init; } = White;

        /// <summary>The second colour, or null for a clock of one colour.</summary>
        public string? AccentColor { get; init; }

        public bool HasSeconds { get; init; }
        public bool HasDate { get; init; }

        /// <summary>True for a clock with a part that moves all the time.</summary>
        public bool Moves { get; init; }

        /// <summary>True for a clock that can stand or lie.</summary>
        public bool Turns { get; init; }

        public static IReadOnlyList<ChronoPreset> All { get; } =
        [
            new() { Id = "Square", Width = 360, Height = 430 },
            new() { Id = "Smart", Width = 370, Height = 190, SecondsWidth = 80, HasSeconds = true, HasDate = true },
            new() { Id = "Light", Width = 500, Height = 205, HasDate = true },
            new() { Id = "Text", Width = 700, Height = 90, AccentColor = White },
            new() { Id = "Measure", Width = 100, Height = 400, AccentColor = White, Moves = true, Turns = true },
            new() { Id = "Arc", Width = 420, Height = 400, AccentColor = White, HasDate = true },
            new() { Id = "Graph", Width = 400, Height = 400, AccentColor = "#FF6B4A", HasSeconds = true, Moves = true },
        ];

        /// <summary>The style with that id, or Square for one Chrono does not have.</summary>
        public static ChronoPreset For(string? styleId)
        {
            return All.FirstOrDefault(p => p.Id.Equals(styleId, StringComparison.OrdinalIgnoreCase)) ?? All[0];
        }

        /// <summary>Makes <paramref name="settings"/> look like this style. What the clock shows, its size and its background stay.</summary>
        public void ApplyTo(ChronoSettings settings)
        {
            settings.Style = Id;
            settings.TextColor = TextColor;
            settings.AccentColor = AccentColor ?? White;
            settings.FillColor = ChronoSettings.DefaultFillColor;
        }
    }
}
