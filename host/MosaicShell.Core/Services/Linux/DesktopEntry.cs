using System.Text;
using MosaicShell.Core.Services.Xdg;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>
    /// An app as its .desktop file describes it (freedesktop.org Desktop Entry spec). Kept pure so it is tested on every OS.
    /// </summary>
    public sealed class DesktopEntry
    {
        private readonly bool _hidden;
        private readonly string[]? _onlyShowIn;
        private readonly string[] _notShowIn;

        private DesktopEntry(string name, IReadOnlyList<string> command, Dictionary<string, string> values)
        {
            Name = name;
            Command = command;
            Terminal = IsTrue(values, "Terminal");
            WorkingDirectory = values.GetValueOrDefault("Path") is { Length: > 0 } path ? path : null;
            Icon = values.GetValueOrDefault("Icon") is { Length: > 0 } icon ? icon : null;
            WindowClass = values.GetValueOrDefault("StartupWMClass") is { Length: > 0 } window ? window : null;
            Words = $"{values.GetValueOrDefault("GenericName")} {(values.GetValueOrDefault("Keywords") ?? values.GetValueOrDefault("X-KDE-Keywords"))?.Replace(',', ' ').Replace(';', ' ')}".Trim();
            IsSettingsPage = values.GetValueOrDefault("X-KDE-AliasFor") == "systemsettings" && !IsTrue(values, "Hidden");
            _hidden = IsTrue(values, "NoDisplay") || IsTrue(values, "Hidden");
            _onlyShowIn = values.TryGetValue("OnlyShowIn", out string? only) ? List(only) : null;
            _notShowIn = List(values.GetValueOrDefault("NotShowIn") ?? "");
        }

        public string Name { get; }

        /// <summary>The program and its arguments, with no file to open.</summary>
        public IReadOnlyList<string> Command { get; }

        /// <summary>It is a text program that needs a terminal window.</summary>
        public bool Terminal { get; }

        public string? WorkingDirectory { get; }

        /// <summary>The name of its icon in the icon theme, or the path of a picture.</summary>
        public string? Icon { get; }

        /// <summary>What its windows call themselves.</summary>
        public string? WindowClass { get; }

        /// <summary>What kind of app it is and what else it is looked for by, untranslated.</summary>
        public string Words { get; }

        /// <summary>A page of Plasma's System Settings, which launchers are to list only where they list those.</summary>
        public bool IsSettingsPage { get; }

        /// <summary>Whether a launcher shows it on <paramref name="desktops"/> (the parts of XDG_CURRENT_DESKTOP).</summary>
        public bool IsListedOn(IReadOnlyList<string> desktops)
        {
            return !_hidden
                && (_onlyShowIn is null || _onlyShowIn.Intersect(desktops).Any())
                && !_notShowIn.Intersect(desktops).Any();
        }

        /// <summary>The app in <paramref name="lines"/>, or null when they describe nothing that can be started.</summary>
        /// <param name="lines">The whole file.</param>
        /// <param name="path">The file they came from.</param>
        /// <param name="language">Such as <c>de_AT</c>.</param>
        public static DesktopEntry? Parse(IEnumerable<string> lines, string path, string language)
        {
            Dictionary<string, string> values = IniText.Parse(lines).GetValueOrDefault("Desktop Entry")?.ToDictionary(v => v.Key, v => Unescape(v.Value)) ?? [];

            string? name = values.GetValueOrDefault($"Name[{language}]")
                ?? values.GetValueOrDefault($"Name[{language.Split('_')[0]}]")
                ?? values.GetValueOrDefault("Name");
            return values.GetValueOrDefault("Type") == "Application"
                && !string.IsNullOrWhiteSpace(name)
                && values.TryGetValue("Exec", out string? exec)
                && Split(exec) is { Count: > 0 } words
                    ? new DesktopEntry(name, [.. words.Select(w => FillIn(w, name, path)).OfType<string>()], values)
                    : null;
        }

        private static bool IsTrue(Dictionary<string, string> values, string key)
        {
            return values.GetValueOrDefault(key) == "true";
        }

        private static string[] List(string value)
        {
            return value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        private static string Unescape(string value)
        {
            if (!value.Contains('\\'))
            {
                return value;
            }

            StringBuilder text = new();
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] != '\\' || i + 1 == value.Length)
                {
                    _ = text.Append(value[i]);
                    continue;
                }

                char next = value[++i];
                _ = next switch
                {
                    's' => text.Append(' '),
                    'n' => text.Append('\n'),
                    't' => text.Append('\t'),
                    'r' => text.Append('\r'),
                    '\\' => text.Append('\\'),
                    _ => text.Append('\\').Append(next),
                };
            }

            return text.ToString();
        }

        /// <summary>The words of an Exec line, or null when a quote is left open.</summary>
        private static List<string>? Split(string exec)
        {
            List<string> words = [];
            StringBuilder word = new();
            bool inWord = false;
            bool quoted = false;
            for (int i = 0; i < exec.Length; i++)
            {
                char c = exec[i];
                if (c == '"')
                {
                    quoted = !quoted;
                    inWord = true;
                }
                else if (quoted && c == '\\' && i + 1 < exec.Length)
                {
                    _ = word.Append(exec[++i]);
                }
                else if (!quoted && char.IsWhiteSpace(c))
                {
                    if (inWord)
                    {
                        words.Add(word.ToString());
                        _ = word.Clear();
                        inWord = false;
                    }
                }
                else
                {
                    _ = word.Append(c);
                    inWord = true;
                }
            }

            if (inWord)
            {
                words.Add(word.ToString());
            }

            return quoted ? null : words;
        }

        /// <summary>The word with its field codes filled in; null for a word that only stood for a file to open.</summary>
        private static string? FillIn(string word, string name, string path)
        {
            if (!word.Contains('%'))
            {
                return word;
            }

            StringBuilder text = new();
            for (int i = 0; i < word.Length; i++)
            {
                if (word[i] != '%' || i + 1 == word.Length)
                {
                    _ = text.Append(word[i]);
                    continue;
                }

                _ = word[++i] switch
                {
                    '%' => text.Append('%'),
                    'c' => text.Append(name),
                    'k' => text.Append(path),
                    _ => text,
                };
            }

            return text.Length == 0 ? null : text.ToString();
        }
    }
}
