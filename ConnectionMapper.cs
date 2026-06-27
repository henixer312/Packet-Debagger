using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;

namespace HttpDebugger
{
    public class ConnectionInfo
    {
        public uint ProcessId { get; set; }
        public IPAddress LocalAddress { get; set; } = IPAddress.Any;
        public int LocalPort { get; set; }
        public IPAddress RemoteAddress { get; set; } = IPAddress.Any;
        public int RemotePort { get; set; }
        public string Protocol { get; set; } = "TCP";
    }

    public static class ConnectionMapper
    {
        private static Dictionary<ConnectionKey, ConnectionInfo> _connections = new();
        private static readonly object _lock = new();

        public struct ConnectionKey : IEquatable<ConnectionKey>
        {
            public string Protocol;
            public uint LocalAddr;
            public int LocalPort;
            public uint RemoteAddr;
            public int RemotePort;

            public bool Equals(ConnectionKey other)
            {
                return Protocol == other.Protocol &&
                       LocalAddr == other.LocalAddr &&
                       LocalPort == other.LocalPort &&
                       RemoteAddr == other.RemoteAddr &&
                       RemotePort == other.RemotePort;
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(Protocol, LocalAddr, LocalPort, RemoteAddr, RemotePort);
            }
        }

        public static void Refresh()
        {
            var newConnections = new Dictionary<ConnectionKey, ConnectionInfo>();

            try { RefreshTcpConnections(newConnections); } catch { }
            try { RefreshUdpConnections(newConnections); } catch { }

            _connections = newConnections;
        }

        private static void RefreshTcpConnections(Dictionary<ConnectionKey, ConnectionInfo> dict)
        {
            int bufferSize = 0;
            NativeMethods.GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, false,
                NativeMethods.AF_INET, NativeMethods.TCP_TABLE_OWNER_PID_ALL, 0);

            IntPtr tcpTablePtr = Marshal.AllocHGlobal(bufferSize);
            try
            {
                uint result = NativeMethods.GetExtendedTcpTable(tcpTablePtr, ref bufferSize, false,
                    NativeMethods.AF_INET, NativeMethods.TCP_TABLE_OWNER_PID_ALL, 0);

                if (result != 0) return;

                int numEntries = Marshal.ReadInt32(tcpTablePtr);
                IntPtr rowPtr = tcpTablePtr + 4;
                int rowSize = Marshal.SizeOf<NativeMethods.MIB_TCPROW_OWNER_PID>();

                for (int i = 0; i < numEntries; i++)
                {
                    var row = Marshal.PtrToStructure<NativeMethods.MIB_TCPROW_OWNER_PID>(rowPtr);

                    int localPort = ntohs((int)row.localPort);
                    int remotePort = ntohs((int)row.remotePort);

                    var conn = new ConnectionInfo
                    {
                        ProcessId = row.owningPid,
                        LocalAddress = new IPAddress(row.localAddr),
                        LocalPort = localPort,
                        RemoteAddress = new IPAddress(row.remoteAddr),
                        RemotePort = remotePort,
                        Protocol = "TCP"
                    };

                    var key = new ConnectionKey
                    {
                        Protocol = "TCP",
                        LocalAddr = row.localAddr,
                        LocalPort = localPort,
                        RemoteAddr = row.remoteAddr,
                        RemotePort = remotePort
                    };
                    dict[key] = conn;

                    var keyNoRemote = new ConnectionKey
                    {
                        Protocol = "TCP",
                        LocalAddr = row.localAddr,
                        LocalPort = localPort,
                        RemoteAddr = 0,
                        RemotePort = 0
                    };
                    if (!dict.ContainsKey(keyNoRemote))
                        dict[keyNoRemote] = conn;

                    rowPtr += rowSize;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(tcpTablePtr);
            }
        }

        private static void RefreshUdpConnections(Dictionary<ConnectionKey, ConnectionInfo> dict)
        {
            int bufferSize = 0;
            NativeMethods.GetExtendedUdpTable(IntPtr.Zero, ref bufferSize, false,
                NativeMethods.AF_INET, NativeMethods.UDP_TABLE_OWNER_PID, 0);

            IntPtr udpTablePtr = Marshal.AllocHGlobal(bufferSize);
            try
            {
                uint result = NativeMethods.GetExtendedUdpTable(udpTablePtr, ref bufferSize, false,
                    NativeMethods.AF_INET, NativeMethods.UDP_TABLE_OWNER_PID, 0);

                if (result != 0) return;

                int numEntries = Marshal.ReadInt32(udpTablePtr);
                IntPtr rowPtr = udpTablePtr + 4;
                int rowSize = Marshal.SizeOf<NativeMethods.MIB_UDPROW_OWNER_PID>();

                for (int i = 0; i < numEntries; i++)
                {
                    var row = Marshal.PtrToStructure<NativeMethods.MIB_UDPROW_OWNER_PID>(rowPtr);

                    int localPort = ntohs((int)row.localPort);

                    var conn = new ConnectionInfo
                    {
                        ProcessId = row.owningPid,
                        LocalAddress = new IPAddress(row.localAddr),
                        LocalPort = localPort,
                        Protocol = "UDP"
                    };

                    var key = new ConnectionKey
                    {
                        Protocol = "UDP",
                        LocalAddr = row.localAddr,
                        LocalPort = localPort,
                        RemoteAddr = 0,
                        RemotePort = 0
                    };

                    dict[key] = conn;
                    rowPtr += rowSize;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(udpTablePtr);
            }
        }

        private static int ntohs(int netshort)
        {
            return ((netshort & 0xFF) << 8) | ((netshort >> 8) & 0xFF);
        }

        public static ConnectionInfo? FindConnection(uint localAddr, int localPort, uint remoteAddr, int remotePort, string protocol)
        {
            var conns = _connections;

            var key = new ConnectionKey
            {
                Protocol = protocol,
                LocalAddr = localAddr,
                LocalPort = localPort,
                RemoteAddr = remoteAddr,
                RemotePort = remotePort
            };

            if (conns.TryGetValue(key, out var conn))
                return conn;

            var keyNoRemote = new ConnectionKey
            {
                Protocol = protocol,
                LocalAddr = localAddr,
                LocalPort = localPort,
                RemoteAddr = 0,
                RemotePort = 0
            };

            if (conns.TryGetValue(keyNoRemote, out conn))
                return conn;

            foreach (var kv in conns)
            {
                if (kv.Key.Protocol == protocol && kv.Key.LocalPort == localPort &&
                    (kv.Key.LocalAddr == localAddr || kv.Key.LocalAddr == 0))
                    return kv.Value;
            }

            return null;
        }
    }
}
