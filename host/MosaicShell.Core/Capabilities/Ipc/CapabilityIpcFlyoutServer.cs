
using System.IO.Pipes;
using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Capabilities.Ipc
{
    /// <summary>
    /// Host-side named pipe server: applies Worker flyout IPC to a local <see cref="IFlyoutPresenter"/>.
    /// </summary>
    public sealed class CapabilityIpcFlyoutServer : IDisposable
    {
        private readonly IFlyoutPresenter _presenter;
        private readonly Action<Action> _runOnUiThread;
        private readonly string _pipeName;
        private readonly CancellationTokenSource _cts = new();
        private Task? _acceptLoop;
        private ServerConnection? _client;
        private readonly Lock _gate = new();
        private bool _disposed;
        private int _acceptPasses;

        /// <summary>Passes the accept loop has started; flat while a client stays connected.</summary>
        internal int AcceptPasses => Volatile.Read(ref _acceptPasses);

        /// <param name="presenter">Applies incoming flyout commands.</param>
        /// <param name="runOnUiThread">Dispatches each handled message onto the Host UI thread.</param>
        /// <param name="pipeName">Override for tests only; production callers use the default so
        /// Worker and Host agree on <see cref="CapabilityIpcPolicy.PipeName"/>.</param>
        public CapabilityIpcFlyoutServer(
            IFlyoutPresenter presenter,
            Action<Action> runOnUiThread,
            string pipeName = CapabilityIpcPolicy.PipeName)
        {
            _presenter = presenter;
            _runOnUiThread = runOnUiThread;
            _pipeName = pipeName;
            _presenter.TransientDismissed += OnPresenterTransientDismissed;
        }

        public void Start()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_acceptLoop is not null)
            {
                return;
            }

            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        private async Task AcceptLoopAsync()
        {
            NamedPipeServerStream? next = null;
            while (!_cts.IsCancellationRequested)
            {
                _ = Interlocked.Increment(ref _acceptPasses);
                try
                {
                    NamedPipeServerStream pipe = next ?? CreatePipe();
                    next = null;

                    try
                    {
                        await pipe.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);
                    }
                    catch
                    {
                        // A client may have connected as the server was disposed; closing the pipe is what tells it.
                        pipe.Dispose();
                        throw;
                    }

                    ServerConnection connection = new(pipe, HandleClientMessage, _runOnUiThread);
                    lock (_gate)
                    {
                        if (_disposed)
                        {
                            connection.Dispose();
                            break;
                        }

                        _client?.Dispose();
                        _client = connection;
                    }

                    connection.StartReadLoop();

                    // One client at a time: the next instance opens once this client is gone. Waiting here is what lets the
                    // next Worker connect after this one exits.
                    await connection.Completion.WaitAsync(_cts.Token).ConfigureAwait(false);
                    lock (_gate)
                    {
                        _client = ReferenceEquals(_client, connection) ? null : _client;
                    }

                    // Open the next instance before closing this one. On Unix the instances share one listening socket, and
                    // a Worker that connected while this client was leaving waits in its queue; closing the last instance
                    // first would close the listener and drop that Worker.
                    try
                    {
                        next = CreatePipe();
                    }
                    finally
                    {
                        connection.Dispose();
                    }
                }
                catch (OperationCanceledException) { break; }
                catch
                {
                    // Pausing keeps a persistent failure (no pipe can be created) from becoming a busy loop.
                    try { await Task.Delay(RetryDelayMs, _cts.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                }
            }

            next?.Dispose();
        }

        /// <summary>
        /// Two instances, so the next can open while the last client's is still closing; only one client is served at a
        /// time, since the next instance is opened only after that client has gone.
        /// </summary>
        private NamedPipeServerStream CreatePipe()
        {
            return new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 2, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        }

        private const int RetryDelayMs = 100;

        private void HandleClientMessage(CapabilityIpcMessage message)
        {
            switch (message.Type)
            {
                case CapabilityIpcMessageType.FlyoutShow:
                    if (message.Request is not null)
                    {
                        _presenter.Show(CapabilityIpcCodec.FromDto(message.Request));
                        EchoSessionSnapshot(message.Request.ModuleId);
                    }
                    break;
                case CapabilityIpcMessageType.FlyoutUpdate:
                    if (message.Request is not null)
                    {
                        _presenter.Update(CapabilityIpcCodec.FromDto(message.Request));
                        EchoSessionSnapshot(message.Request.ModuleId);
                    }
                    break;
                case CapabilityIpcMessageType.FlyoutSoftRefresh:
                    if (message.Request is not null)
                    {
                        _presenter.SoftRefresh(CapabilityIpcCodec.FromDto(message.Request));
                        EchoSessionSnapshot(message.Request.ModuleId);
                    }
                    break;
                case CapabilityIpcMessageType.FlyoutHide:
                    if (!string.IsNullOrWhiteSpace(message.ModuleId))
                    {
                        _presenter.Hide(message.ModuleId);
                        EchoSessionSnapshot(message.ModuleId);
                    }
                    break;
                case CapabilityIpcMessageType.FlyoutHideAll:
                    _presenter.HideAll();
                    EchoSessionSnapshot("Tessera");
                    break;
                case CapabilityIpcMessageType.TransientDismissed:
                    break;
                case CapabilityIpcMessageType.FlyoutSessionSnapshot:
                    break;
                default:
                    break;
            }
        }

        private void EchoSessionSnapshot(string moduleId)
        {
            // Presenter Show/Update Post flush on the UI queue. Echo after that work so
            // EffectivelyShowing matches the applied session, not the pre-flush snapshot.
            SynchronizationContext? ctx = SynchronizationContext.Current;
            if (ctx is not null)
            {
                ctx.Post(_ => SendSessionSnapshot(moduleId), null);
                return;
            }

            SendSessionSnapshot(moduleId);
        }

        private void SendSessionSnapshot(string moduleId)
        {
            ServerConnection? client;
            lock (_gate)
            {
                client = _client;
            }

            TesseraFlyoutSessionSnapshot snap = _presenter.GetSessionSnapshot(moduleId);
            client?.TrySend(new CapabilityIpcMessage(
                CapabilityIpcMessageType.FlyoutSessionSnapshot,
                ModuleId: moduleId,
                SessionSnapshot: TesseraFlyoutIpcSnapshotDto.From(moduleId, snap)));
        }

        private void OnPresenterTransientDismissed(string moduleId)
        {
            ServerConnection? client;
            lock (_gate)
            {
                client = _client;
            }

            client?.TrySend(new CapabilityIpcMessage(
                CapabilityIpcMessageType.TransientDismissed,
                ModuleId: moduleId));
            SendSessionSnapshot(moduleId);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _presenter.TransientDismissed -= OnPresenterTransientDismissed;
            _cts.Cancel();
            lock (_gate)
            {
                _client?.Dispose();
                _client = null;
            }

            try { _ = (_acceptLoop?.Wait(TimeSpan.FromSeconds(2))); } catch { /* ignore */ }
            _cts.Dispose();
        }

        private sealed class ServerConnection(
            PipeStream pipe,
            Action<CapabilityIpcMessage> onMessage,
            Action<Action> runOnUiThread) : IDisposable
        {
            private readonly PipeStream _pipe = pipe;
            private readonly Action<CapabilityIpcMessage> _onMessage = onMessage;
            private readonly Action<Action> _runOnUiThread = runOnUiThread;
            private readonly Lock _sendGate = new();
            private readonly CancellationTokenSource _cts = new();
            private Task? _readLoop;
            private bool _disposed;

            public void StartReadLoop()
            {
                _readLoop = Task.Run(ReadLoopAsync);
            }

            /// <summary>Completes when the peer has disconnected or the connection was disposed.</summary>
            public Task Completion => _readLoop ?? Task.CompletedTask;

            public void TrySend(CapabilityIpcMessage message)
            {
                if (_disposed)
                {
                    return;
                }

                lock (_sendGate)
                {
                    try
                    {
                        CapabilityIpcCodec.WriteMessageAsync(_pipe, message, _cts.Token)
                            .GetAwaiter().GetResult();
                    }
                    catch { /* client disconnected */ }
                }
            }

            private async Task ReadLoopAsync()
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        CapabilityIpcMessage? msg = await CapabilityIpcCodec.TryReadMessageAsync(_pipe, _cts.Token)
                            .ConfigureAwait(false);
                        if (msg is null)
                        {
                            break;
                        }

                        _runOnUiThread(() => _onMessage(msg));
                    }
                }
                catch (OperationCanceledException) { /* shutdown */ }
                catch { /* pipe closed */ }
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
                try { _ = (_readLoop?.Wait(TimeSpan.FromSeconds(2))); } catch { /* ignore */ }
                _cts.Dispose();
            }
        }
    }
}
