namespace MosaicShell.Core.Modules.Inlay
{
    /// <summary>What running an action led to.</summary>
    /// <param name="Closes">The palette's work is done.</param>
    /// <param name="Say">What to tell the user, or null when what happened shows by itself.</param>
    /// <param name="Failed">It did not work, and <paramref name="Say"/> says so.</param>
    public sealed record PaletteResult(bool Closes, string? Say = null, bool Failed = false)
    {
        public static readonly PaletteResult Closed = new(true);
        public static readonly PaletteResult Stays = new(false);

        public static PaletteResult Of(bool worked, string name)
        {
            return worked ? Closed : new PaletteResult(false, $"{name} could not be opened", Failed: true);
        }
    }

    /// <summary>Something to do with a result. The first of a result's actions is what Enter does.</summary>
    public sealed record PaletteAction(string Name, Func<PaletteResult> Run)
    {
        /// <summary>Runs it from the list, for example <c>Ctrl+P</c>; empty for none.</summary>
        public string Shortcut { get; init; } = "";

        /// <summary>What to ask before it runs, or null to run it at once.</summary>
        public string? Question { get; init; }
    }

    /// <summary>A level that a result shows and changes in place.</summary>
    public enum PaletteLevel
    {
        None,
        Volume,
        Brightness,
    }

    /// <summary>One line of the palette.</summary>
    /// <param name="Key">The same each time, so that use can be counted.</param>
    /// <param name="Title">What it is called.</param>
    /// <param name="Kind">What it is, at the end of its line.</param>
    /// <param name="Actions">What can be done with it.</param>
    public sealed record PaletteItem(string Key, string Title, string Kind, IReadOnlyList<PaletteAction> Actions)
    {
        public string Detail { get; init; } = "";

        /// <summary>More words it is found by.</summary>
        public string Words { get; init; } = "";

        /// <summary>What <see cref="Services.IAppIcons"/> finds its icon by, and the program name it is found by; null for a symbol.</summary>
        public string? Target { get; init; }

        /// <summary>One of <see cref="PaletteSymbols"/>, when there is no <see cref="Target"/>.</summary>
        public string Symbol { get; init; } = "";

        public PaletteLevel Level { get; init; }

        /// <summary>The answer to a sum, shown large.</summary>
        public string? Answer { get; init; }

        /// <summary>Its place whatever is typed: below 0 is before every match, above is after them. Null to rank it.</summary>
        public int? Fixed { get; init; }

        /// <summary>Whether use of it is counted. Not for what was typed.</summary>
        public bool IsCounted { get; init; } = true;
    }

    /// <summary>The symbols a result can have in place of an app's icon.</summary>
    public static class PaletteSymbols
    {
        public const string Volume = "Volume";
        public const string Muted = "Muted";
        public const string Brightness = "Brightness";
        public const string PlayPause = "PlayPause";
        public const string Next = "Next";
        public const string Previous = "Previous";
        public const string Web = "Web";
        public const string Command = "Command";
        public const string Folder = "Folder";
        public const string Lock = "Lock";
        public const string Sleep = "Sleep";
        public const string LogOut = "LogOut";
        public const string Restart = "Restart";
        public const string ShutDown = "ShutDown";
        public const string Bin = "Bin";
        public const string Hub = "Hub";
        public const string Back = "Back";
    }

    /// <summary>One kind of thing the palette finds.</summary>
    public interface IPaletteSource
    {
        /// <summary>Typed first, it leaves only this source; null for one without.</summary>
        char? Prefix { get; }

        /// <param name="typed">Without the prefix.</param>
        /// <param name="alone">Whether the prefix was typed.</param>
        IEnumerable<PaletteItem> Items(string typed, bool alone);
    }

    /// <summary>What the palette's actions do outside it.</summary>
    public interface IPaletteHost
    {
        /// <summary>Starts it, or shows its window when <paramref name="orShow"/> and it is an app that has one.</summary>
        bool Launch(string target, bool orShow = false);

        /// <summary>Whether open windows can be shown here.</summary>
        bool ShowsWindows { get; }

        /// <summary>Runs a line in a terminal.</summary>
        bool RunInTerminal(string line);
        void Copy(string text);

        /// <summary>Opens a tile, or closes it when it is open.</summary>
        void ToggleTile(string moduleId);

        /// <summary>Opens a module's page in the Hub.</summary>
        void OpenPage(string moduleId);
    }
}
