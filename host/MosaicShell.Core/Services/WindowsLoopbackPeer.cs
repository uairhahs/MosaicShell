#if WINDOWS
using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Whether the program at the other end of a connection on 127.0.0.1 runs in this person's Windows session. The whole
    /// computer shares the ports, so another person's browser can knock here on its way to their own MosaicShell.
    /// </summary>
    internal static class WindowsLoopbackPeer
    {
        private const int AddressFamilyIPv4 = 2;
        private const int OwnerPidConnections = 4;
        private const int InsufficientBuffer = 122;
        private const int RowBytes = 24;

        /// <summary>
        /// False only when the other end is known to be in another session. This saves the person a puzzling message; what
        /// keeps others out is the pairing, so an end that cannot be found is let through to prove itself.
        /// </summary>
        public static bool IsInThisSession(TcpClient client)
        {
            return client.Client.RemoteEndPoint is not IPEndPoint there
                || client.Client.LocalEndPoint is not IPEndPoint here
                || OwnerOf(there.Port, here.Port) is not { } owner
                || SessionOf((int)owner) is not { } theirs
                || theirs == SessionOf(Environment.ProcessId);
        }

        /// <summary>
        /// Read from the system's process list: ProcessIdToSessionId needs access to the process, which Windows refuses for
        /// another person's, the very case this is for.
        /// </summary>
        private static int? SessionOf(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return process.SessionId;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
            {
                return null;
            }
        }

        /// <summary>The process whose connection goes from one local port to the other.</summary>
        private static uint? OwnerOf(int from, int to)
        {
            int size = 0;
            byte[] table = [];
            // The table can grow between asking for its size and reading it.
            for (int tries = 0; tries < 4; tries++)
            {
                int result = GetExtendedTcpTable(table, ref size, false, AddressFamilyIPv4, OwnerPidConnections, 0);
                if (result == InsufficientBuffer)
                {
                    table = new byte[size + (16 * RowBytes)];
                    size = table.Length;
                    continue;
                }

                return result == 0 && table.Length >= 4 ? Find(table, from, to) : null;
            }

            return null;
        }

        private static uint? Find(ReadOnlySpan<byte> table, int from, int to)
        {
            int rows = BinaryPrimitives.ReadInt32LittleEndian(table);
            for (int i = 0; i < rows; i++)
            {
                // State, local address, local port, remote address, remote port, process; ports are in network order.
                ReadOnlySpan<byte> row = table.Slice(4 + (i * RowBytes), RowBytes);
                if (BinaryPrimitives.ReadUInt16BigEndian(row[8..]) == from && BinaryPrimitives.ReadUInt16BigEndian(row[16..]) == to)
                {
                    return BinaryPrimitives.ReadUInt32LittleEndian(row[20..]);
                }
            }

            return null;
        }

        [DllImport("iphlpapi.dll")]
        private static extern int GetExtendedTcpTable(
            [Out] byte[] table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int addressFamily, int tableClass, int reserved);
    }
}
#endif
