using System.Globalization;
using MosaicShell.Core.Runtime;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;

namespace MosaicShell.Core.Modules.Inlay
{
    /// <summary>The installed apps, or the system's settings pages.</summary>
    public sealed class AppSource(IReadOnlyList<LaunchTarget> catalog, IPaletteHost host, bool settingsPages) : IPaletteSource
    {
        private const string PageMark = "Settings - ";

        public char? Prefix => settingsPages ? '$' : null;

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            Shelf shelf = Shelf.Read();
            return catalog.Where(t => LaunchTargetCatalog.IsSettings(t) == settingsPages).Select(app => Item(app, shelf));
        }

        /// <summary>The pinned apps in their own order, those that are still there or are a path.</summary>
        public static IReadOnlyList<PaletteItem> Pinned(IReadOnlyList<string> pins, IReadOnlyList<LaunchTarget> catalog, IPaletteHost host)
        {
            AppSource source = new(catalog, host, settingsPages: false);
            Shelf shelf = Shelf.Read();
            return [.. pins
                .Select(pin => LaunchTargetCatalog.TryResolveLabel(pin, catalog, out string target, out string name)
                    && (catalog.Any(t => t.Target == target) || Addresses.IsOne(target))
                        ? source.Item(new LaunchTarget(name, target, ""), shelf)
                        : null)
                .OfType<PaletteItem>()
                .DistinctBy(item => item.Key)];
        }

        private PaletteItem Item(LaunchTarget app, Shelf shelf)
        {
            string name = settingsPages && app.DisplayName.StartsWith(PageMark, StringComparison.Ordinal) ? app.DisplayName[PageMark.Length..] : app.DisplayName;
            return new PaletteItem("open:" + app.Target, name, settingsPages ? "Settings" : "App", [new("Open", () => PaletteResult.Of(host.Launch(app.Target, orShow: !settingsPages), name)), .. Again(app, name), .. Keep(app, name, shelf)])
            {
                Words = settingsPages ? app.Words + " settings" : app.Words,
                Target = app.Target,
            };
        }

        /// <summary>Where apps can be kept, read once for a whole list of them.</summary>
        private sealed record Shelf(HashSet<string> Pins, bool HasChord)
        {
            public static Shelf Read()
            {
                InlaySettings inlay = ModuleSettingsStore.Load(ModuleIds.Inlay, () => new InlaySettings());
                return new Shelf(new HashSet<string>(inlay.Pins, StringComparer.OrdinalIgnoreCase), ModuleCatalog.IsInstalled(ModuleIds.Chord));
            }
        }

        /// <summary>Another window of an app, whose open one is shown otherwise.</summary>
        private IEnumerable<PaletteAction> Again(LaunchTarget app, string name)
        {
            return settingsPages || !host.ShowsWindows
                ? []
                : [new PaletteAction("Open another window", () => PaletteResult.Of(host.Launch(app.Target), name)) { Shortcut = "Ctrl+N" }];
        }

