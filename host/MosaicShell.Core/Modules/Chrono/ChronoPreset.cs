using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Chrono
{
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

        /// <summary>The width its date adds.</summary>
        public double DateWidth { get; init; }

        public string TextColor { get; init; } = White;

        /// <summary>The second colour, or null for a clock of one colour.</summary>
        public string? AccentColor { get; init; }

        public bool HasSeconds { get; init; }
        public bool HasDate { get; init; }

        /// <summary>False for a style that has a date but starts without it.</summary>
        public bool StartsWithDate { get; init; } = true;

        /// <summary>True for a clock with a part that moves all the time.</summary>
        public bool Moves { get; init; }

        /// <summary>True for a clock that can stand or lie.</summary>
        public bool Turns { get; init; }

        public static IReadOnlyList<ChronoPreset> All { get; } =
        [
            new() { Id = "Square", Width = 360, Height = 430 },
            new() { Id = "Arc", Width = 440, Height = 460, AccentColor = White, HasDate = true },
            new() { Id = "16", Width = 400, Height = 190, SecondsWidth = 200, HasSeconds = true, HasDate = true },
            new() { Id = "Smart", Width = 290, Height = 150, SecondsWidth = 60, HasSeconds = true, HasDate = true },
            new() { Id = "Text", Width = 700, Height = 90, AccentColor = White },
            new() { Id = "Light", Width = 500, Height = 205, HasDate = true },
            new() { Id = "Graph", Width = 340, Height = 330, SecondsWidth = 160, AccentColor = White, HasSeconds = true, Moves = true },
            new() { Id = "Measure", Width = 100, Height = 400, AccentColor = "#101010", Moves = true, Turns = true },
            new()
            {
                Id = "Tech", Width = 340, Height = 292, DateWidth = 270, TextColor = "#FFE637", AccentColor = "#C8362E",
                HasDate = true, StartsWithDate = false, Moves = true,
            },
            new() { Id = "CircTech", Width = 470, Height = 470, TextColor = "#1DC8E0", AccentColor = "#8BB2E7", Moves = true },
        ];

        /// <summary>The style with that id, or Square for one Chrono does not have.</summary>
        public static ChronoPreset For(string? styleId)
        {
            return All.FirstOrDefault(p => p.Id.Equals(styleId, StringComparison.OrdinalIgnoreCase)) ?? All[0];
        }

        /// <summary>Makes <paramref name="settings"/> look like this style. The time format, size and background stay.</summary>
        public void ApplyTo(ChronoSettings settings)
        {
            settings.Style = Id;
            settings.TextColor = TextColor;
            settings.AccentColor = AccentColor ?? White;
            settings.ShowDate = StartsWithDate;
        }
    }
}
