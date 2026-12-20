using System.Diagnostics;
using System.Xml.Linq;
using FluentAssertions;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    /// <summary>The Store package's manifest (packaging/msix) and the code that relies on what it declares.</summary>
    public class AppPackageManifestTests
    {
        private static readonly XNamespace Desktop = "http://schemas.microsoft.com/appx/manifest/desktop/windows10";
        private static readonly XNamespace Rescap =
            "http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities";

        private static string MsixDir => Path.Combine(SourceTree.RepoRoot(), "packaging", "msix");

        private static XDocument Manifest()
        {
            return XDocument.Load(Path.Combine(MsixDir, "AppxManifest.xml"));
        }

        [Fact]
        public void The_startup_task_the_Host_toggles_is_declared_and_off_until_turned_on()
        {
            XElement task = Manifest().Descendants(Desktop + "StartupTask").Should().ContainSingle().Subject;

            _ = task.Attribute("TaskId")!.Value.Should().Be(AppPackagePolicy.StartupTaskId);
            _ = task.Attribute("Enabled")!.Value.Should().Be("false");
        }

        [Fact]
        public void The_relay_alias_browsers_are_given_is_declared_for_the_relay()
        {
            string relay = BrowserSourceStack.RelayFileNameFor(isWindows: true);
            XElement alias = Manifest().Descendants(Desktop + "ExecutionAlias").Should().ContainSingle().Subject;

            _ = alias.Attribute("Alias")!.Value.Should().Be(relay);
            _ = alias.Parent!.Parent!.Attribute("Executable")!.Value.Should().Be($@"Host\{relay}");
        }

        [Fact]
        public void Writes_reach_the_real_registry_and_files()
        {
            // Without this, Grout's registration lands in the package's private hive where no browser looks.
            XDocument manifest = Manifest();

            _ = manifest.Descendants(Rescap + "Capability").Select(c => c.Attribute("Name")!.Value)
                .Should().Contain(["runFullTrust", "unvirtualizedResources"]);
            _ = manifest.Descendants().Where(e => e.Name.LocalName.EndsWith("WriteVirtualization", StringComparison.Ordinal))
                .Select(e => e.Value).Should().Equal("disabled", "disabled");
        }

        [Fact]
        public void Every_asset_the_manifest_names_is_there()
        {
            IEnumerable<string> named = Manifest().Descendants().Attributes()
                .Select(a => a.Value)
                .Concat(Manifest().Descendants().Where(e => !e.HasElements).Select(e => e.Value))
                .Where(v => v.StartsWith(@"Assets\", StringComparison.Ordinal))
                .Distinct();

            foreach (string asset in named)
            {
                _ = File.Exists(Path.Combine(MsixDir, asset.Replace('\\', Path.DirectorySeparatorChar)))
                    .Should().BeTrue($"the manifest names {asset}");
            }
        }

        private static (int ExitCode, string Output) MsixVersion(string tag)
        {
            ProcessStartInfo start = new("pwsh")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (string arg in new[]
                     {
                         "-NoProfile", "-NonInteractive", "-File",
                         Path.Combine(SourceTree.RepoRoot(), "packaging", "build-msix.ps1"),
                         "-Version", tag, "-PrintVersion",
                     })
            {
                start.ArgumentList.Add(arg);
            }

            using Process process = Process.Start(start)!;
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output.Trim());
        }

        [WindowsTheory]
        [InlineData("2026.12.20-b40", "2026.1220.40.0")]
        [InlineData("2027.1.3-b41", "2027.103.41.0")]
        [InlineData("v2026.9.30-b7", "2026.930.7.0")]
        public void Release_tags_map_to_four_part_versions_with_a_zero_revision(string tag, string expected)
        {
            // MSIX wants four numbers up to 65535, the Store wants the fourth to be 0, and every upload must be higher than
            // the last: year, then month and day, then the workflow run number (which only grows).
            (int exitCode, string output) = MsixVersion(tag);

            _ = exitCode.Should().Be(0, output);
            _ = output.Should().Be(expected);
        }

        [WindowsTheory]
        [InlineData("0.0.0-msix-spike")]
        [InlineData("2026.12.20")]
        public void Tags_that_are_not_release_tags_are_refused(string tag)
        {
            _ = MsixVersion(tag).ExitCode.Should().NotBe(0);
        }
    }
}
