using System.IO.Compression;
using MosaicShell.Core.Services.Xdg;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>App icons from the installed .desktop files and the icon theme.</summary>
    /// <param name="apps">Every installed app, with its id.</param>
    /// <param name="findIcon">The file of an icon by its name and size.</param>
    public sealed class LinuxAppIcons(Func<IReadOnlyList<(string Id, DesktopEntry Entry)>> apps, Func<string, int, string?> findIcon) : IAppIcons
    {
        private const string DesktopFile = ".desktop";
        private const int LargestFile = 4 << 20;

        /// <summary>One launcher asks for many icons in a row; an app installed since then shows up with the next one.</summary>
        private static readonly TimeSpan KeepApps = TimeSpan.FromSeconds(10);

        private readonly Lock _gate = new();
        private IReadOnlyList<(string Id, DesktopEntry Entry)> _apps = [];
        private long? _readAt;

        public static LinuxAppIcons ForCurrentUser()
        {
            LinuxDesktopEntries entries = LinuxDesktopEntries.ForCurrentUser();
            string home = XdgBaseDirectories.CurrentHome();
            string[] data = [XdgBaseDirectories.CurrentDataHome(), .. LinuxDesktopEntries.DataDirs(Environment.GetEnvironmentVariable("XDG_DATA_DIRS"))];
            Lazy<LinuxIconTheme> theme = new(() => new LinuxIconTheme(
                [Path.Combine(home, ".icons"), .. data.Select(d => Path.Combine(d, "icons"))],
                [.. data.Select(d => Path.Combine(d, "pixmaps"))],
                LinuxIconTheme.ThemeName(XdgCurrentDesktop.IsPlasma(XdgCurrentDesktop.Current), ReadSetting)));

            // The theme is read when the first icon is asked for, not here.
            string? InTheme(string name, int pixels)
            {
                return theme.Value.Find(name, pixels);
            }

            return new LinuxAppIcons(() => entries.All(""), InTheme);
        }

        public AppIconImage? Find(string source, int pixels)
        {
            try
            {
                lock (_gate)
                {
                    return Names(source).Select(name => findIcon(name, pixels)).OfType<string>().Select(Read).OfType<AppIconImage>().FirstOrDefault();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return null;
            }
        }

        /// <summary>The names its icon may go by, the likeliest first.</summary>
        private IEnumerable<string> Names(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return [];
            }

            if (Directory.Exists(source))
            {
                return ["folder", "inode-directory"];
            }

            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return ["internet-web-browser", "web-browser"];
            }

            string program = Path.GetFileName(source);
            // Chromium's kin run as "vivaldi-bin", started by "vivaldi-stable".
            string plain = program.EndsWith("-bin", StringComparison.Ordinal) ? program[..^4] : program;
            string[] own = IconOf(program) is { } icon ? [icon] : IconOf(plain) is { } other ? [other] : [];
            return source.EndsWith(DesktopFile, StringComparison.Ordinal) ? own : [.. own, program, plain];
        }

        private string? IconOf(string app)
        {
            Func<(string Id, DesktopEntry Entry), bool>[] ways =
            [
                a => a.Id == app || a.Id == app + DesktopFile,
                // With more to its command it is something else in the same program, such as a web app in a browser.
                a => a.Entry.Command.Count == 1 && Same(Path.GetFileName(a.Entry.Command[0]), app),
                a => Same(a.Entry.WindowClass, app),
                a => Same(a.Entry.Name, app),
            ];
            IReadOnlyList<(string Id, DesktopEntry Entry)> installed = Installed();
            return ways.Select(fits => installed.FirstOrDefault(a => a.Entry.Icon is not null && fits(a)).Entry?.Icon).FirstOrDefault(icon => icon is not null);
        }

        private static bool Same(string? a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private IReadOnlyList<(string Id, DesktopEntry Entry)> Installed()
        {
            if (_readAt is not { } at || TimeSpan.FromMilliseconds(Environment.TickCount64 - at) > KeepApps)
            {
                _apps = apps();
                _readAt = Environment.TickCount64;
            }

            return _apps;
        }

        private static AppIconImage? Read(string path)
        {
            if (new FileInfo(path).Length > LargestFile)
            {
                return null;
            }

            byte[] data = File.ReadAllBytes(path);
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".svg":
                    return new AppIconImage(AppIconFormat.Svg, data);
                case ".svgz":
                    using (GZipStream packed = new(new MemoryStream(data), CompressionMode.Decompress))
                    using (MemoryStream drawing = new())
                    {
                        packed.CopyTo(drawing);
                        return new AppIconImage(AppIconFormat.Svg, drawing.ToArray());
                    }

                default:
                    return new AppIconImage(AppIconFormat.Picture, data);
            }
        }

        private static string? ReadSetting(string file)
        {
            string path = Path.Combine(XdgBaseDirectories.CurrentConfigHome(), file);
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
