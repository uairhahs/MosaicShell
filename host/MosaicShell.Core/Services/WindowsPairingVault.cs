using System.Security.Cryptography;
using MosaicShell.Core.Services.BrowserBridge;

namespace MosaicShell.Core.Services
{
    /// <summary>Grout's pairings in a file that Windows encrypts for this account (DPAPI).</summary>
    public sealed class WindowsPairingVault(string path) : IPairingVault
    {
        public byte[]? Read()
        {
            return File.Exists(path) ? ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser) : null;
        }

        public void Write(byte[] plain)
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Replaced in one step, so a crash leaves the old file and not half of a new one.
            string next = path + ".new";
            File.WriteAllBytes(next, ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
            File.Move(next, path, overwrite: true);
        }
    }
}
