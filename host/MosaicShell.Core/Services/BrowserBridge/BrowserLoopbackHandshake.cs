using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace MosaicShell.Core.Services.BrowserBridge
{
    /// <summary>
    /// The HTTP request that opens a local connection. Only Grout's own origin and this exact address are let in, which
    /// keeps out web pages (they cannot choose their Origin), other extensions, and a site whose name was made to point at
    /// this computer. A program can write any header; pairing is what stops that.
    /// </summary>
    public static class BrowserLoopbackHandshake
    {
        public const string Path = "/grout/v1";
        public const string SubProtocol = "grout.v1";
        public const int MaxRequestBytes = 8192;

        /// <summary>Null when the request may not become a connection.</summary>
        public static BrowserLoopbackRequest? Parse(string request, int port)
        {
            string[] lines = request.Split("\r\n");
            ILookup<string, string> headers = lines.Skip(1)
                .Select(l => l.Split(':', 2))
                .Where(p => p.Length == 2)
                .ToLookup(p => p[0].Trim(), p => p[1].Trim(), StringComparer.OrdinalIgnoreCase);
            string? One(string name)
            {
                return headers[name].Count() == 1 ? headers[name].First() : null;
            }

            return lines[0] == $"GET {Path} HTTP/1.1"
                && One("Host") == $"127.0.0.1:{port}"
                && NativeHostRegistration.AllowedExtensionIds.Any(id => One("Origin") == "chrome-extension://" + id)
                && string.Equals(One("Upgrade"), "websocket", StringComparison.OrdinalIgnoreCase)
                && One("Sec-WebSocket-Version") == "13"
                && One("Sec-WebSocket-Protocol") == SubProtocol
                && One("Sec-WebSocket-Key") is { } key
                    ? new BrowserLoopbackRequest(key, BrowserNameFrom(One("User-Agent")))
                    : null;
        }

        /// <summary>A name for the list in Settings. Every other Chromium browser presents itself as Chrome.</summary>
        public static string BrowserNameFrom(string? userAgent)
        {
            return userAgent?.Contains(" Edg/", StringComparison.Ordinal) == true ? "Microsoft Edge" : "Google Chrome";
        }

        /// <summary>Reads the request and answers it. Null when it was refused, or did not come in time.</summary>
        public static async Task<(WebSocket Socket, string Browser)?> AcceptAsync(Stream stream, int port, CancellationToken stop)
        {
            byte[] buffer = new byte[MaxRequestBytes];
            int length = 0;
            while (!buffer.AsSpan(0, length).EndsWith("\r\n\r\n"u8))
            {
                int read = length == buffer.Length ? 0 : await stream.ReadAsync(buffer.AsMemory(length), stop).ConfigureAwait(false);
                if (read == 0)
                {
                    return null;
                }

                length += read;
            }

            if (Parse(Encoding.ASCII.GetString(buffer, 0, length - 4), port) is not { } request)
            {
                await stream.WriteAsync(
                    "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), stop).ConfigureAwait(false);
                return null;
            }

            // RFC 6455 fixes SHA-1 here; it proves nothing and protects nothing.
            string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(request.Key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await stream.WriteAsync(
                Encoding.ASCII.GetBytes(
                    "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                    + $"Sec-WebSocket-Accept: {accept}\r\nSec-WebSocket-Protocol: {SubProtocol}\r\n\r\n"),
                stop).ConfigureAwait(false);
            WebSocket socket = WebSocket.CreateFromStream(
                stream, new WebSocketCreationOptions { IsServer = true, SubProtocol = SubProtocol, KeepAliveInterval = TimeSpan.Zero });
            return (socket, request.Browser);
        }
    }

    public sealed record BrowserLoopbackRequest(string Key, string Browser);
}
