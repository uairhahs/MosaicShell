using FluentAssertions;
using MosaicShell.Core.Services;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// Diagnostic logs must be bounded. host-size.log once reached 160 GB in a few days because a
    /// runaway resize loop appended ever-longer lines to an uncapped file. Every on-disk log goes
    /// through <see cref="DiagnosticLog"/>, which caps each file and rolls it over to one backup.
    /// </summary>
    public sealed class DiagnosticLogTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MosaicDiagLog_" + Guid.NewGuid().ToString("N"));

        public DiagnosticLogTests()
        {
            _ = Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
        }

        [Fact]
        public void Reparse_points_are_recognised_from_attributes()
        {
            _ = DiagnosticLog.IsReparsePoint(FileAttributes.Normal).Should().BeFalse();
            _ = DiagnosticLog.IsReparsePoint(FileAttributes.Archive | FileAttributes.ReparsePoint).Should().BeTrue();
        }

        [Fact]
        public void Every_literal_log_file_name_in_production_is_safe()
        {
            System.Text.RegularExpressions.Regex literal = new(@"DiagnosticLog\.Append\(\s*""([^""]*)""");
            List<string> bad = [];
            int seen = 0;

            foreach (string file in SourceTree.EnumerateSources(ProductionProjects))
            {
                foreach (System.Text.RegularExpressions.Match m in literal.Matches(File.ReadAllText(file)))
                {
                    seen++;
                    if (!DiagnosticLogFormat.IsSafeFileName(m.Groups[1].Value))
                    {
                        bad.Add($"{SourceTree.RelativeToHost(file)}: {m.Groups[1].Value}");
                    }
                }
            }

            _ = seen.Should().BePositive();
            _ = bad.Should().BeEmpty();
        }

        [Fact]
        public void Core_and_Host_do_not_write_to_the_console()
        {
            // Host is a windowed app: console output goes nowhere and is a synchronous write. Worker
            // and Mosaicist are console tools and are excluded on purpose. HostCommandLine is the one
            // Host file allowed: its commands run from a terminal and exit before any window exists.
            List<string> hits = [.. ScanLines(["MosaicShell.Core", "MosaicShell.Host"], static line =>
                line.Contains("Console.Write", StringComparison.Ordinal)
                || line.Contains("Console.Out", StringComparison.Ordinal)
                || line.Contains("Console.Error", StringComparison.Ordinal))
                .Where(static hit => !hit.Contains("HostCommandLine.cs", StringComparison.Ordinal))];

            _ = hits.Should().BeEmpty("log through DiagnosticLog instead:\n" + string.Join('\n', hits));
        }

        [Fact]
        public void Flyout_visibility_queries_do_not_log()
        {
            // IsVisible runs on every routing decision; logging it buried the decisions themselves.
            List<string> hits = ScanLines(["MosaicShell.Host"], static line =>
                line.Contains("Log($\"IsVisible", StringComparison.Ordinal));

            _ = hits.Should().BeEmpty();
        }

        private static readonly string[] ProductionProjects =
            ["MosaicShell.Core", "MosaicShell.Host", "MosaicShell.Worker", "MosaicShell.BrowserRelay", "Mosaicist"];

        private static List<string> ScanLines(string[] projects, Func<string, bool> isViolation)
        {
            List<string> hits = [];
            foreach (string file in SourceTree.EnumerateSources(projects))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (isViolation(lines[i]))
                    {
                        hits.Add($"{SourceTree.RelativeToHost(file)}:{i + 1}");
                    }
                }
            }

            return hits;
        }

        [Fact]
        public void Backup_path_sits_beside_the_live_file()
        {
            _ = DiagnosticLog.BackupPathFor(Path.Combine("C:", "x", "flyout.log"))
                .Should().Be(Path.Combine("C:", "x", "flyout.1.log"));
        }

        [Fact]
        public void Production_sources_append_to_files_only_through_DiagnosticLog()
        {
            string[] projects = ["MosaicShell.Core", "MosaicShell.Host", "MosaicShell.Worker", "MosaicShell.BrowserRelay", "Mosaicist"];
            string[] forbidden = ["File.AppendAllText", "File.AppendAllLines", "File.AppendText", "FileMode.Append"];
            List<string> hits = [];

            foreach (string file in SourceTree.EnumerateSources(projects))
            {
                if (Path.GetFileName(file) == "DiagnosticLog.cs")
                {
                    continue;
                }

                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (forbidden.Any(f => lines[i].Contains(f, StringComparison.Ordinal)))
                    {
                        hits.Add($"{SourceTree.RelativeToHost(file)}:{i + 1}");
                    }
                }
            }

            _ = hits.Should().BeEmpty("unbounded append-only logs fill the disk; use DiagnosticLog:\n" + string.Join('\n', hits));
        }
    }
}