        private static IEnumerable<PaletteAction> Keep(LaunchTarget app, string name, Shelf shelf)
        {
            bool pinned = shelf.Pins.Contains(app.Target);
            yield return new PaletteAction(pinned ? "Unpin" : "Pin", () =>
            {
                InlaySettings now = ModuleSettingsStore.Load(ModuleIds.Inlay, () => new InlaySettings());
                _ = now.Pins.RemoveAll(p => p.Equals(app.Target, StringComparison.OrdinalIgnoreCase));
                if (!pinned)
                {
                    now.Pins.Add(app.Target);
                }

                ModuleSettingsStore.Save(ModuleIds.Inlay, now);
                return new PaletteResult(false, pinned ? $"{name} is no longer pinned" : $"{name} is pinned");
            })
            { Shortcut = "Ctrl+P" };

            if (shelf.HasChord)
            {
                yield return new PaletteAction("Add to Chord", () =>
                {
                    ChordSettings chord = ModuleSettingsStore.Load(ModuleIds.Chord, () => new ChordSettings());
                    if (chord.Actions.Any(a => a.Target.Equals(app.Target, StringComparison.OrdinalIgnoreCase)))
                    {
                        return new PaletteResult(false, $"{name} is already in Chord");
                    }

                    chord.Actions.Add(new ChordAction { Name = name, Target = app.Target });
                    ModuleSettingsStore.Save(ModuleIds.Chord, chord);
                    return new PaletteResult(false, $"{name} is in Chord now");
                })
                { Shortcut = "Ctrl+D" };
            }
        }
    }

    /// <summary>MosaicShell's own tiles and their pages in the Hub.</summary>
    public sealed class TileSource(IPaletteHost host, Func<string, bool> isInstalled) : IPaletteSource
    {
        private const string Kind = "MosaicShell";

        public char? Prefix => null;

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            foreach (ModuleInfo module in ModuleCatalog.All.Where(m => isInstalled(m.Id)))
            {
                PaletteAction page = new("Settings in the Hub", () =>
                {
                    host.OpenPage(module.Id);
                    return PaletteResult.Closed;
                })
                { Shortcut = "Ctrl+H" };
                // Tessera's pop-ups come by themselves, and Inlay is what is open.
                bool opens = module.Id is not (ModuleIds.Tessera or ModuleIds.Inlay);
                PaletteAction show = new(module.Kind == ModuleKind.Widget ? "Show or hide" : "Open", () =>
                {
                    host.ToggleTile(module.Id);
                    return PaletteResult.Closed;
                });
                yield return new PaletteItem("tile:" + module.Id, module.DisplayName, Kind, opens ? [show, page] : [page])
                {
                    Detail = module.Description.TrimEnd('.'),
                    Words = "MosaicShell " + module.Description,
                    Symbol = PaletteSymbols.Hub,
                };
            }
        }
    }

    /// <summary>Volume, brightness and the player, which work without leaving the list.</summary>
    public sealed class ControlSource(HostServices services) : IPaletteSource
    {
        public char? Prefix => null;

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            bool muted = services.Audio.IsMuted;
            yield return new PaletteItem("level:volume", "Volume", "", [Stay(muted ? "Unmute" : "Mute", () => services.Audio.IsMuted = !services.Audio.IsMuted)])
            {
                Words = "sound audio mute unmute loud quiet",
                Symbol = muted ? PaletteSymbols.Muted : PaletteSymbols.Volume,
                Level = PaletteLevel.Volume,
            };
            if (services.Brightness.IsSupported)
            {
                yield return new PaletteItem("level:brightness", "Brightness", "", [Stay("Full brightness", () => services.Brightness.Brightness = 1)])
                {
                    Words = "screen light dim display",
                    Symbol = PaletteSymbols.Brightness,
                    Level = PaletteLevel.Brightness,
                };
            }

            if (services.Media.Current is { Title.Length: > 0 } playing)
            {
                yield return Media("play", playing.IsPlaying ? "Pause" : "Play", "music play pause media", PaletteSymbols.PlayPause, playing.Title, services.Media.PlayPauseAsync);
                yield return Media("next", "Next track", "music skip song media", PaletteSymbols.Next, "", services.Media.NextAsync);
                yield return Media("previous", "Previous track", "music back song media", PaletteSymbols.Previous, "", services.Media.PreviousAsync);
            }
        }

        private static PaletteItem Media(string key, string name, string words, string symbol, string detail, Func<Task> run)
        {
            return new PaletteItem("media:" + key, name, "Music", [Stay(name, () => _ = run())]) { Words = words, Symbol = symbol, Detail = detail };
        }

        private static PaletteAction Stay(string name, Action run)
        {
            return new PaletteAction(name, () =>
            {
                run();
                return PaletteResult.Stays;
            });
        }
    }

    /// <summary>Locking, restarting and the like. What could lose work asks first.</summary>
    public sealed class SystemSource(ISystemCommands system) : IPaletteSource
    {
        private static readonly (SystemCommand Command, string Name, string Words, string? Question)[] All =
        [
            (SystemCommand.Lock, "Lock", "screen", null),
            (SystemCommand.Sleep, "Sleep", "suspend standby", null),
            (SystemCommand.LogOut, "Log out", "sign out leave", "Log out now? Save your work first."),
            (SystemCommand.Restart, "Restart", "reboot", "Restart the computer now? Save your work first."),
            (SystemCommand.ShutDown, "Shut down", "power off turn off", "Shut the computer down now? Save your work first."),
            (SystemCommand.EmptyBin, "Empty the bin", "trash recycle delete", "Empty the bin? What is in it is gone for good."),
        ];

        public char? Prefix => null;

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            return All.Where(c => system.Offers(c.Command)).Select(c =>
                new PaletteItem("system:" + c.Command, c.Name, "System", [new(c.Name, () =>
                    system.Run(c.Command) ? PaletteResult.Closed : new PaletteResult(false, $"{c.Name} did not work", Failed: true)) { Question = c.Question }])
                {
                    Words = c.Words,
                    Symbol = c.Command switch
                    {
                        SystemCommand.Lock => PaletteSymbols.Lock,
                        SystemCommand.Sleep => PaletteSymbols.Sleep,
                        SystemCommand.LogOut => PaletteSymbols.LogOut,
                        SystemCommand.Restart => PaletteSymbols.Restart,
                        SystemCommand.ShutDown => PaletteSymbols.ShutDown,
                        _ => PaletteSymbols.Bin,
                    },
                });
        }
    }

    /// <summary>The answer to a sum.</summary>
    public sealed class SumSource(IPaletteHost host, CultureInfo culture) : IPaletteSource
    {
        public char? Prefix => '=';

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            if (Sums.Solve(typed, culture, asked: alone) is { } answer)
            {
                yield return new PaletteItem("sum", typed, "", [new("Copy", () =>
                {
                    host.Copy(answer);
                    return new PaletteResult(true, "Copied");
                })])
                {
                    Answer = answer,
                    Fixed = -2,
                    IsCounted = false,
                };
            }
        }
    }

    /// <summary>A command line, run in a terminal. Only with its prefix.</summary>
    public sealed class CommandSource(IPaletteHost host) : IPaletteSource
    {
        public char? Prefix => '>';

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            if (alone && typed.Length > 0)
            {
                yield return new PaletteItem("run", typed, "Run in a terminal", [new("Run", () => PaletteResult.Of(host.RunInTerminal(typed), "A terminal"))])
                {
                    Symbol = PaletteSymbols.Command,
                    Fixed = 0,
                    IsCounted = false,
                };
            }
        }
    }

    /// <summary>What was typed, as a path or an address to open, or as something to look for on the web.</summary>
    public sealed class TypedSource(IPaletteHost host, string engine) : IPaletteSource
    {
        public char? Prefix => '?';

        public IEnumerable<PaletteItem> Items(string typed, bool alone)
        {
            if (typed.Length == 0)
            {
                yield break;
            }

            if (!alone && Addresses.IsOne(typed))
            {
                yield return new PaletteItem("typed", typed, "Open", [new("Open", () => PaletteResult.Of(host.Launch(typed), typed))])
                {
                    Symbol = Addresses.IsWeb(typed) ? PaletteSymbols.Web : PaletteSymbols.Folder,
                    Fixed = -1,
                    IsCounted = false,
                };
            }

            yield return new PaletteItem("web", $"Search the web for \u201c{typed}\u201d", "Web", [new("Search", () => PaletteResult.Of(host.Launch(WebSearch.Address(engine, typed)), "Your browser"))])
            {
                Symbol = PaletteSymbols.Web,
                Fixed = int.MaxValue,
                IsCounted = false,
            };
        }
    }

    /// <summary>Where a web search goes. Nothing is sent until the user chooses to search.</summary>
    public static class WebSearch
    {
        public const string DuckDuckGo = "DuckDuckGo";

        private static readonly Dictionary<string, string> Engines = new()
        {
            [DuckDuckGo] = "https://duckduckgo.com/?q=",
            ["Google"] = "https://www.google.com/search?q=",
            ["Bing"] = "https://www.bing.com/search?q=",
            ["Brave"] = "https://search.brave.com/search?q=",
            ["Startpage"] = "https://www.startpage.com/sp/search?query=",
        };

        public static IReadOnlyCollection<string> Names => Engines.Keys;

        public static string Address(string engine, string words)
        {
            return Engines.GetValueOrDefault(engine, Engines[DuckDuckGo]) + Uri.EscapeDataString(words);
        }
    }

    /// <summary>What can be opened as it was typed.</summary>
    public static class Addresses
    {
        public static bool IsOne(string? typed)
        {
            string text = typed?.Trim() ?? "";
            return text.StartsWith('/')
                || text.StartsWith(@"\\", StringComparison.Ordinal)
                || (!text.Contains(' ') && Uri.TryCreate(text, UriKind.Absolute, out _))
                || (text.Length > 2 && char.IsAsciiLetter(text[0]) && text[1] == ':' && text[2] is '\\' or '/');
        }

        public static bool IsWeb(string typed)
        {
            return typed.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        }
    }
}
