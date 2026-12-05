using System.Text.RegularExpressions;
using FluentAssertions;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// A4 ratchet guard: fails the build on a new blocking call. It is seeded with today's offenders;
    /// an allow-list entry that no longer matches also fails, so the list can only shrink. The task
    /// named on each entry is the one that removes it. (The unreferenced-member guard that used to
    /// live here is now the solution-wide check in tools/DeadCode.)
    /// </summary>
    public partial class FlyoutSourceGuardTests
    {
        // Blocking marshaling and sync-over-async, per file, with the count allowed today.
        private static readonly Dictionary<string, (int Count, string Reason)> BlockingAllowList = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AvaloniaFlyoutPresenter.cs"] = (2, "C8.3: Dispatcher.UIThread.Invoke in the ingress path; becomes InvokeAsync with the ordered queue"),
            ["BuiltInCapabilities.cs"] = (2, "C8.5: Dispose blocks on DisarmAsync; becomes IAsyncDisposable"),
            ["CapabilityIpcControlServer.cs"] = (6, "C8.6: HandleRequest blocks on daemon calls; becomes async"),
            ["CapabilityIpcFlyoutServer.cs"] = (1, "C8.6: server dispatch blocks on the host thread call"),
            ["IpcFlyoutPresenter.cs"] = (1, "C8.6: TrySend blocks on the pipe write"),
            ["RemoteCapabilityHost.cs"] = (2, "C8.6: control client blocks on connect and request"),
            ["SessionAndSettings.cs"] = (1, "C8.5: session teardown blocks on DisarmAsync"),
            ["TesseraCapability.cs"] = (1, "C8.5: Dispose blocks on DisarmAsync; becomes IAsyncDisposable"),
        };

        [Fact]
        public void No_new_blocking_marshaling_or_sync_over_async()
        {
            Dictionary<string, int> found = [with(StringComparer.OrdinalIgnoreCase)];
            foreach (string file in SourceTree.EnumerateSources("MosaicShell.Core", "MosaicShell.Host"))
            {
                int count = CodeLines(file).Count(static l => BlockingCall().IsMatch(l));
                if (count > 0)
                {
                    found[Path.GetFileName(file)] = count;
                }
            }

            List<string> problems = [];
            foreach ((string file, int count) in found)
            {
                int allowed = BlockingAllowList.TryGetValue(file, out (int Count, string Reason) entry) ? entry.Count : 0;
                if (count > allowed)
                {
                    problems.Add($"{file}: {count} blocking calls, allowed {allowed}. Use InvokeAsync/Post or await instead.");
                }
            }

            foreach ((string file, (int count, string _)) in BlockingAllowList)
            {
                int now = found.GetValueOrDefault(file);
                if (now < count)
                {
                    problems.Add($"{file}: allow-list says {count}, now {now}. Lower the entry (the list only shrinks).");
                }
            }

            _ = problems.Should().BeEmpty(string.Join('\n', problems));
        }

        /// <summary>Source lines with line comments and XML doc comments blanked (line numbers kept).</summary>
        private static IEnumerable<string> CodeLines(string file)
        {
            foreach (string line in File.ReadLines(file))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('*') || trimmed.StartsWith("/*", StringComparison.Ordinal))
                {
                    yield return string.Empty;
                    continue;
                }

                int comment = line.IndexOf("//", StringComparison.Ordinal);
                yield return comment >= 0 && !line[..comment].Contains('"') ? line[..comment] : line;
            }
        }

        [GeneratedRegex(@"Dispatcher\.UIThread\.Invoke\(|\.GetAwaiter\(\)\.GetResult\(\)", RegexOptions.CultureInvariant)]
        private static partial Regex BlockingCall();
    }
}
