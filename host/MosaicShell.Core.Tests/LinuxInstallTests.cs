using System.Diagnostics;
using FluentAssertions;
using MosaicShell.Core.Update;

namespace MosaicShell.Core.Tests
{
    /// <summary>Updating a copy the Linux install script put in place, with the script that came with it.</summary>
    public sealed class LinuxInstallTests : IDisposable
    {
        private readonly string _root = Directory.CreateTempSubdirectory("mosaic update ").FullName;

        public void Dispose()
        {
            Directory.Delete(_root, recursive: true);
        }

        private string Install(string script)
        {
            string app = Path.Combine(_root, "lib", "mosaicshell");
            _ = Directory.CreateDirectory(Path.Combine(app, "share"));
            File.WriteAllText(Path.Combine(app, "share", "mosaicist.sh"), script);
            return Directory.CreateDirectory(Path.Combine(app, "Host")).FullName;
        }

        [Fact]
        public void An_installed_Host_finds_its_script_and_its_prefix()
        {
            string host = Install("");

            LinuxInstall? install = LinuxInstall.Find(host + Path.DirectorySeparatorChar);

            _ = install!.Prefix.Should().Be(_root);
            _ = File.Exists(install.Script).Should().BeTrue();
        }

        [Fact]
        public void A_build_run_from_elsewhere_or_without_the_script_is_not_an_install()
        {
            string bare = Directory.CreateDirectory(Path.Combine(_root, "lib", "mosaicshell", "Host")).FullName;

            _ = LinuxInstall.Find(bare).Should().BeNull();
            _ = LinuxInstall.Find(Directory.CreateDirectory(Path.Combine(_root, "bin", "Release")).FullName).Should().BeNull();
        }

        [Fact]
        public async Task The_script_gets_the_version_and_prefix_and_its_output_goes_to_the_log()
        {
            if (!OperatingSystem.IsLinux())
            {
                return;
            }

            string host = Install("echo \"$* in $MOSAICSHELL_PREFIX\"; echo 'error: no such release' >&2; exit 1");
            string log = Path.Combine(_root, "the log.txt");

            using Process process = Process.Start(LinuxInstall.Find(host)!.CreateStartInfo("2099.1.2-b3", log))!;
            await process.WaitForExitAsync(CancellationToken.None);

            string written = await File.ReadAllTextAsync(log, CancellationToken.None);
            _ = process.ExitCode.Should().Be(1);
            _ = written.Should().StartWith($"--version 2099.1.2-b3 in {_root}");
            _ = LinuxInstall.FailureIn(written).Should().Be("no such release");
        }

        [Fact]
        public void A_log_without_a_reason_still_says_something()
        {
            _ = LinuxInstall.FailureIn("==> Downloading").Should().Be("the install script stopped early");
        }
    }
}
