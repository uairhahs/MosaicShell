
using System.Collections.Concurrent;
using System.IO.Pipes;

namespace MosaicShell.Core.Capabilities.Ipc
{
    /// <summary>
    /// Host-side proxy when Worker owns the in-process <see cref="CapabilityDaemon"/>.
    /// Hub arm/disarm toggles still work for the full mosaic of armed modules.
    /// </summary>
    public sealed class RemoteCapabilityHost : ICapabilityHost
    {
        private const int RetryDelayMs = 20;

        private readonly Lock _sendGate = new();
        private ClientConnection? _connection;
        private int _nextId;
        private bool _disposed;

        public bool IsConnected
        {
            get
            {
                lock (_sendGate)
                {
                    return _connection?.IsConnected == true;
                }
            }
        }

        public IReadOnlyList<string> ArmedModuleIds =>
            SendRequest(new CapabilityControlMessage(CapabilityControlMessageType.GetArmedIds, NextId()))
                .StringList?.ToList() ?? [];

        /// <summary>
        /// True once the Worker has answered. Being let in is not enough: on Linux a Worker that is still closing its last
        /// connection lets the next one in and then drops it, so a dropped one is tried again while there is time.
        /// </summary>
        public bool TryConnect(string pipeName = CapabilityIpcControlPolicy.PipeName)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            using CancellationTokenSource timeout = new(CapabilityIpcControlPolicy.ConnectTimeoutMs);
            while (!timeout.IsCancellationRequested)
            {
                ClientConnection? connection = null;
                try
                {
                    NamedPipeClientStream pipe = new(
                        ".",
                        pipeName,
                        PipeDirection.InOut,
                        PipeOptions.Asynchronous);
                    pipe.ConnectAsync(timeout.Token).GetAwaiter().GetResult();
                    connection = new ClientConnection(pipe);
                    _ = connection.SendRequest(new CapabilityControlMessage(CapabilityControlMessageType.GetArmedIds, NextId()));
                    lock (_sendGate)
                    {
                        _connection?.Dispose();
                        _connection = connection;
                    }

                    return true;
                }
                catch (IOException)
                {
                    connection?.Dispose();
                    Thread.Sleep(RetryDelayMs);
                }
                catch
                {
                    connection?.Dispose();
                    return false;
                }
            }

            return false;
        }

        public bool IsArmed(string moduleId)
        {
            return SendRequest(new CapabilityControlMessage(
                CapabilityControlMessageType.IsArmed,
                NextId(),
                ModuleId: moduleId)).BoolValue;
        }

        public Task<bool> ArmAsync(string moduleId, bool persist = true, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SendRequest(new CapabilityControlMessage(
                CapabilityControlMessageType.Arm,
                NextId(),
                ModuleId: moduleId,
                Persist: persist)).BoolValue);
        }

        public Task<bool> DisarmAsync(string moduleId, bool persist = true, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SendRequest(new CapabilityControlMessage(
                CapabilityControlMessageType.Disarm,
                NextId(),
                ModuleId: moduleId,
                Persist: persist)).BoolValue);
        }

        public Task<bool> ReArmAsync(string moduleId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SendRequest(new CapabilityControlMessage(
                CapabilityControlMessageType.ReArm,
                NextId(),
                ModuleId: moduleId)).BoolValue);
        }

        public string? GetHotkeyError(string moduleId)
        {
            return SendRequest(new CapabilityControlMessage(
                CapabilityControlMessageType.GetHotkeyError,
                NextId(),
                ModuleId: moduleId)).StringValue;
        }

        public Task RestoreAsync(CancellationToken cancellationToken = default)
        {
            _ = SendRequest(new CapabilityControlMessage(CapabilityControlMessageType.Restore, NextId()));
            return Task.CompletedTask;
        }

        public Task DisarmAllAsync(bool persist = true, CancellationToken cancellationToken = default)
        {
            _ = SendRequest(new CapabilityControlMessage(CapabilityControlMessageType.DisarmAll, NextId(), Persist: persist));
            return Task.CompletedTask;
        }

        public void Persist()
        {
            _ = SendRequest(new CapabilityControlMessage(CapabilityControlMessageType.Persist, NextId()));
        }

        private int NextId()
        {
            return Interlocked.Increment(ref _nextId);
        }

        private CapabilityControlMessage SendRequest(CapabilityControlMessage request)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ClientConnection? conn;
            lock (_sendGate)
            {
                conn = _connection;
            }

            return conn is null || !conn.IsConnected
                ? throw new InvalidOperationException("Not connected to capability control IPC.")
                : conn.SendRequest(request);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            lock (_sendGate)
            {
                _connection?.Dispose();
                _connection = null;
            }
        }

        private sealed class ClientConnection : IDisposable
        {
            private readonly PipeStream _pipe;
            private readonly Lock _gate = new();
            private readonly ConcurrentDictionary<int, CapabilityControlMessage> _responses = new();
            private readonly CancellationTokenSource _cts = new();
            private readonly Task _readLoop;
            private bool _disposed;

            public ClientConnection(PipeStream pipe)
            {
                _pipe = pipe;
                _readLoop = Task.Run(ReadLoopAsync);
            }

            private volatile bool _peerGone;

            // A client pipe still reports connected after the server closes its end; the read loop is what notices.
            public bool IsConnected => !_disposed && !_peerGone && _pipe.IsConnected;

            public CapabilityControlMessage SendRequest(CapabilityControlMessage request)
            {
                lock (_gate)
                {
                    CapabilityIpcControlCodec.WriteAsync(_pipe, request, _cts.Token)
                        .GetAwaiter().GetResult();

                    long deadline = Environment.TickCount64 + CapabilityIpcControlPolicy.ConnectTimeoutMs;
                    while (Environment.TickCount64 < deadline)
                    {
                        // Asked first: the answer may be the last thing that came.
                        bool peerGone = _peerGone;
                        if (_responses.TryRemove(request.RequestId, out CapabilityControlMessage? response))
                        {
                            return response;
                        }

                        if (peerGone)
                        {
                            throw new IOException("Capability control IPC closed before it answered.");
                        }

                        Thread.Sleep(5);
                    }

                    throw new TimeoutException("Capability control IPC response timed out.");
                }
            }

            private async Task ReadLoopAsync()
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        CapabilityControlMessage? msg = await CapabilityIpcControlCodec.TryReadAsync(_pipe, _cts.Token)
                            .ConfigureAwait(false);
                        if (msg is null)
                        {
                            break;
                        }

                        if (msg.RequestId > 0)
                        {
                            _responses[msg.RequestId] = msg;
                        }
                    }
                }
                catch (OperationCanceledException) { /* shutdown */ }
                catch { /* pipe closed */ }
                finally { _peerGone = true; }
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _cts.Cancel();
                try { _pipe.Dispose(); } catch { /* ignore */ }
                try { _ = _readLoop.Wait(TimeSpan.FromSeconds(2)); } catch { /* ignore */ }
                _cts.Dispose();
            }
        }
    }
}
