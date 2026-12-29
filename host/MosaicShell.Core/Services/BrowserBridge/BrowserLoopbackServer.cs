using System.Buffers.Text;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace MosaicShell.Core.Services.BrowserBridge
{
    /// <summary>
    /// Lets Grout reach a copy of MosaicShell that cannot register a native messaging host (the Store copy): a WebSocket on
    /// 127.0.0.1, as Grout's docs/pairing.md describes. Nothing reaches the <see cref="BrowserSessionHub"/> until the browser
    /// has proved that it was paired here, and everything after that is encrypted.
    /// </summary>
    public sealed class BrowserLoopbackServer : IBrowserPairing, IDisposable
    {
        /// <summary>The ports Grout looks on; the first free one is used. Never changed within version 1.</summary>
        public static readonly IReadOnlyList<int> DefaultPorts = [27316, 31954, 38461, 47616, 23719];

        /// <summary>Connections that have not proved themselves yet, at once.</summary>
        public const int MaxUnproven = 4;

        /// <summary>The longest message before a connection has proved itself.</summary>
        public const int MaxHandshakeBytes = 4096;

        public static readonly TimeSpan PortRetry = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan StepLimit = TimeSpan.FromSeconds(5);

        /// <summary>Grout tries again at least every 30 seconds, so one that was heard this recently still needs pairing.</summary>
        private static readonly TimeSpan UnknownFor = TimeSpan.FromSeconds(75);

        private readonly BrowserSessionHub _hub;
        private readonly BrowserPairings _pairings;
        private readonly BrowserPairingDesk _desk;
        private readonly TimeProvider _clock;
        private readonly IReadOnlyList<int> _ports;
        private readonly Func<TcpClient, bool>? _isOurs;
        private readonly CancellationTokenSource _stop = new();
        private readonly Lock _gate = new();
        private readonly HashSet<PairedConnection> _open = [];
        private (string Browser, DateTimeOffset At)? _unknown;
        private Task? _loop;
        private int _unproven;
        private bool _blocked;

        /// <remarks>
        /// <paramref name="isOurs"/> says whether a connection comes from this person's own programs. Others are closed
        /// unanswered: another person's Grout then goes on to the next port, and this person is not asked to pair a browser
        /// that is not theirs.
        /// </remarks>
        public BrowserLoopbackServer(
            BrowserSessionHub hub, BrowserPairings pairings, TimeProvider clock, IReadOnlyList<int>? ports = null, Func<TcpClient, bool>? isOurs = null)
        {
            _hub = hub;
            _pairings = pairings;
            _clock = clock;
            _desk = new BrowserPairingDesk(clock);
            _ports = ports ?? DefaultPorts;
            _isOurs = isOurs;
            _desk.Changed += (_, _) => Raise();
        }

        /// <summary>The port in use, or 0 while there is none.</summary>
        public int Port { get; private set; }

        public event EventHandler? PairingChanged;

        public BrowserPairingState Pairing
        {
            get
            {
                lock (_gate)
                {
                    HashSet<string> connected = [.. _open.Select(c => c.Id)];
                    bool lost = _unknown is { } u && _clock.GetUtcNow() - u.At < UnknownFor;
                    return new BrowserPairingState(
                        _desk.Step,
                        _desk.Code,
                        _blocked,
                        lost ? _unknown!.Value.Browser : null,
                        [.. _pairings.All.Select(p => new PairedBrowserInfo(p.Id, p.Browser, p.PairedAt, connected.Contains(p.Id)))]);
                }
            }
        }

        public void Start()
        {
            _loop ??= Task.Run(ListenAsync);
        }

        public void OpenPairing()
        {
            _desk.Open();
        }

        public void ConfirmPairing()
        {
            _desk.Confirm();
        }

        public void CancelPairing()
        {
            _desk.Cancel();
        }

        /// <summary>Removes a pairing and tells the browser, if it is connected, before letting it go.</summary>
        public void Forget(string id)
        {
            _pairings.Remove(id);
            foreach (PairedConnection connection in OpenWith(id))
            {
                connection.SendLast("""{"type":"forget"}"""u8.ToArray());
            }

            Raise();
        }

        public void Dispose()
        {
            if (_stop.IsCancellationRequested)
            {
                return;
            }

            _stop.Cancel();
            _desk.Dispose();
            try
            {
                _ = _loop?.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // The loop ends by cancellation.
            }
        }

        private PairedConnection[] OpenWith(string id)
        {
            lock (_gate)
            {
                return [.. _open.Where(c => c.Id == id)];
            }
        }

        private void Raise()
        {
            PairingChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task ListenAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    using TcpListener? listener = Listen();
                    if (listener is null)
                    {
                        await Task.Delay(PortRetry, _clock, _stop.Token).ConfigureAwait(false);
                        continue;
                    }

                    while (true)
                    {
                        TcpClient client = await listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                        _ = Task.Run(() => ServeAsync(client));
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (SocketException)
                {
                    // The listener broke; take a port again in a moment.
                    await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
                }
            }
        }

        private TcpListener? Listen()
        {
            foreach (int port in _ports)
            {
                TcpListener listener = new(IPAddress.Loopback, port);
                try
                {
                    if (OperatingSystem.IsWindows())
                    {
                        // Otherwise another program could listen on the same port beside us.
                        listener.ExclusiveAddressUse = true;
                    }

                    listener.Start();
                    Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    SetBlocked(false);
                    return listener;
                }
                catch (SocketException)
                {
                    listener.Dispose();
                }
            }

            Port = 0;
            SetBlocked(true);
            return null;
        }

        private void SetBlocked(bool blocked)
        {
            if (_blocked != blocked)
            {
                _blocked = blocked;
                Raise();
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using TcpClient owned = client;
            // Counts against the limit until it has proved itself or holds the one pairing attempt.
            bool counted = true;
            void Proven()
            {
                if (counted)
                {
                    counted = false;
                    _ = Interlocked.Decrement(ref _unproven);
                }
            }

            try
            {
                if (Interlocked.Increment(ref _unproven) > MaxUnproven || _isOurs?.Invoke(client) == false)
                {
                    return;
                }

                using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                limit.CancelAfter(StepLimit);
                if (await BrowserLoopbackHandshake.AcceptAsync(client.GetStream(), Port, limit.Token).ConfigureAwait(false) is { } accepted)
                {
                    using WebSocket socket = accepted.Socket;
                    await TalkAsync(new BrowserLine(socket), accepted.Browser, Proven).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or WebSocketException or OperationCanceledException
                or ObjectDisposedException or JsonException or FormatException or InvalidOperationException
                or CryptographicException or UnauthorizedAccessException)
            {
                // Whatever a connection does wrong costs it only itself.
            }
            finally
            {
                Proven();
            }
        }

        private async Task TalkAsync(BrowserLine line, string browser, Action proven)
        {
            JsonObject? message = await line.ReadAsync(StepLimit, _stop.Token).ConfigureAwait(false);
            if (TypeOf(message) == "pair-ask" && IsVersion1(message))
            {
                await line.WriteAsync(new JsonObject { ["type"] = "pair-state", ["open"] = _desk.IsOpen }, _stop.Token).ConfigureAwait(false);
                message = await line.ReadAsync(StepLimit, _stop.Token).ConfigureAwait(false);
            }

            if (!IsVersion1(message))
            {
                return;
            }

            if (TypeOf(message) == "pair-start" && _desk.TryBegin() is { } attempt)
            {
                proven();
                bool paired = false;
                try
                {
                    paired = await PairAsync(line, attempt, browser, Bytes(message, "commit", 32)).ConfigureAwait(false);
                }
                finally
                {
                    _desk.Finish(attempt, paired);
                }

                if (paired)
                {
                    // Grout closes when it has what it needs; closing first could take the last message with it.
                    _ = await line.ReadAsync(StepLimit, _stop.Token).ConfigureAwait(false);
                }
            }
            else if (TypeOf(message) == "auth-start")
            {
                await ConnectAsync(line, message!, browser, proven).ConfigureAwait(false);
            }
        }

        /// <summary>The key exchange, then both people's agreement. True once the pairing is kept.</summary>
        private async Task<bool> PairAsync(BrowserLine line, BrowserPairingDesk.Attempt attempt, string browser, byte[] commit)
        {
            using CancellationTokenSource ended = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, attempt.Ended);
            using ECDiffieHellman own = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            await line.WriteAsync(
                new JsonObject { ["type"] = "pair-key", ["pub"] = Base64Url.EncodeToString(BrowserPairingCrypto.PublicKey(own)) },
                ended.Token).ConfigureAwait(false);
            JsonObject? reveal = await line.ReadAsync(StepLimit, ended.Token).ConfigureAwait(false);
            if (TypeOf(reveal) != "pair-reveal")
            {
                return false;
            }

            byte[] pub = Bytes(reveal, "pub", BrowserPairingCrypto.PublicKeyBytes);
            byte[] nonce = Bytes(reveal, "nonce", BrowserPairingCrypto.NonceBytes);
            if (!BrowserPairingCrypto.Matches(BrowserPairingCrypto.Commitment(pub, nonce), commit)
                || BrowserPairingCrypto.Agree(own, pub, nonce) is not { } agreed)
            {
                return false;
            }

            _desk.Show(attempt, agreed.Code);
            Task<byte[]?> there = AgreementAsync(line, agreed.Secret, ended.Token);
            // Grout going away ends the attempt too, so its answer is watched while the person here decides.
            if (await Task.WhenAny(there, attempt.AgreedHere).ConfigureAwait(false) == there && await there.ConfigureAwait(false) is null)
            {
                return false;
            }

            await attempt.AgreedHere.WaitAsync(ended.Token).ConfigureAwait(false);
            JsonObject ok = new()
            {
                ["type"] = "pair-ok",
                ["mac"] = Base64Url.EncodeToString(BrowserPairingCrypto.Confirmation(agreed.Secret, PairingSide.MosaicShell, [])),
            };
            bool saidOk = false;
            if (!there.IsCompleted)
            {
                await line.WriteAsync(ok, ended.Token).ConfigureAwait(false);
                saidOk = true;
            }

            if (await there.ConfigureAwait(false) is not { } replaces)
            {
                return false;
            }

            _pairings.Add(new PairedBrowser(
                Base64Url.EncodeToString(agreed.Id), agreed.Secret, browser, _clock.GetUtcNow(), Base64Url.EncodeToString(replaces)));
            if (!saidOk)
            {
                // Kept before it is said, so Grout never holds a pairing that this side failed to keep.
                await line.WriteAsync(ok, ended.Token).ConfigureAwait(false);
            }

            lock (_gate)
            {
                _unknown = null;
            }

            return true;
        }

        /// <summary>Waits for the person's agreement in Grout. Gives the id of the pairing it replaces, or null without one.</summary>
        private static async Task<byte[]?> AgreementAsync(BrowserLine line, byte[] secret, CancellationToken ended)
        {
            while (true)
            {
                JsonObject? message = await line.ReadAsync(BrowserPairingDesk.OpenFor, ended).ConfigureAwait(false);
                if (TypeOf(message) == "pair-wait")
                {
                    continue;
                }

                if (TypeOf(message) != "pair-ok")
                {
                    return null;
                }

                byte[] replaces = Bytes(message, "replaces");
                return replaces.Length is 0 or BrowserPairingCrypto.IdBytes
                    && BrowserPairingCrypto.Matches(
                        BrowserPairingCrypto.Confirmation(secret, PairingSide.Grout, replaces), Bytes(message, "mac"))
                    ? replaces
                    : null;
            }
        }

        private async Task ConnectAsync(BrowserLine line, JsonObject start, string browser, Action proven)
        {
            byte[] id = Bytes(start, "id", BrowserPairingCrypto.IdBytes);
            byte[] theirNonce = Bytes(start, "nonce", BrowserPairingCrypto.NonceBytes);
            if (_pairings.Find(Base64Url.EncodeToString(id)) is not { } paired)
            {
                lock (_gate)
                {
                    _unknown = (browser, _clock.GetUtcNow());
                }

                Raise();
                await line.WriteAsync(new JsonObject { ["type"] = "unpaired" }, _stop.Token).ConfigureAwait(false);
                // Grout closes; closing first could take the answer with it.
                _ = await line.ReadAsync(StepLimit, _stop.Token).ConfigureAwait(false);
                return;
            }

            byte[] nonce = RandomNumberGenerator.GetBytes(BrowserPairingCrypto.NonceBytes);
            byte[] session = BrowserPairingCrypto.Session(id, theirNonce, nonce);
            await line.WriteAsync(
                new JsonObject
                {
                    ["type"] = "auth-challenge",
                    ["nonce"] = Base64Url.EncodeToString(nonce),
                    ["proof"] = Base64Url.EncodeToString(BrowserPairingCrypto.Proof(paired.Secret, PairingSide.MosaicShell, session)),
                },
                _stop.Token).ConfigureAwait(false);
            JsonObject? answer = await line.ReadAsync(StepLimit, _stop.Token).ConfigureAwait(false);
            if (TypeOf(answer) != "auth-proof"
                || !BrowserPairingCrypto.Matches(BrowserPairingCrypto.Proof(paired.Secret, PairingSide.Grout, session), Bytes(answer, "proof")))
            {
                return;
            }

            proven();
            _pairings.Used(paired);
            using PairedConnection connection = new(
                paired.Id,
                line,
                new BrowserFrameCipher(BrowserPairingCrypto.FrameKeyTo(paired.Secret, PairingSide.Grout, session)),
                new BrowserFrameCipher(BrowserPairingCrypto.FrameKeyTo(paired.Secret, PairingSide.MosaicShell, session)),
                _stop.Token);
            await RunAsync(connection).ConfigureAwait(false);
        }

        private async Task RunAsync(PairedConnection connection)
        {
            int id = _hub.Open(connection);
            if (id < 0)
            {
                return;
            }

            lock (_gate)
            {
                _ = _open.Add(connection);
                _unknown = null;
            }

            Task writer = connection.RunWriterAsync();
            try
            {
                // Forgotten between its proof and now.
                if (_pairings.Find(connection.Id) is null)
                {
                    return;
                }

                Raise();
                while (await connection.ReadAsync().ConfigureAwait(false) is { } plain)
                {
                    if (IsForget(plain))
                    {
                        _pairings.Remove(connection.Id);
                        return;
                    }

                    _hub.Receive(id, plain);
                }
            }
            finally
            {
                connection.Close();
                _hub.Close(id);
                lock (_gate)
                {
                    _ = _open.Remove(connection);
                }

                Raise();
                await writer.ConfigureAwait(false);
            }
        }

        private static bool IsForget(byte[] plain)
        {
            // The hub parses everything else, so only a message this short is worth a look here.
            return plain.Length <= 32 && TypeOf(JsonNode.Parse(plain) as JsonObject) == "forget";
        }

        private static string? TypeOf(JsonObject? message)
        {
            return message?["type"] is JsonValue value && value.TryGetValue(out string? type) ? type : null;
        }

        private static bool IsVersion1(JsonObject? message)
        {
            return message?["v"] is JsonValue value && value.TryGetValue(out int version) && version == 1;
        }

        /// <summary>A field's bytes. Throws <see cref="FormatException"/>, which ends the connection, when it is not what it should be.</summary>
        private static byte[] Bytes(JsonObject? message, string name, int? length = null)
        {
            byte[] bytes = message?[name] is JsonValue value && value.TryGetValue(out string? text)
                ? Base64Url.DecodeFromChars(text)
                : throw new FormatException(name);
            return length is null || bytes.Length == length ? bytes : throw new FormatException(name);
        }

        /// <summary>Whole messages over a WebSocket, with a size and a time limit on each.</summary>
        private sealed class BrowserLine(WebSocket socket)
        {
            public WebSocket Socket { get; } = socket;

            /// <summary>The next message of the wanted kind, or null when the connection closed or it was not that.</summary>
            public async Task<byte[]?> ReadBytesAsync(int max, WebSocketMessageType type, CancellationToken stop)
            {
                byte[] buffer = new byte[max];
                int length = 0;
                while (length < max)
                {
                    ValueWebSocketReceiveResult part = await Socket.ReceiveAsync(buffer.AsMemory(length), stop).ConfigureAwait(false);
                    length += part.Count;
                    if (part.MessageType != type)
                    {
                        return null;
                    }

                    if (part.EndOfMessage)
                    {
                        return buffer[..length];
                    }
                }

                return null;
            }

            public async Task<JsonObject?> ReadAsync(TimeSpan limit, CancellationToken stop)
            {
                using CancellationTokenSource timed = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timed.CancelAfter(limit);
                byte[]? bytes = await ReadBytesAsync(MaxHandshakeBytes + 1, WebSocketMessageType.Text, timed.Token).ConfigureAwait(false);
                return bytes is null ? null : JsonNode.Parse(bytes) as JsonObject;
            }

            public Task WriteAsync(JsonObject message, CancellationToken stop)
            {
                return Socket.SendAsync(
                    JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, WebSocketMessageFlags.EndOfMessage, stop).AsTask();
            }
        }

        /// <summary>A proven connection: the hub's end of it, with everything encrypted.</summary>
        private sealed class PairedConnection(
            string id, BrowserLine line, BrowserFrameCipher toGrout, BrowserFrameCipher fromGrout, CancellationToken stop)
            : IBrowserConnection, IDisposable
        {
            private const int OutboundQueueLength = 16;

            /// <summary>
            /// Messages wait here before they are encrypted. A full queue drops the oldest, which is only safe on this side of
            /// the cipher: a frame dropped after it would break the count.
            /// </summary>
            private readonly Channel<byte[]> _outbound = Channel.CreateBounded<byte[]>(
                new BoundedChannelOptions(OutboundQueueLength) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
            private readonly CancellationTokenSource _closed = CancellationTokenSource.CreateLinkedTokenSource(stop);

            public string Id { get; } = id;

            public void Send(byte[] payload)
            {
                _ = _outbound.Writer.TryWrite(payload);
            }

            /// <summary>Sends this and then closes.</summary>
            public void SendLast(byte[] payload)
            {
                Send(payload);
                _ = _outbound.Writer.TryComplete();
            }

            public void Close()
            {
                _ = _outbound.Writer.TryComplete();
                _closed.Cancel();
            }

            public async Task<byte[]?> ReadAsync()
            {
                byte[]? frame = await line.ReadBytesAsync(
                    BrowserProtocol.MaxMessageBytes + BrowserFrameCipher.TagBytes + 1, WebSocketMessageType.Binary, _closed.Token).ConfigureAwait(false);
                return frame is null ? null : fromGrout.Open(frame);
            }

            public async Task RunWriterAsync()
            {
                try
                {
                    await foreach (byte[] payload in _outbound.Reader.ReadAllAsync(_closed.Token).ConfigureAwait(false))
                    {
                        await line.Socket.SendAsync(
                            toGrout.Seal(payload), WebSocketMessageType.Binary, WebSocketMessageFlags.EndOfMessage, _closed.Token).ConfigureAwait(false);
                    }

                    await line.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, _closed.Token).ConfigureAwait(false);
                    // Grout closes in answer. One that does not is let go anyway.
                    _closed.CancelAfter(TimeSpan.FromSeconds(2));
                }
                catch (Exception ex) when (ex is IOException or WebSocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
                {
                    _closed.Cancel();
                }
            }

            public void Dispose()
            {
                toGrout.Dispose();
                fromGrout.Dispose();
                _closed.Dispose();
            }
        }
    }
}
