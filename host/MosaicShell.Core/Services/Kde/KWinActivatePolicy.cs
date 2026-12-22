using System.Text.Json;

namespace MosaicShell.Core.Services.Kde
{
    /// <summary>
    /// The one-shot KWin script that brings an app's window to the front. The Host is an XWayland client and may not raise a
    /// Wayland window itself; KWin may. Kept pure so it is tested on every OS.
    /// </summary>
    public static class KWinActivatePolicy
    {
        /// <summary>Stable, so the Host can unload the copy the last activation left loaded.</summary>
        public const string ScriptName = "mosaicshell-activate-window";

        /// <summary>
        /// Windows of the process first, else of the app id. Among them the topmost whose caption has the track's title (a
        /// browser with several windows), else the topmost. The values are JSON literals: a title comes from a web page.
        /// </summary>
        public static string Script(AppWindowTarget target)
        {
            return $$"""
                // MosaicShell: brings the playing app's window to the front once, then does nothing.
                (function () {
                    var pid = {{target.ProcessId ?? 0}};
                    var app = {{Literal(target.AppId?.ToLowerInvariant())}};
                    var title = {{Literal(target.Title)}};
                    var windows = workspace.stackingOrder.filter(function (w) { return w.normalWindow; });
                    var own = windows.filter(function (w) { return pid > 0 && w.pid === pid; });
                    if (own.length === 0 && app !== "") {
                        own = windows.filter(function (w) {
                            return String(w.desktopFileName).toLowerCase() === app || String(w.resourceClass).toLowerCase() === app;
                        });
                    }

                    var titled = own.filter(function (w) { return title !== "" && String(w.caption).indexOf(title) >= 0; });
                    var pick = (titled.length > 0 ? titled : own).pop();
                    if (pick) {
                        pick.minimized = false;
                        workspace.activeWindow = pick;
                    }
                })();
                """;
        }

        private static string Literal(string? value)
        {
            return JsonSerializer.Serialize(value ?? "");
        }
    }
}
