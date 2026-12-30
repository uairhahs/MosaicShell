using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace MosaicShell.Core.Services.BrowserBridge
{
    public enum PairingSide
    {
        Grout = 0,
        MosaicShell = 1,
    }

    /// <summary>What a key exchange gives both sides: the code a person compares, the pairing's id, and its secret.</summary>
    public sealed record PairingAgreement(string Code, byte[] Id, byte[] Secret);

    /// <summary>
    /// The cryptography of Grout's docs/pairing.md, version 1. No messages and no storage here. Tests hold it to the same
    /// values as Grout's own code (Fixtures/pairing-v1.json, copied from Grout).
    /// </summary>
    public static class BrowserPairingCrypto
    {
        public const int PublicKeyBytes = 65;
        public const int NonceBytes = 32;
        public const int IdBytes = 16;

        private const int CoordinateBytes = 32;

        public static byte[] PublicKey(ECDiffieHellman own)
        {
            ECPoint point = own.ExportParameters(includePrivateParameters: false).Q;
            return [4, .. point.X!, .. point.Y!];
        }

        public static byte[] Commitment(byte[] groutPublic, byte[] nonce)
        {
            return SHA256.HashData([.. "grout pair v1 commit"u8, .. groutPublic, .. nonce]);
        }

        /// <summary>MosaicShell's half of the key exchange. Null when Grout's key is not a point on the curve.</summary>
        public static PairingAgreement? Agree(ECDiffieHellman own, byte[] groutPublic, byte[] nonce)
        {
            if (groutPublic.Length != PublicKeyBytes || groutPublic[0] != 4)
            {
                return null;
            }

            byte[] shared;
            try
            {
                using ECDiffieHellman peer = ECDiffieHellman.Create(new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    Q = new ECPoint { X = groutPublic[1..(1 + CoordinateBytes)], Y = groutPublic[(1 + CoordinateBytes)..] },
                });
                shared = own.DeriveKeyFromHash(peer.PublicKey, HashAlgorithmName.SHA256);
            }
            catch (Exception ex) when (ex is CryptographicException or PlatformNotSupportedException)
            {
                // Windows calls a point that is not on the curve a curve it does not support.
                return null;
            }

            byte[] transcript = [.. groutPublic, .. PublicKey(own), .. nonce];
            uint code = BinaryPrimitives.ReadUInt32BigEndian(Mac(shared, "grout pair v1 code", transcript)) % 1_000_000;
            return new PairingAgreement(
                code.ToString("D6", System.Globalization.CultureInfo.InvariantCulture),
                Mac(shared, "grout pair v1 id", transcript)[..IdBytes],
                Mac(shared, "grout pair v1 secret", transcript));
        }

        /// <summary>What a side sends once the person has confirmed there. Only Grout's names the pairing it replaces.</summary>
        public static byte[] Confirmation(byte[] secret, PairingSide side, byte[] replaces)
        {
            return side == PairingSide.Grout
                ? Mac(secret, "grout pair v1 ok grout", replaces)
                : Mac(secret, "grout pair v1 ok mosaicshell", []);
        }

        /// <summary>What both sides' proofs and frame keys are bound to.</summary>
        public static byte[] Session(byte[] id, byte[] groutNonce, byte[] mosaicShellNonce)
        {
            return [.. id, .. groutNonce, .. mosaicShellNonce];
        }

        public static byte[] Proof(byte[] secret, PairingSide side, byte[] session)
        {
            return Mac(secret, "grout auth v1 " + NameOf(side), session);
        }

        public static byte[] FrameKeyTo(byte[] secret, PairingSide side, byte[] session)
        {
            return Mac(secret, "grout session v1 to " + NameOf(side), session);
        }

        /// <summary>Compares without giving away, by how long it takes, where the two differ.</summary>
        public static bool Matches(byte[] expected, byte[] received)
        {
            return CryptographicOperations.FixedTimeEquals(expected, received);
        }

        private static string NameOf(PairingSide side)
        {
            return side == PairingSide.Grout ? "grout" : "mosaicshell";
        }

        private static byte[] Mac(byte[] key, string label, byte[] data)
        {
            byte[] input = [.. Encoding.ASCII.GetBytes(label), .. data];
            return HMACSHA256.HashData(key, input);
        }
    }

    /// <summary>
    /// One direction of a paired connection: AES-256-GCM with a counter for a nonce, so a frame opens only once and only in
    /// the order it was sealed. Not thread safe; each direction has one reader or writer.
    /// </summary>
    public sealed class BrowserFrameCipher(byte[] key) : IDisposable
    {
        public const int TagBytes = 16;

        private readonly AesGcm _aes = new(key, TagBytes);
        private ulong _count;

        public byte[] Seal(ReadOnlySpan<byte> plain)
        {
            byte[] frame = new byte[plain.Length + TagBytes];
            _aes.Encrypt(NextNonce(), plain, frame.AsSpan(0, plain.Length), frame.AsSpan(plain.Length));
            return frame;
        }

        /// <summary>Null when the frame was not sealed with this key, was changed, or is out of order.</summary>
        public byte[]? Open(ReadOnlySpan<byte> frame)
        {
            if (frame.Length < TagBytes)
            {
                return null;
            }

            byte[] plain = new byte[frame.Length - TagBytes];
            try
            {
                _aes.Decrypt(NextNonce(), frame[..plain.Length], frame[plain.Length..], plain);
                return plain;
            }
            catch (AuthenticationTagMismatchException)
            {
                return null;
            }
        }

        public void Dispose()
        {
            _aes.Dispose();
        }

        private byte[] NextNonce()
        {
            byte[] nonce = new byte[AesGcm.NonceByteSizes.MaxSize];
            BinaryPrimitives.WriteUInt64BigEndian(nonce.AsSpan(4), _count++);
            return nonce;
        }
    }
}
