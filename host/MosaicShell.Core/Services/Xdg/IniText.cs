namespace MosaicShell.Core.Services.Xdg
{
    /// <summary>
    /// The text of an INI-like file as Linux desktops write them: .desktop files, icon themes, Plasma's and GTK's settings.
    /// </summary>
    public static class IniText
    {
        /// <summary>The values by section name, without its brackets. The first of two equal keys counts.</summary>
        public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Parse(IEnumerable<string> lines)
        {
            Dictionary<string, IReadOnlyDictionary<string, string>> sections = [];
            Dictionary<string, string>? values = null;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    string name = line[1..^1];
                    values = sections.TryGetValue(name, out IReadOnlyDictionary<string, string>? known) ? (Dictionary<string, string>)known : [];
                    sections[name] = values;
                }
                else if (values is not null && !line.StartsWith('#') && line.IndexOf('=') is int split and > 0)
                {
                    _ = values.TryAdd(line[..split].TrimEnd(), line[(split + 1)..].TrimStart());
                }
            }

            return sections;
        }

        /// <summary>One value, or null when the text, the section or the key is missing or the value is empty.</summary>
        public static string? Value(string? text, string section, string key)
        {
            return text is not null
                && Parse(text.Split('\n')).TryGetValue(section, out IReadOnlyDictionary<string, string>? values)
                && values.TryGetValue(key, out string? value)
                && value.Length > 0
                    ? value
                    : null;
        }
    }
}
