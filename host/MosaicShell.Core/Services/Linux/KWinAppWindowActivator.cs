using System.Diagnostics;
using MosaicShell.Core.Services.Kde;
using Tmds.DBus.Protocol;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>
    /// <see cref="IAppWindowActivator"/> on KDE Plasma: loads <see cref="KWinActivatePolicy.Script"/> into KWin, runs it, and
    /// unloads it. KWin runs a started script asynchronously, so the unload waits a moment. Without a bus or KWin scripting
    /// nothing happens.
    /// </summary>
    /// <param name="address">A bus address; null for the user's session bus, empty for none. Tests pass a private bus.</param>
    public sealed class KWinAppWindowActivator(string? address = null) : IAppWindowActivator
    {
        private static readonly TimeSpan RunWait = TimeSpan.FromMilliseconds(500);

        private readonly string? _address = address ?? DBusAddress.Session;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public async Task ActivateAsync(AppWindowTarget target)
        {
            if (string.IsNullOrEmpty(_address))
            {
                return;
            }

            string directory = Environment.GetEnvironmentVariable(Xdg.XdgBaseDirectories.RuntimeDirVariable) is { Length: > 0 } runtime
                ? runtime
                : Path.GetTempPath();
            string file = Path.Combine(directory, $"{KWinActivatePolicy.ScriptName}-{Environment.ProcessId}.js");
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                using DBusConnection connection = new(_address);
                await connection.ConnectAsync().ConfigureAwait(false);
                await File.WriteAllTextAsync(file, KWinActivatePolicy.Script(target)).ConfigureAwait(false);
                _ = await KWinScripting.UnloadAsync(connection, KWinActivatePolicy.ScriptName).ConfigureAwait(false);
                if (await KWinScripting.LoadAsync(connection, file, KWinActivatePolicy.ScriptName).ConfigureAwait(false) < 0)
                {
                    Debug.WriteLine("[ActivateWindow] KWin refused the script");
                    return;
                }

                await KWinScripting.StartAsync(connection).ConfigureAwait(false);
                await Task.Delay(RunWait).ConfigureAwait(false);
                _ = await KWinScripting.UnloadAsync(connection, KWinActivatePolicy.ScriptName).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is DBusErrorReplyException or DBusConnectionException or ObjectDisposedException
                or IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"[ActivateWindow] unavailable: {ex.Message}");
            }
            finally
            {
                try { File.Delete(file); }
                catch (IOException) { /* best effort */ }
                catch (UnauthorizedAccessException) { /* best effort */ }

                _ = _gate.Release();
            }
        }

        public void Dispose()
        {
            _gate.Dispose();
        }
    }
}
