using System.IO.Compression;
using System.Text;
using FluentAssertions;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.Linux;

namespace MosaicShell.Core.Tests.Linux
{
    /// <summary>Finding an app's icon: from its name to its .desktop file, and from there to a file in the icon theme.</summary>
    public sealed class LinuxAppIconsTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mosaic-icons-" + Guid.NewGuid().ToString("N"));

        public LinuxAppIconsTests()
        {
            _ = Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            Directory.Delete(_root, recursive: true);
        }

        private string Write(string path, string text = "x")
        {
            string file = Path.Combine(_root, path);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
            return file;
        }

        private void AddTheme(string name, string inherits, params string[] folders)
        {
            StringBuilder index = new($"[Icon Theme]\nName={name}\nInherits={inherits}\nDirectories={string.Join(',', folders.Select(f => f.Split(' ')[0]))}\n");
            foreach (string[] folder in folders.Select(f => f.Split(' ')))
            {
                _ = index.Append($"\n[{folder[0]}]\nSize={folder[1]}\n").AppendJoin('\n', folder.Skip(2)).Append('\n');
            }

            _ = Write($"icons/{name}/index.theme", index.ToString());
        }

        private LinuxIconTheme Theme(string name)
        {
            return new LinuxIconTheme([Path.Combine(_root, "icons")], [Path.Combine(_root, "pixmaps")], name);
        }

        [Fact]
        public void The_users_theme_comes_first_then_what_it_builds_on_then_the_shared_one()
        {
            AddTheme("mine", "base", "apps/48 48");
            AddTheme("base", "mine", "apps/48 48");
            AddTheme("hicolor", "", "48x48/apps 48");
            string mine = Write("icons/mine/apps/48/a.png");
            _ = Write("icons/base/apps/48/a.png");
            string parent = Write("icons/base/apps/48/b.png");
            string shared = Write("icons/hicolor/48x48/apps/c.png");
            string loose = Write("pixmaps/d.png");

            LinuxIconTheme theme = Theme("mine");

            _ = theme.Find("a", 48).Should().Be(mine);
            _ = theme.Find("b.png", 48).Should().Be(parent);
            _ = theme.Find("c", 48).Should().Be(shared);
            _ = theme.Find("d", 48).Should().Be(loose);
            _ = theme.Find("e", 48).Should().BeNull();
            _ = theme.Find(loose, 48).Should().Be(loose);
            _ = theme.Find("../../pixmaps/d", 48).Should().BeNull("a name is no path");
            _ = Theme("not-installed").Find("c", 48).Should().Be(shared);
        }

        [Fact]
        public void The_size_that_loses_least_is_chosen()
        {
            AddTheme("hicolor", "", "s 16", "m 64", "l 256", "v 48 Type=Scalable MinSize=16 MaxSize=512");
            _ = Write("icons/hicolor/s/a.png");
            _ = Write("icons/hicolor/m/a.png");
            string large = Write("icons/hicolor/l/a.png");
            _ = Write("icons/hicolor/l/b.png");
            string drawing = Write("icons/hicolor/v/b.svg");

            _ = Theme("hicolor").Find("a", 128).Should().Be(large, "shrinking beats enlarging");
            _ = Theme("hicolor").Find("b", 128).Should().Be(drawing);
        }

        [Fact]
        public void A_panel_sized_icon_gives_way_to_a_full_one_from_another_theme()
        {
            AddTheme("mine", "", "panel 22");
            AddTheme("hicolor", "", "apps 64");
            string panel = Write("icons/mine/panel/a.svg");
            string full = Write("icons/hicolor/apps/a.png");
            string only = Write("icons/mine/panel/b.svg");

            _ = Theme("mine").Find("a", 128).Should().Be(full).And.NotBe(panel);
            _ = Theme("mine").Find("b", 128).Should().Be(only);
        }

        [Theory]
        [InlineData(true, "kdeglobals", "[General]\nTheme=no\n[Icons]\nTheme=Papirus", "Papirus")]
        [InlineData(true, "kdedefaults/kdeglobals", "[Icons]\nTheme=Tela", "Tela")]
        [InlineData(false, "kdeglobals", "[Icons]\nTheme=Papirus", "Adwaita")]
        [InlineData(false, "gtk-3.0/settings.ini", "[Settings]\ngtk-icon-theme-name=Yaru", "Yaru")]
        [InlineData(true, "none", "", "breeze")]
        public void The_theme_is_the_one_the_desktop_is_set_to(bool plasma, string file, string text, string theme)
        {
            _ = LinuxIconTheme.ThemeName(plasma, asked => asked == file ? text : null).Should().Be(theme);
        }

        private LinuxAppIcons Icons()
        {
            static (string Id, DesktopEntry Entry) App(string id, string exec, string rest)
            {
                return (id, DesktopEntry.Parse(["[Desktop Entry]", "Type=Application", "Exec=" + exec, .. rest.Split('|')], id, "")!);
            }

            IReadOnlyList<(string, DesktopEntry)> apps =
            [
                App("no-icon.desktop", "/usr/bin/vivaldi", "Name=Nameless"),
                App("web-app.desktop", "/opt/vivaldi/vivaldi-bin --app-id=x", "Name=Web app|Icon=web-browser"),
                App("vivaldi-stable.desktop", "/usr/bin/vivaldi-stable %U", "Name=Vivaldi|Icon=viv|StartupWMClass=vivaldi"),
                App("org.kde.dolphin.desktop", "dolphin %u", "Name=Dolphin|Icon=system-file-manager"),
            ];
            return new LinuxAppIcons(() => apps, (name, _) =>
            {
                string file = Path.Combine(_root, name + ".png");
                return File.Exists(file) ? file : null;
            });
        }

        [Theory]
        [InlineData("vivaldi-stable.desktop", "viv")]
        [InlineData("vivaldi-bin", "viv")]
        [InlineData("Vivaldi", "viv")]
        [InlineData("/usr/bin/dolphin", "system-file-manager")]
        [InlineData("org.kde.dolphin", "system-file-manager")]
        [InlineData("mpv", "mpv")]
        [InlineData("https://example.org", "web-browser")]
        [InlineData("gone.desktop", null)]
        [InlineData("unknown", null)]
        [InlineData("", null)]
        public void An_app_is_found_by_whatever_the_system_calls_it(string source, string? icon)
        {
            foreach (string name in new[] { "viv", "system-file-manager", "mpv", "web-browser" })
            {
                _ = Write(name + ".png", name);
            }

            AppIconImage? found = Icons().Find(source, 128);

            _ = (found is null ? null : Encoding.UTF8.GetString(found.Data)).Should().Be(icon);
        }

        [Fact]
        public void A_folder_has_the_folder_icon_and_a_packed_drawing_is_unpacked()
        {
            string packed = Path.Combine(_root, "folder.svgz");
            using (GZipStream to = new(File.Create(packed), CompressionMode.Compress))
            {
                to.Write("<svg/>"u8);
            }

            AppIconImage? found = new LinuxAppIcons(() => [], (name, _) => name == "folder" ? packed : null).Find(_root, 128);

            _ = found!.Format.Should().Be(AppIconFormat.Svg);
            _ = Encoding.UTF8.GetString(found.Data).Should().Be("<svg/>");
        }
    }
}
