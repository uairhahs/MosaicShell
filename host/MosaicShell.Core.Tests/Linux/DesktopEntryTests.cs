using FluentAssertions;
using MosaicShell.Core.Services.Linux;

namespace MosaicShell.Core.Tests.Linux
{
    /// <summary>Reading an installed app's .desktop file: whether to list it, under what name, and what it runs.</summary>
    public sealed class DesktopEntryTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mosaic-apps-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private static DesktopEntry? Read(string body, string language = "en_GB")
        {
            return DesktopEntry.Parse(("[Desktop Entry]\nType=Application\n" + body).Split('\n'), "/apps/one.desktop", language);
        }

        [Fact]
        public void An_app_has_a_name_and_a_command()
        {
            DesktopEntry entry = Read("Name=Files\nExec=dolphin %u\n[Desktop Action new]\nName=New Window\nExec=dolphin --new")!;

            _ = entry.Name.Should().Be("Files", "an action further down is not the app");
            _ = entry.Command.Should().Equal("dolphin");
            _ = entry.Terminal.Should().BeFalse();
        }

        [Theory]
        [InlineData("de_AT", "Dateien (AT)")]
        [InlineData("de_DE", "Dateien")]
        [InlineData("fr_FR", "Files")]
        public void The_name_is_in_the_users_language(string language, string expected)
        {
            _ = Read("Name=Files\nName[de]=Dateien\nName[de_AT]=Dateien (AT)\nExec=x", language)!.Name.Should().Be(expected);
        }

        [Theory]
        [InlineData("app --open=%f --new", new[] { "app", "--open=", "--new" })]
        [InlineData("app %U --title %c", new[] { "app", "--title", "Files" })]
        [InlineData("app 100%% %k", new[] { "app", "100%", "/apps/one.desktop" })]
        [InlineData("\"/opt/My App/run\" \"a \\\\\"b\\\\\"\"", new[] { "/opt/My App/run", "a \"b\"" })]
        [InlineData("env A=1  app", new[] { "env", "A=1", "app" })]
        public void The_command_is_split_as_the_spec_says(string exec, string[] expected)
        {
            _ = Read("Name=Files\nExec=" + exec)!.Command.Should().Equal(expected);
        }

        [Theory]
        [InlineData("Name=A")]
        [InlineData("Exec=a")]
        [InlineData("Name=A\nExec=\"a")]
        public void An_entry_that_cannot_be_started_is_no_app(string body)
        {
            _ = Read(body).Should().BeNull();
        }

        [Fact]
        public void A_text_program_is_started_in_a_terminal_that_is_installed()
        {
            DesktopEntry entry = Read("Name=Top\nExec=htop --tree\nTerminal=true\nPath=/srv")!;

            System.Diagnostics.ProcessStartInfo start = LinuxAppLauncher.StartInfo(entry, p => p == "konsole")!;
            _ = start.ArgumentList.Prepend(start.FileName).Should().Equal("konsole", "-e", "htop", "--tree");
            _ = start.WorkingDirectory.Should().Be("/srv");
            _ = LinuxAppLauncher.StartInfo(entry, _ => false).Should().BeNull();
        }

        [Theory]
        [InlineData("NoDisplay=true", false)]
        [InlineData("Hidden=true", false)]
        [InlineData("OnlyShowIn=GNOME;", false)]
        [InlineData("OnlyShowIn=GNOME;KDE;", true)]
        [InlineData("NotShowIn=KDE;", false)]
        [InlineData("NotShowIn=GNOME;", true)]
        public void An_app_can_ask_not_to_be_listed(string line, bool listed)
        {
            _ = Read("Name=A\nExec=a\n" + line)!.IsListedOn(["KDE"]).Should().Be(listed);
        }

        [Fact]
        public void The_users_own_file_replaces_the_systems_even_to_hide_it()
        {
            Write("usr/applications/one.desktop", "Name=One\nExec=one");
            Write("usr/applications/kde/two.desktop", "Name=Two\nExec=two");
            Write("usr/applications/three.desktop", "Name=Three\nExec=three\nNoDisplay=true");
            Write("home/applications/one.desktop", "Name=One\nExec=one\nHidden=true");
            LinuxDesktopEntries entries = new(Path.Combine(_root, "home"), [Path.Combine(_root, "usr"), Path.Combine(_root, "missing")]);

            _ = entries.Apps(["KDE"], "en_GB").Select(a => (a.Id, a.Entry.Name)).Should().Equal(("kde-two.desktop", "Two"));
            _ = entries.Find("three.desktop", "en_GB")!.Name.Should().Be("Three", "a pinned app starts even when it is not listed");
            _ = entries.Find("nothing.desktop", "en_GB").Should().BeNull();
        }

        private void Write(string path, string body)
        {
            string file = Path.Combine(_root, path);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "[Desktop Entry]\nType=Application\n" + body);
        }
    }
}
