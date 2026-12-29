using System.Globalization;
using MosaicShell.Core.Services.Xdg;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>
    /// Finds an icon's file by name in the user's icon theme, the themes that one builds on, and the shared "hicolor" theme
    /// (freedesktop.org Icon Theme spec).
    /// </summary>
    /// <param name="iconDirs">The folders that hold themes, the user's own first.</param>
    /// <param name="looseDirs">Folders of icons that belong to no theme.</param>
    /// <param name="theme">The theme's folder name.</param>
    public sealed class LinuxIconTheme(IReadOnlyList<string> iconDirs, IReadOnlyList<string> looseDirs, string theme)
    {
        private const string Shared = "hicolor";

        /// <summary>Smaller pictures are drawn for a panel, often in one colour.</summary>
        private const int SmallestForApps = 32;

        private static readonly string[] Extensions = [".svg", ".svgz", ".png"];

        private readonly Dictionary<string, Theme> _themes = [];

        private sealed record IconFolder(string Path, int Smallest, int Largest);

        private sealed record Theme(IReadOnlyList<IconFolder> Folders, IReadOnlyList<string> Parents);

        /// <summary>The theme the desktop uses, from its settings files.</summary>
        /// <param name="plasma">Whether Plasma is running: its own settings then count before GTK's.</param>
        /// <param name="read">The text of a file under the user's settings folder, or null.</param>
        public static string ThemeName(bool plasma, Func<string, string?> read)
        {
            string? own = plasma
                ? IniText.Value(read("kdeglobals"), "Icons", "Theme") ?? IniText.Value(read("kdedefaults/kdeglobals"), "Icons", "Theme")
                : null;
            return own
                ?? IniText.Value(read("gtk-4.0/settings.ini"), "Settings", "gtk-icon-theme-name")
                ?? IniText.Value(read("gtk-3.0/settings.ini"), "Settings", "gtk-icon-theme-name")
                ?? (plasma ? "breeze" : "Adwaita");
        }

        /// <summary>The file of the icon that suits <paramref name="pixels"/> best, or null when no theme has it.</summary>
        public string? Find(string name, int pixels)
        {
            if (name.StartsWith('/'))
            {
                return File.Exists(name) ? name : null;
            }

            // Some apps name a file where the spec wants a name.
            string icon = Extensions.FirstOrDefault(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase)) is { } extension ? name[..^extension.Length] : name;
            if (icon.Length == 0 || icon.Contains('/'))
            {
                return null;
            }

            string? small = null;
            foreach (string id in Chain())
            {
                (string? path, int largest) = Best(id, icon, pixels);
                if (path is not null && largest >= SmallestForApps)
                {
                    return path;
                }

                small ??= path;
            }

            return looseDirs.SelectMany(dir => Extensions.Select(e => Path.Combine(dir, icon + e))).FirstOrDefault(File.Exists) ?? small;
        }

        /// <summary>The themes in the order they are searched, each once.</summary>
        private List<string> Chain()
        {
            List<string> chain = [];
            void Add(string id)
            {
                if (id != Shared && !chain.Contains(id))
                {
                    chain.Add(id);
                    foreach (string parent in Read(id).Parents)
                    {
                        Add(parent);
                    }
                }
            }

            Add(theme);
            return [.. chain, Shared];
        }

        private (string? Path, int Largest) Best(string id, string icon, int pixels)
        {
            return (from folder in Read(id).Folders
                    from dir in iconDirs
                    from extension in Extensions
                    let path = Path.Combine(dir, id, folder.Path, icon + extension)
                    where File.Exists(path)
                    orderby Misfit(folder, extension == ".png", pixels)
                    select ((string?)path, folder.Largest)).FirstOrDefault();
        }

        /// <summary>How far off a folder's size is. Enlarging a picture blurs it, enlarging a drawing does not.</summary>
        private static double Misfit(IconFolder folder, bool picture, int pixels)
        {
            return pixels > folder.Largest ? (pixels - folder.Largest) * (picture ? 4 : 0.5) : Math.Max(0, folder.Smallest - pixels);
        }

        private Theme Read(string id)
        {
            if (!_themes.TryGetValue(id, out Theme? known))
            {
                known = id.Contains('/') ? new Theme([], []) : Load(id);
                _themes[id] = known;
            }

            return known;
        }

        private Theme Load(string id)
        {
            if (iconDirs.Select(dir => Path.Combine(dir, id, "index.theme")).FirstOrDefault(File.Exists) is not { } index)
            {
                return new Theme([], []);
            }

            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> sections = IniText.Parse(File.ReadLines(index));
            string[] Listed(string key)
            {
                return sections.GetValueOrDefault("Icon Theme")?.GetValueOrDefault(key)?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
            }

            return new Theme(
                [.. Listed("Directories").Concat(Listed("ScaledDirectories")).Where(sections.ContainsKey).Select(path => Folder(path, sections[path]))],
                Listed("Inherits"));
        }

        private static IconFolder Folder(string path, IReadOnlyDictionary<string, string> values)
        {
            int Number(string key, int otherwise)
            {
                return int.TryParse(values.GetValueOrDefault(key), CultureInfo.InvariantCulture, out int number) ? number : otherwise;
            }

            int size = Number("Size", 0);
            int scale = Number("Scale", 1);
            bool scalable = values.GetValueOrDefault("Type") == "Scalable";
            return new IconFolder(path, (scalable ? Number("MinSize", size) : size) * scale, (scalable ? Number("MaxSize", size) : size) * scale);
        }
    }
}
