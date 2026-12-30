using System.Diagnostics;
using MosaicShell.Core.Services.Kde;
using Tmds.DBus.Protocol;

namespace MosaicShell.Core.Services.Linux
{
    /// <summary>
    /// <see cref="IAppWindowActivator"/> on KDE Plasma: loads <see cref="KWinActivatePolicy.Script"/> into KWin, runs it, and
    /// unloads it once it has said whether there was a window. Without a bus or KWin scripting nothing happens.
    /// </summary>
    /// <param name="address">A bus address; null for the user's session bus, empty for none. Tests pass a private bus.</param>
    public sealed class KWinAppWindowActivator(string? address = null) : IAppWindowActivator
    {
        private static readonly TimeSpan ReportWait = TimeSpan.FromMilliseconds(500);

        private readonly string? _address = address ?? DBusAddress.Session;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public async Task<bool> ActivateAsync(AppWindowTarget target)
        {
            if (string.IsNullOrEmpty(_address))
            {
                return false;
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
                ReportHandler report = new();
                connection.AddMethodHandler(report);
                await File.WriteAllTextAsync(file, KWinActivatePolicy.Script(target, connection.UniqueName ?? "")).ConfigureAwait(false);
                _ = await KWinScripting.UnloadAsync(connection, KWinActivatePolicy.ScriptName).ConfigureAwait(false);
                if (await KWinScripting.LoadAsync(connection, file, KWinActivatePolicy.ScriptName).ConfigureAwait(false) < 0)
                {
                    Debug.WriteLine("[ActivateWindow] KWin refused the script");
                    return false;
                }

                await KWinScripting.StartAsync(connection).ConfigureAwait(false);
                bool found = await Task.WhenAny(report.Found, Task.Delay(ReportWait)).ConfigureAwait(false) == report.Found
                    && await report.Found.ConfigureAwait(false);
                _ = await KWinScripting.UnloadAsync(connection, KWinActivatePolicy.ScriptName).ConfigureAwait(false);
                return found;
            }
            catch (Exception ex) when (ex is DBusErrorReplyException or DBusConnectionException or ObjectDisposedException
                or IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"[ActivateWindow] unavailable: {ex.Message}");
                return false;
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

        /// <summary>The object the script reports to.</summary>
        private sealed class ReportHandler : IPathMethodHandler
        {
            private readonly TaskCompletionSource<bool> _found = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task<bool> Found => _found.Task;
            public string Path => KWinActivatePolicy.ReportPath;
            public bool HandlesChildPaths => false;

            public ValueTask HandleMethodAsync(MethodContext context)
            {
                if (context.Request.MemberAsString != KWinActivatePolicy.ReportMethod)
                {
                    context.ReplyUnknownMethodError();
                    return ValueTask.CompletedTask;
                }

                _ = _found.TrySetResult(context.Request.GetBodyReader().ReadString() == KWinActivatePolicy.Found);
                using MessageWriter w = context.CreateReplyWriter(null);
                context.Reply(w.CreateMessage());
                return ValueTask.CompletedTask;
            }
        }
    }
}
