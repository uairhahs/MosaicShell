using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using MosaicShell.Core.Services.BrowserBridge;

namespace MosaicShell.Core.Tests
{
    /// <summary>
    /// MosaicShell's half of pairing against the values Grout's tests use too (made by Grout's
    /// scripts/make-pairing-vectors.py). If one side changes alone, its tests fail here or there.
    /// </summary>
    public class BrowserPairingCryptoTests
    {
        private static readonly JsonElement Vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            SourceTree.HostRoot, "MosaicShell.Core.Tests", "Fixtures", "pairing-v1.json"))).RootElement;

        private static byte[] Raw(JsonElement of, string name)
        {
            return Base64Url.DecodeFromChars(of.GetProperty(name).GetString());
        }

        private static ECDiffieHellman OwnKey(JsonElement pairing)
        {
            byte[] point = Raw(pairing, "mosaicshellPublic");
            return ECDiffieHellman.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                D = Raw(pairing, "mosaicshellPrivate"),
                Q = new ECPoint { X = point[1..33], Y = point[33..] },
            });
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Both_sides_agree_on_the_code_the_id_the_secret_and_the_confirmations(int index)
        {
            JsonElement v = Vectors.GetProperty("pairings")[index];
            using ECDiffieHellman own = OwnKey(v);

            _ = BrowserPairingCrypto.PublicKey(own).Should().Equal(Raw(v, "mosaicshellPublic"));
            _ = BrowserPairingCrypto.Commitment(Raw(v, "groutPublic"), Raw(v, "nonce")).Should().Equal(Raw(v, "commit"));

            PairingAgreement agreed = BrowserPairingCrypto.Agree(own, Raw(v, "groutPublic"), Raw(v, "nonce"))!;
            _ = agreed.Code.Should().Be(v.GetProperty("code").GetString());
            _ = agreed.Id.Should().Equal(Raw(v, "id"));
            _ = agreed.Secret.Should().Equal(Raw(v, "secret"));
            _ = BrowserPairingCrypto.Confirmation(agreed.Secret, PairingSide.Grout, Raw(v, "replaces"))
                .Should().Equal(Raw(v, "groutOk"));
            _ = BrowserPairingCrypto.Confirmation(agreed.Secret, PairingSide.MosaicShell, Raw(v, "replaces"))
                .Should().Equal(Raw(v, "mosaicshellOk"));
        }

        [Fact]
        public void A_key_that_is_not_on_the_curve_is_refused()
        {
            JsonElement v = Vectors.GetProperty("pairings")[0];
            using ECDiffieHellman own = OwnKey(v);

            _ = BrowserPairingCrypto.Agree(own, Raw(Vectors, "offCurvePublic"), Raw(v, "nonce")).Should().BeNull();
            _ = BrowserPairingCrypto.Agree(own, Raw(v, "groutPublic")[..64], Raw(v, "nonce")).Should().BeNull();
            _ = BrowserPairingCrypto.Agree(own, [], Raw(v, "nonce")).Should().BeNull();
        }

        [Fact]
        public void Proofs_and_frames_are_the_same_on_both_sides()
        {
            JsonElement s = Vectors.GetProperty("session");
            (byte[] secret, byte[] session) = Session();

            _ = BrowserPairingCrypto.Proof(secret, PairingSide.MosaicShell, session).Should().Equal(Raw(s, "mosaicshellProof"));
            _ = BrowserPairingCrypto.Proof(secret, PairingSide.Grout, session).Should().Equal(Raw(s, "groutProof"));
            _ = BrowserPairingCrypto.Matches(Raw(s, "groutProof"), Raw(s, "mosaicshellProof")).Should().BeFalse();
            _ = BrowserPairingCrypto.Matches(Raw(s, "groutProof"), Raw(s, "groutProof")).Should().BeTrue();

            using BrowserFrameCipher toGrout = new(BrowserPairingCrypto.FrameKeyTo(secret, PairingSide.Grout, session));
            foreach (JsonElement f in s.GetProperty("toGrout").EnumerateArray())
            {
                _ = toGrout.Seal(Encoding.UTF8.GetBytes(f.GetProperty("text").GetString()!)).Should().Equal(Raw(f, "frame"));
            }

            using BrowserFrameCipher fromGrout = new(BrowserPairingCrypto.FrameKeyTo(secret, PairingSide.MosaicShell, session));
            foreach (JsonElement f in s.GetProperty("toMosaicshell").EnumerateArray())
            {
                _ = Encoding.UTF8.GetString(fromGrout.Open(Raw(f, "frame"))!).Should().Be(f.GetProperty("text").GetString());
            }
        }

        [Fact]
        public void A_changed_repeated_short_or_out_of_order_frame_does_not_open()
        {
            JsonElement frames = Vectors.GetProperty("session").GetProperty("toMosaicshell");
            byte[] first = Raw(frames[0], "frame");
            byte[] changed = [.. first];
            changed[0] ^= 1;

            foreach (byte[] bad in new[] { changed, Raw(frames[1], "frame"), first[..15], [] })
            {
                using BrowserFrameCipher cipher = FromGrout();
                _ = cipher.Open(bad).Should().BeNull();
            }

            using BrowserFrameCipher repeated = FromGrout();
            _ = repeated.Open(first).Should().NotBeNull();
            _ = repeated.Open(first).Should().BeNull();
        }

        private static (byte[] Secret, byte[] Session) Session()
        {
            JsonElement v = Vectors.GetProperty("pairings")[0];
            JsonElement s = Vectors.GetProperty("session");
            return (Raw(v, "secret"), BrowserPairingCrypto.Session(Raw(v, "id"), Raw(s, "groutNonce"), Raw(s, "mosaicshellNonce")));
        }

        private static BrowserFrameCipher FromGrout()
        {
            (byte[] secret, byte[] session) = Session();
            return new BrowserFrameCipher(BrowserPairingCrypto.FrameKeyTo(secret, PairingSide.MosaicShell, session));
        }
    }
}
