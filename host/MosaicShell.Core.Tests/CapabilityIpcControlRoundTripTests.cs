using System.IO.Pipes;
using FluentAssertions;
using MosaicShell.Core.Capabilities;
using MosaicShell.Core.Capabilities.Ipc;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// Transport-level coverage for the control plane: <see cref="RemoteCapabilityHost"/> (Host side) against
    /// <see cref="CapabilityIpcControlServer"/> (Worker side) over a real named pipe. The flyout pair has had this since
    /// the E2 dedupe was planned; the control pair had only codec framing tests.
    /// </summary>
    public class CapabilityIpcControlRoundTripTests
    {
        private static string NewPipeName()
        {
            return "MosaicShell.Test.Control." + Guid.NewGuid().ToString("N");
        }

        private static RemoteCapabilityHost Connect(string pipeName)
        {
            RemoteCapabilityHost client = new();
            _ = client.TryConnect(pipeName: pipeName).Should().BeTrue("the server is listening on the test pipe");
            return client;
        }

        [Fact]
        public void A_client_with_no_server_does_not_connect()
        {
            using RemoteCapabilityHost client = new();

            _ = client.TryConnect(pipeName: NewPipeName()).Should().BeFalse();
            _ = client.IsConnected.Should().BeFalse();
        }

        [Fact]
        public async Task A_server_that_hangs_up_without_an_answer_does_not_count_as_connected()
        {
            // What a Host meets on Linux when it starts while the Worker is still letting go of the one before.
            string name = NewPipeName();
            NamedPipeServerStream server = new(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            Task hangUp = server.WaitForConnectionAsync().ContinueWith(_ => server.Dispose(), TaskScheduler.Default);
            using RemoteCapabilityHost client = new();

            _ = client.TryConnect(pipeName: name).Should().BeFalse();
            _ = client.IsConnected.Should().BeFalse();
            await hangUp;
        }

        [Fact]
        public void Requests_without_a_connection_throw()
        {
            using RemoteCapabilityHost client = new();

            Action act = () => client.IsArmed("Tessera");

            _ = act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void A_disposed_client_refuses_to_connect_or_send()
        {
            RemoteCapabilityHost client = new();
            client.Dispose();

            _ = client.Invoking(c => c.TryConnect()).Should().Throw<ObjectDisposedException>();
            _ = client.Invoking(c => c.IsArmed("Tessera")).Should().Throw<ObjectDisposedException>();
        }

        [Fact]
        public async Task Arm_disarm_and_rearm_reach_the_daemon_with_their_arguments_and_return_its_answer()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new();
            using CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);

            _ = (await client.ArmAsync("Tessera", persist: false)).Should().BeTrue();
            _ = (await client.ArmAsync("Refused")).Should().BeFalse("the daemon's answer is what comes back");
            _ = (await client.DisarmAsync("Tessera", persist: true)).Should().BeTrue();
            _ = (await client.ReArmAsync("Tessera")).Should().BeTrue();

            _ = daemon.Calls.Should().Equal(
                "Arm Tessera persist=False",
                "Arm Refused persist=True",
                "Disarm Tessera persist=True",
                "ReArm Tessera");
        }

        [Fact]
        public void Queries_return_what_the_daemon_reports()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new() { Armed = ["Tessera", "Inlay"], HotkeyError = "Ctrl+Alt+M is taken" };
            using CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);

            _ = client.IsArmed("Tessera").Should().BeTrue();
            _ = client.IsArmed("Chord").Should().BeFalse();
            _ = client.ArmedModuleIds.Should().BeEquivalentTo("Tessera", "Inlay");
            _ = client.GetHotkeyError("Inlay").Should().Be("Ctrl+Alt+M is taken");

            daemon.HotkeyError = null;
            _ = client.GetHotkeyError("Inlay").Should().BeNull();
        }

        [Fact]
        public async Task Restore_disarm_all_and_persist_run_on_the_daemon()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new();
            using CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);

            await client.RestoreAsync();
            await client.DisarmAllAsync();
            await client.DisarmAllAsync(persist: false);
            client.Persist();

            _ = daemon.Calls.Should().Equal("Restore", "DisarmAll persist=True", "DisarmAll persist=False", "Persist");
        }

        [Fact]
        public async Task A_daemon_that_throws_answers_false_instead_of_hanging_the_client()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new() { ThrowOnArm = true };
            using CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);

            _ = (await client.ArmAsync("Tessera")).Should().BeFalse("the error reply carries a message, not a true");
            _ = client.IsArmed("Tessera").Should().BeFalse("the connection survives the failed request");
        }

        [Fact]
        public void Responses_are_matched_to_requests_by_id_when_calls_overlap()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new() { Armed = ["Tessera"] };
            using CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);

            bool[] results = new bool[40];
            _ = Parallel.For(0, results.Length, i => results[i] = client.IsArmed(i % 2 == 0 ? "Tessera" : "Other"));

            _ = results.Select((value, i) => value == (i % 2 == 0)).Should().OnlyContain(ok => ok);
        }

        [Fact]
        public void A_restarted_host_can_reconnect_after_the_previous_one_went_away()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new() { Armed = ["Tessera"] };
            using CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            RemoteCapabilityHost first = Connect(pipe);
            _ = first.IsArmed("Tessera").Should().BeTrue();
            first.Dispose();

            // At once, as the app does: the server notices on its own thread that the first one is gone.
            using RemoteCapabilityHost second = Connect(pipe);

            _ = second.IsArmed("Tessera").Should().BeTrue("a Worker that outlives its Host must accept the next Host");
        }

        [Fact]
        public async Task An_idle_connected_client_does_not_make_the_server_spin()
        {
            string pipe = NewPipeName();
            using CapabilityIpcControlServer server = new(new FakeCapabilityHost(), pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);
            await Task.Delay(200);
            int passes = server.AcceptPasses;

            await Task.Delay(1000);

            _ = passes.Should().BePositive();
            _ = server.AcceptPasses.Should().Be(passes, "the accept loop must wait for the connection to end, not retry");
        }

        [Fact]
        public void Disposing_the_server_ends_the_clients_connection()
        {
            string pipe = NewPipeName();
            FakeCapabilityHost daemon = new();
            CapabilityIpcControlServer server = new(daemon, pipe);
            server.Start();
            using RemoteCapabilityHost client = Connect(pipe);

            server.Dispose();

            _ = SpinWait.SpinUntil(() => !client.IsConnected, TimeSpan.FromSeconds(15)).Should().BeTrue();
            _ = client.Invoking(c => c.IsArmed("Tessera")).Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void The_server_cannot_be_started_after_it_is_disposed_and_start_is_idempotent()
        {
            CapabilityIpcControlServer server = new(new FakeCapabilityHost(), NewPipeName());
            server.Start();
            _ = server.Invoking(s => s.Start()).Should().NotThrow();

            server.Dispose();
            server.Dispose();

            _ = server.Invoking(s => s.Start()).Should().Throw<ObjectDisposedException>();
        }

        private sealed class FakeCapabilityHost : ICapabilityHost
        {
            private readonly List<string> _calls = [];

            public IReadOnlyList<string> Calls
            {
                get { lock (_calls) { return [.. _calls]; } }
            }

            public IReadOnlyList<string> Armed { get; set; } = [];
            public string? HotkeyError { get; set; }
            public bool ThrowOnArm { get; set; }

            public IReadOnlyList<string> ArmedModuleIds => Armed;

            public bool IsArmed(string moduleId)
            {
                return Armed.Contains(moduleId);
            }

            public Task<bool> ArmAsync(string moduleId, bool persist = true, CancellationToken cancellationToken = default)
            {
                Record($"Arm {moduleId} persist={persist}");
                return ThrowOnArm
                    ? throw new InvalidOperationException("arm failed")
                    : Task.FromResult(moduleId != "Refused");
            }

            public Task<bool> DisarmAsync(string moduleId, bool persist = true, CancellationToken cancellationToken = default)
            {
                Record($"Disarm {moduleId} persist={persist}");
                return Task.FromResult(true);
            }

            public Task<bool> ReArmAsync(string moduleId, CancellationToken cancellationToken = default)
            {
                Record($"ReArm {moduleId}");
                return Task.FromResult(true);
            }

            public string? GetHotkeyError(string moduleId)
            {
                return HotkeyError;
            }

            public Task RestoreAsync(CancellationToken cancellationToken = default)
            {
                Record("Restore");
                return Task.CompletedTask;
            }

            public Task DisarmAllAsync(bool persist = true, CancellationToken cancellationToken = default)
            {
                Record($"DisarmAll persist={persist}");
                return Task.CompletedTask;
            }

            public void Persist()
            {
                Record("Persist");
            }

            public void Dispose() { }

            private void Record(string call)
            {
                lock (_calls)
                {
                    _calls.Add(call);
                }
            }
        }
    }
}
