using System.Security.Cryptography;
using System.Text.Json;

namespace MosaicShell.Core.Services.BrowserBridge
{
    /// <summary>Keeps bytes on this computer so that only the current user can read them.</summary>
    public interface IPairingVault
    {
        /// <summary>What was written last, or null when there is nothing readable.</summary>
        byte[]? Read();

        /// <summary>Throws when the bytes cannot be kept: a pairing that is not kept must not look finished.</summary>
        void Write(byte[] plain);
    }

    /// <summary>
    /// One browser profile paired with Grout. <paramref name="Replaces"/> is the pairing it had before, which goes once this
    /// one first connects, or empty.
    /// </summary>
    public sealed record PairedBrowser(string Id, byte[] Secret, string Browser, DateTimeOffset PairedAt, string Replaces);

    /// <summary>The browsers this user paired, by id. Safe from any thread.</summary>
    public sealed class BrowserPairings(IPairingVault vault)
    {
        private readonly Lock _gate = new();
        private List<PairedBrowser> _all = Load(vault);

        public IReadOnlyList<PairedBrowser> All
        {
            get
            {
                lock (_gate)
                {
                    return [.. _all];
                }
            }
        }

        public PairedBrowser? Find(string id)
        {
            lock (_gate)
            {
                return _all.Find(p => p.Id == id);
            }
        }

        public void Add(PairedBrowser browser)
        {
            lock (_gate)
            {
                Save([.. _all.Where(p => p.Id != browser.Id), browser]);
            }
        }

        public void Remove(string id)
        {
            lock (_gate)
            {
                Save([.. _all.Where(p => p.Id != id)]);
            }
        }

        /// <summary>A pairing has proved itself, so the one it replaced is done.</summary>
        public void Used(PairedBrowser browser)
        {
            if (browser.Replaces.Length == 0)
            {
                return;
            }

            lock (_gate)
            {
                Save([.. _all.Where(p => p.Id != browser.Replaces).Select(p => p.Id == browser.Id ? p with { Replaces = "" } : p)]);
            }
        }

        private void Save(List<PairedBrowser> next)
        {
            vault.Write(JsonSerializer.SerializeToUtf8Bytes(next));
            _all = next;
        }

        private static List<PairedBrowser> Load(IPairingVault vault)
        {
            try
            {
                return vault.Read() is { } plain ? JsonSerializer.Deserialize<List<PairedBrowser>>(plain) ?? [] : [];
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or CryptographicException)
            {
                // Unreadable is the same as gone: Grout asks to pair again.
                return [];
            }
        }
    }
}
