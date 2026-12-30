using System.Buffers.Text;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using MosaicShell.Core.HubShell;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.BrowserBridge;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// The local connection a paired Grout uses, over real sockets on free ports. The browser's side here speaks the
    /// messages of Grout's docs/pairing.md; what matters is that nothing gets in, or stays, without both people's agreement.
    /// </summary>
    public sealed class BrowserLoopbackServerTests : IDisposable
    {
        private const string Hello = """{"type":"hello","protocol":1,"extensionVersion":"0.1.0","browser":"edge"}""";
        private const string Session = """{"type":"session","tabId":7,"windowId":1,"origin":"https://music.youtube.com","title":"Humid","playbackState":"playing","audible":true}""";
        private const string EdgeAgent = "Mozilla/5.0 Chrome/159.0.0.0 Safari/537.36 Edg/159.0.0.0";

        private readonly MemoryVault _vault = new();
        private readonly BrowserSessionHub _hub = new(TimeProvider.System);
        private readonly BrowserLoopbackServer _server;
        private readonly List<IDisposable> _disposables = [];

        public BrowserLoopbackServerTests()
        {
            _server = Start(0);
        }

        public void Dispose()
        {
            _disposables.Reverse();
            foreach (IDisposable d in _disposables)
            {
                d.Dispose();
            }
        }

        private BrowserLoopbackServer Start(params int[] ports)
        {
            BrowserLoopbackServer server = new(_hub, new BrowserPairings(_vault), TimeProvider.System, ports);
            _disposables.Add(server);
            server.Start();
            return server;
        }

        private sealed class MemoryVault : IPairingVault
        {
            public byte[]? Kept { get; set; }

            public bool Broken { get; set; }

            public byte[]? Read()
            {
                return Kept;
            }

            public void Write(byte[] plain)
            {
                Kept = Broken ? throw new IOException("full") : plain;
            }
        }

        private static async Task Until(Func<bool> condition, string what)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (!condition())
            {
                _ = clock.ElapsedMilliseconds.Should().BeLessThan(8000, what);
                await Task.Delay(10);
            }
        }

        private async Task<Browser> ConnectAsync(string? origin = null, string? host = null, string path = "/grout/v1")
        {
            await Until(() => _server.Port != 0, "listening");
            Browser browser = new();
            _disposables.Add(browser);
            await browser.ConnectAsync(_server.Port, origin ?? ("chrome-extension://" + NativeHostRegistration.WebStoreExtensionId), host, path);
            return browser;
        }

        /// <summary>Grout's side of the messages.</summary>
        private sealed class Browser : IDisposable
        {
            private readonly ClientWebSocket _socket = new();
            private readonly ECDiffieHellman _key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            private BrowserFrameCipher? _out;
            private BrowserFrameCipher? _in;

            public PairingAgreement? Agreed { get; private set; }

            public async Task ConnectAsync(int port, string origin, string? host, string path)
            {
                _socket.Options.SetRequestHeader("Origin", origin);
                _socket.Options.SetRequestHeader("User-Agent", EdgeAgent);
                if (host is not null)
                {
                    _socket.Options.SetRequestHeader("Host", host);
                }

                _socket.Options.AddSubProtocol("grout.v1");
                await _socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}{path}"), Limit());
            }

            private static CancellationToken Limit()
            {
                return new CancellationTokenSource(TimeSpan.FromSeconds(8)).Token;
            }

            public Task SendAsync(string json)
            {
                return _socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, Limit());
            }

            /// <summary>The next message, or null when the connection ended.</summary>
            public async Task<JsonObject?> ReadAsync()
            {
                byte[] buffer = new byte[8192];
                try
                {
                    WebSocketReceiveResult r = await _socket.ReceiveAsync(buffer, Limit());
                    return r.MessageType switch
                    {
                        WebSocketMessageType.Text => (JsonObject)JsonNode.Parse(buffer.AsSpan(0, r.Count))!,
                        WebSocketMessageType.Binary => (JsonObject)JsonNode.Parse(_in!.Open(buffer.AsSpan(0, r.Count))!)!,
                        _ => null,
                    };
                }
                catch (WebSocketException)
                {
                    return null;
                }
            }

            public async Task<bool> AskAsync()
            {
                await SendAsync("""{"type":"pair-ask","v":1}""");
                return (bool)(await ReadAsync())!["open"]!;
            }

            /// <summary>Up to where both sides show the code. <paramref name="honest"/> false reveals another nonce than committed.</summary>
            public async Task StartPairingAsync(bool honest = true)
            {
                byte[] pub = BrowserPairingCrypto.PublicKey(_key);
                byte[] nonce = RandomNumberGenerator.GetBytes(32);
                string commit = Base64Url.EncodeToString(BrowserPairingCrypto.Commitment(pub, nonce));
                await SendAsync($$"""{"type":"pair-start","v":1,"commit":"{{commit}}"}""");
                if (await ReadAsync() is not { } answer)
                {
                    return;
                }

                byte[] theirs = Base64Url.DecodeFromChars((string)answer["pub"]!);
                Agreed = AgreeAsGrout(pub, theirs, nonce);
                if (!honest)
                {
                    nonce[0] ^= 1;
                }

                await SendAsync($$"""{"type":"pair-reveal","pub":"{{Base64Url.EncodeToString(pub)}}","nonce":"{{Base64Url.EncodeToString(nonce)}}"}""");
            }

            private PairingAgreement AgreeAsGrout(byte[] pub, byte[] theirs, byte[] nonce)
            {
                using ECDiffieHellman peer = ECDiffieHellman.Create(new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    Q = new ECPoint { X = theirs[1..33], Y = theirs[33..] },
                });
                byte[] shared = _key.DeriveKeyFromHash(peer.PublicKey, HashAlgorithmName.SHA256);
                byte[] Mac(string label)
                {
                    byte[] input = [.. Encoding.ASCII.GetBytes(label), .. pub, .. theirs, .. nonce];
                    return HMACSHA256.HashData(shared, input);
                }

                uint code = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(Mac("grout pair v1 code")) % 1_000_000;
                return new PairingAgreement(
                    code.ToString("D6", System.Globalization.CultureInfo.InvariantCulture), Mac("grout pair v1 id")[..16], Mac("grout pair v1 secret"));
            }

            public Task AgreeAsync(byte[]? replaces = null, PairingSide side = PairingSide.Grout)
            {
                string mac = Base64Url.EncodeToString(BrowserPairingCrypto.Confirmation(Agreed!.Secret, side, replaces ?? []));
                return SendAsync($$"""{"type":"pair-ok","replaces":"{{Base64Url.EncodeToString(replaces ?? [])}}","mac":"{{mac}}"}""");
            }

            /// <summary>Proves the pairing both ways. Returns the first answer's type.</summary>
            public async Task<string?> AuthenticateAsync(PairingAgreement paired, bool honest = true)
            {
                byte[] nonce = RandomNumberGenerator.GetBytes(32);
                await SendAsync($$"""{"type":"auth-start","v":1,"id":"{{Base64Url.EncodeToString(paired.Id)}}","nonce":"{{Base64Url.EncodeToString(nonce)}}"}""");
                if (await ReadAsync() is not { } answer || (string)answer["type"]! != "auth-challenge")
                {
                    return "unpaired";
                }

                byte[] session = BrowserPairingCrypto.Session(paired.Id, nonce, Base64Url.DecodeFromChars((string)answer["nonce"]!));
                _ = Base64Url.DecodeFromChars((string)answer["proof"]!).Should()
                    .Equal(BrowserPairingCrypto.Proof(paired.Secret, PairingSide.MosaicShell, session));
                byte[] proof = BrowserPairingCrypto.Proof(paired.Secret, honest ? PairingSide.Grout : PairingSide.MosaicShell, session);
                _out = new BrowserFrameCipher(BrowserPairingCrypto.FrameKeyTo(paired.Secret, PairingSide.MosaicShell, session));
                _in = new BrowserFrameCipher(BrowserPairingCrypto.FrameKeyTo(paired.Secret, PairingSide.Grout, session));
                await SendAsync($$"""{"type":"auth-proof","proof":"{{Base64Url.EncodeToString(proof)}}"}""");
                return "auth-challenge";
            }

            public byte[] Seal(string json)
            {
                return _out!.Seal(Encoding.UTF8.GetBytes(json));
            }

            public Task SendFrameAsync(byte[] frame)
            {
                return _socket.SendAsync(frame, WebSocketMessageType.Binary, true, Limit());
            }

            public Task SendSecretlyAsync(string json)
            {
                return SendFrameAsync(Seal(json));
            }

            public void Dispose()
            {
                _socket.Dispose();
                _key.Dispose();
                _out?.Dispose();
                _in?.Dispose();
            }
        }

        private BrowserPairingStep Step => _server.Pairing.Step;

        private async Task<Browser> ComparingAsync()
        {
            _server.OpenPairing();
            Browser browser = await ConnectAsync();
            _ = (await browser.AskAsync()).Should().BeTrue();
            await browser.StartPairingAsync();
            await Until(() => Step == BrowserPairingStep.Compare, "the code is shown");
            return browser;
        }

        private async Task<PairingAgreement> PairAsync(byte[]? replaces = null)
        {
            using Browser browser = await ComparingAsync();
            _server.ConfirmPairing();
            await browser.AgreeAsync(replaces);
            _ = ((string)(await browser.ReadAsync())!["type"]!).Should().Be("pair-ok");
            await Until(() => _server.Pairing.Browsers.Any(b => b.Id == Base64Url.EncodeToString(browser.Agreed!.Id)), "the pairing is kept");
            browser.Dispose();
            await Until(() => Step == BrowserPairingStep.Closed, "pairing is over");
            return browser.Agreed!;
        }

        private async Task<Browser> ConnectedAsync(PairingAgreement paired)
        {
            Browser browser = await ConnectAsync();
            _ = await browser.AuthenticateAsync(paired);
            await browser.SendSecretlyAsync(Hello);
            _ = ((string)(await browser.ReadAsync())!["type"]!).Should().Be("resync");
            return browser;
        }

        [Theory]
        [InlineData("https://music.youtube.com", null, "/grout/v1")]
        [InlineData("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", null, "/grout/v1")]
        [InlineData(null, "evil.example", "/grout/v1")]
        [InlineData(null, null, "/")]
        public async Task A_web_page_another_extension_and_a_borrowed_name_are_turned_away(string? origin, string? host, string path)
        {
            Func<Task> connect = () => ConnectAsync(origin, host, path);

            _ = await connect.Should().ThrowAsync<WebSocketException>();
        }

        [Fact]
        public async Task Pairing_is_closed_until_a_person_opens_it()
        {
            Browser asks = await ConnectAsync();
            _ = (await asks.AskAsync()).Should().BeFalse();

            Browser starts = await ConnectAsync();
            await starts.StartPairingAsync();
            _ = starts.Agreed.Should().BeNull("the connection is closed without an answer");
            _ = Step.Should().Be(BrowserPairingStep.Closed);
        }

        [Fact]
        public async Task Both_sides_show_the_same_code_and_one_opening_takes_one_attempt()
        {
            Browser browser = await ComparingAsync();

            _ = _server.Pairing.Code.Should().Be(browser.Agreed!.Code);
            Browser second = await ConnectAsync();
            _ = (await second.AskAsync()).Should().BeFalse();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_pairing_is_kept_once_both_agreed_in_either_order(bool hereFirst)
        {
            Browser browser = await ComparingAsync();
            if (hereFirst)
            {
                _server.ConfirmPairing();
                _ = ((string)(await browser.ReadAsync())!["type"]!).Should().Be("pair-ok");
                _ = _vault.Kept.Should().BeNull("Grout has not agreed yet");
                await browser.AgreeAsync();
            }
            else
            {
                await browser.SendAsync("""{"type":"pair-wait"}""");
                await browser.AgreeAsync();
                await Task.Delay(150);
                _ = _vault.Kept.Should().BeNull("nobody has agreed here yet");
                _ = Step.Should().Be(BrowserPairingStep.Compare);
                _server.ConfirmPairing();
                _ = ((string)(await browser.ReadAsync())!["type"]!).Should().Be("pair-ok");
            }

            await Until(() => _server.Pairing.Browsers.Count == 1, "the pairing is kept");
            _ = _server.Pairing.Browsers[0].Browser.Should().Be("Microsoft Edge");
        }

        [Fact]
        public async Task Cancelling_or_leaving_keeps_nothing()
        {
            Browser cancelled = await ComparingAsync();
            await cancelled.AgreeAsync();
            _server.CancelPairing();
            _ = (await cancelled.ReadAsync()).Should().BeNull();
            _ = Step.Should().Be(BrowserPairingStep.Closed);

            Browser left = await ComparingAsync();
            _server.ConfirmPairing();
            left.Dispose();
            await Until(() => Step == BrowserPairingStep.Stopped, "Grout went away");
            _ = _vault.Kept.Should().BeNull();
        }

        [Fact]
        public async Task A_changed_key_or_a_false_agreement_ends_the_attempt()
        {
            _server.OpenPairing();
            Browser swapped = await ConnectAsync();
            await swapped.StartPairingAsync(honest: false);
            await Until(() => Step == BrowserPairingStep.Stopped, "the commitment does not hold");

            Browser liar = await ComparingAsync();
            _server.ConfirmPairing();
            await liar.AgreeAsync(side: PairingSide.MosaicShell);
            await Until(() => Step == BrowserPairingStep.Stopped, "the agreement is not Grout's");
            _ = _vault.Kept.Should().BeNull();
        }

        [Fact]
        public async Task A_pairing_that_cannot_be_stored_is_not_agreed_to()
        {
            _vault.Broken = true;
            Browser browser = await ComparingAsync();
            await browser.AgreeAsync();
            await Task.Delay(100);
            _server.ConfirmPairing();

            _ = (await browser.ReadAsync()).Should().BeNull();
            await Until(() => Step == BrowserPairingStep.Stopped, "nothing was kept");
        }

        [Fact]
        public async Task A_paired_browser_reports_and_gets_commands_and_survives_a_restart()
        {
            PairingAgreement paired = await PairAsync();
            Browser browser = await ConnectedAsync(paired);
            await browser.SendSecretlyAsync(Session);
            await Until(() => _hub.Sessions.Count == 1, "the tab is reported");
            _ = _server.Pairing.Browsers.Single().Connected.Should().BeTrue();

            _ = _hub.SendCommand(_hub.Sessions[0], BrowserCommandAction.Like).Should().BeTrue();
            _ = ((string)(await browser.ReadAsync())!["action"]!).Should().Be("like");

            _server.Dispose();
            BrowserLoopbackServer restarted = Start(0);
            await Until(() => restarted.Port != 0 && _hub.ConnectionCount == 0, "a new Host");
            using Browser again = new();
            await again.ConnectAsync(restarted.Port, "chrome-extension://" + NativeHostRegistration.WebStoreExtensionId, null, "/grout/v1");
            _ = (await again.AuthenticateAsync(paired)).Should().Be("auth-challenge");
        }

        [Fact]
        public async Task Without_a_proof_nothing_reaches_the_hub()
        {
            PairingAgreement paired = await PairAsync();

            Browser liar = await ConnectAsync();
            _ = await liar.AuthenticateAsync(paired, honest: false);
            _ = (await liar.ReadAsync()).Should().BeNull();

            Browser plain = await ConnectAsync();
            await plain.SendAsync(Hello);
            _ = (await plain.ReadAsync()).Should().BeNull();
            _ = _hub.ConnectionCount.Should().Be(0);
        }

        [Fact]
        public async Task A_repeated_message_ends_the_connection()
        {
            Browser browser = await ConnectedAsync(await PairAsync());
            byte[] frame = browser.Seal(Session);
            await browser.SendFrameAsync(frame);
            await Until(() => _hub.Sessions.Count == 1, "the first is fine");

            await browser.SendFrameAsync(frame);
            await Until(() => _hub.ConnectionCount == 0, "the second is not");
        }

        [Fact]
        public async Task An_unknown_pairing_is_said_to_be_unknown_and_Settings_says_which_browser()
        {
            Browser browser = await ConnectAsync();

            _ = (await browser.AuthenticateAsync(new PairingAgreement("", new byte[16], new byte[32]))).Should().Be("unpaired");
            _ = _server.Pairing.NeedsPairingAgain.Should().Be("Microsoft Edge");
        }

        [Fact]
        public async Task Another_persons_browser_is_turned_away_without_troubling_this_person()
        {
            bool ours = false;
            using BrowserLoopbackServer server = new(_hub, new BrowserPairings(new MemoryVault()), TimeProvider.System, [0], _ => ours);
            server.Start();
            server.OpenPairing();
            await Until(() => server.Port != 0, "listening");
            string grout = "chrome-extension://" + NativeHostRegistration.WebStoreExtensionId;

            using Browser theirs = new();
            _ = await FluentActions.Awaiting(() => theirs.ConnectAsync(server.Port, grout, null, "/grout/v1")).Should().ThrowAsync<WebSocketException>();
            _ = server.Pairing.NeedsPairingAgain.Should().BeNull();

            ours = true;
            using Browser mine = new();
            await mine.ConnectAsync(server.Port, grout, null, "/grout/v1");
            _ = (await mine.AskAsync()).Should().BeTrue();
        }

        [Fact]
        public async Task Pairing_again_keeps_the_old_pairing_until_the_new_one_connects()
        {
            PairingAgreement old = await PairAsync();
            PairingAgreement next = await PairAsync(replaces: old.Id);
            _ = _server.Pairing.Browsers.Should().HaveCount(2);

            _ = await ConnectedAsync(next);

            _ = _server.Pairing.Browsers.Single().Id.Should().Be(Base64Url.EncodeToString(next.Id));
        }

        [Fact]
        public async Task Forgetting_works_from_either_side()
        {
            PairingAgreement paired = await PairAsync();
            Browser told = await ConnectedAsync(paired);
            _server.Forget(Base64Url.EncodeToString(paired.Id));
            _ = ((string)(await told.ReadAsync())!["type"]!).Should().Be("forget");
            _ = _server.Pairing.Browsers.Should().BeEmpty();
            await Until(() => _hub.ConnectionCount == 0, "it is let go even when Grout does not close");

            Browser tells = await ConnectedAsync(await PairAsync());
            await tells.SendSecretlyAsync("""{"type":"forget"}""");
            await Until(() => _server.Pairing.Browsers.Count == 0 && _hub.ConnectionCount == 0, "Grout forgot it");
        }

        [Fact]
        public async Task A_taken_port_is_skipped_and_Settings_says_when_all_are_taken()
        {
            using TcpListener other = new(IPAddress.Loopback, 0);
            other.Start();
            int taken = ((IPEndPoint)other.LocalEndpoint).Port;

            BrowserLoopbackServer moved = Start(taken, 0);
            await Until(() => moved.Port != 0, "the next port is used");
            _ = moved.Port.Should().NotBe(taken);

            BrowserLoopbackServer blocked = Start(taken);
            await Until(() => blocked.Pairing.PortsBusy, "none is free");
        }

        [Fact]
        public async Task Silent_connections_cannot_pile_up()
        {
            await Until(() => _server.Port != 0, "listening");
            List<TcpClient> silent = [];
            for (int i = 0; i < BrowserLoopbackServer.MaxUnproven; i++)
            {
                TcpClient client = new();
                _disposables.Add(client);
                silent.Add(client);
                await client.ConnectAsync(IPAddress.Loopback, _server.Port);
            }

            await Task.Delay(100);
            using TcpClient extra = new();
            await extra.ConnectAsync(IPAddress.Loopback, _server.Port);
            _ = (await extra.GetStream().ReadAsync(new byte[1])).Should().Be(0, "it is closed at once");
            _ = (await silent[0].GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(8))).Should().Be(0, "and the silent ones after their time");
        }

        [Fact]
        public void The_ports_are_the_ones_Grout_looks_on()
        {
            using JsonDocument vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                SourceTree.HostRoot, "MosaicShell.Core.Tests", "Fixtures", "pairing-v1.json")));

            _ = BrowserLoopbackServer.DefaultPorts.Should().Equal(
                vectors.RootElement.GetProperty("ports").EnumerateArray().Select(p => p.GetInt32()));
        }

        [Theory]
        [InlineData(BrowserPairingStep.Closed, 0, GroutLight.Disconnected, "Grout is not paired.", "Pair Grout")]
        [InlineData(BrowserPairingStep.Closed, 1, GroutLight.Connected, "Grout is connected.", "Pair another browser")]
        [InlineData(BrowserPairingStep.Compare, 0, GroutLight.Waiting, "Do the codes match?", null)]
        [InlineData(BrowserPairingStep.Confirmed, 0, GroutLight.Waiting, "Waiting for Grout", null)]
        [InlineData(BrowserPairingStep.Stopped, 0, GroutLight.Disconnected, "Pairing stopped. Nothing was paired.", "Try again")]
        public void Settings_says_where_pairing_stands(BrowserPairingStep step, int connections, GroutLight light, string status, string? pair)
        {
            GroutSettingsView view = HubSettingsLayout.GroutView(connections, new BrowserPairingState(step, "021901", false, null, []));

            _ = view.Light.Should().Be(light);
            _ = view.Status.Should().Be(status);
            _ = view.PairLabel.Should().Be(pair);
            _ = view.Code.Should().Be((step is BrowserPairingStep.Compare or BrowserPairingStep.Confirmed) ? "021 901" : null);
            _ = view.CanConfirm.Should().Be(step == BrowserPairingStep.Compare);
        }

        [Fact]
        public void Native_messaging_needs_no_pairing()
        {
            GroutSettingsView view = HubSettingsLayout.GroutView(0, null);

            _ = view.PairLabel.Should().BeNull();
            _ = view.OffersInstall.Should().BeTrue();
            _ = view.Status.Should().Be(HubSettingsLayout.BrowserMediaStatus(0));
        }
    }

    /// <summary>The five minutes a pairing stays open, on a clock the test moves.</summary>
    public class BrowserPairingDeskTests
    {
        private sealed class ManualClock : TimeProvider
        {
            private TimerCallback? _due;

            public TimeSpan? Asked { get; private set; }

            public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                (_due, Asked) = (callback, dueTime);
                return new Nothing();
            }

            public void RunOut()
            {
                _due!(null);
            }

            private sealed class Nothing : ITimer
            {
                public bool Change(TimeSpan dueTime, TimeSpan period)
                {
                    return true;
                }

                public void Dispose()
                {
                }

                public ValueTask DisposeAsync()
                {
                    return ValueTask.CompletedTask;
                }
            }
        }

        [Fact]
        public void Running_out_of_time_ends_the_attempt()
        {
            ManualClock clock = new();
            using BrowserPairingDesk desk = new(clock);
            desk.Open();
            BrowserPairingDesk.Attempt attempt = desk.TryBegin()!;
            desk.Show(attempt, "123456");

            clock.RunOut();

            _ = clock.Asked.Should().Be(TimeSpan.FromMinutes(5));
            _ = desk.Step.Should().Be(BrowserPairingStep.Stopped);
            _ = desk.Code.Should().BeNull();
            _ = SpinWait.SpinUntil(() => attempt.Ended.IsCancellationRequested, 2000).Should().BeTrue();
        }

        [Fact]
        public void A_finished_attempt_cannot_change_the_next_one()
        {
            using BrowserPairingDesk desk = new(new ManualClock());
            desk.Open();
            BrowserPairingDesk.Attempt old = desk.TryBegin()!;
            desk.Open();

            desk.Show(old, "123456");
            desk.Finish(old, paired: true);
            desk.Confirm();

            _ = desk.Step.Should().Be(BrowserPairingStep.Waiting);
            _ = desk.IsOpen.Should().BeTrue();
        }
    }
}
