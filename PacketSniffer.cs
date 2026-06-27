using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HttpDebugger
{
    public class CapturedPacket
    {
        public int Index { get; set; }
        public DateTime Timestamp { get; set; }
        public string Protocol { get; set; } = "";
        public string SourceIP { get; set; } = "";
        public int SourcePort { get; set; }
        public string DestinationIP { get; set; } = "";
        public int DestinationPort { get; set; }
        public int Length { get; set; }
        public string Info { get; set; } = "";
        public uint ProcessId { get; set; }
        public string ProcessName { get; set; } = "";
        public byte[] RawData { get; set; } = Array.Empty<byte>();
    }

    public class PacketSniffer : IDisposable
    {
        private Socket? _rawSocket;
        private CancellationTokenSource? _cts;
        private Task? _captureTask;
        private Task? _refreshTask;
        private uint _targetPid;
        private int _packetIndex;
        private readonly byte[] _buffer = new byte[65535];

        public event Action<CapturedPacket>? PacketCaptured;
        public event Action<string>? ErrorOccurred;
        public event Action<int, int>? StatsUpdated;
        public bool IsCapturing { get; private set; }
        private int _totalPackets;
        private int _matchedPackets;

        public PacketSniffer() { }

        public void StartCapture(uint pid)
        {
            if (IsCapturing) return;

            _targetPid = pid;
            _packetIndex = 0;
            _totalPackets = 0;
            _matchedPackets = 0;
            _cts = new CancellationTokenSource();

            try
            {
                IPAddress localIP = GetLocalIPAddress();

                _rawSocket = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.IP);
                _rawSocket.Bind(new IPEndPoint(localIP, 0));
                _rawSocket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.HeaderIncluded, true);

                byte[] optionIn = new byte[] { 1, 0, 0, 0 };
                _rawSocket.IOControl(IOControlCode.ReceiveAll, optionIn, null);

                IsCapturing = true;

                ConnectionMapper.Refresh();
                _captureTask = Task.Run(() => CaptureLoop(_cts.Token));
                _refreshTask = Task.Run(() => RefreshLoop(_cts.Token));
            }
            catch (Exception ex)
            {
                IsCapturing = false;
                ErrorOccurred?.Invoke($"Ошибка запуска захвата: {ex.Message}");
            }
        }

        public void StopCapture()
        {
            if (!IsCapturing) return;

            _cts?.Cancel();
            IsCapturing = false;

            try { _rawSocket?.Close(); } catch { }
            _rawSocket = null;

            try { _captureTask?.Wait(3000); } catch { }
            try { _refreshTask?.Wait(3000); } catch { }
        }

        private static IPAddress GetLocalIPAddress()
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                socket.Connect("8.8.8.8", 80);
                if (socket.LocalEndPoint is IPEndPoint ep)
                    return ep.Address;
            }
            catch { }

            foreach (var iface in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (iface.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up)
                    continue;
                if (iface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                    continue;

                var props = iface.GetIPProperties();
                foreach (var addr in props.UnicastAddresses)
                {
                    if (addr.Address.AddressFamily == AddressFamily.InterNetwork && !addr.Address.Equals(IPAddress.Loopback))
                        return addr.Address;
                }
            }

            return IPAddress.Loopback;
        }

        private void RefreshLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    ConnectionMapper.Refresh();
                    Thread.Sleep(500);
                }
                catch { }
            }
        }

        private void CaptureLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_rawSocket == null) break;

                    int bytesRead = _rawSocket.Receive(_buffer, 0, _buffer.Length, SocketFlags.None);
                    if (bytesRead > 0)
                    {
                        Interlocked.Increment(ref _totalPackets);
                        ProcessPacket(_buffer, bytesRead);
                    }
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.Interrupted)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (!token.IsCancellationRequested)
                        Thread.Sleep(1);
                }
                catch (Exception ex)
                {
                    if (!token.IsCancellationRequested)
                    {
                        ErrorOccurred?.Invoke($"Ошибка захвата: {ex.Message}");
                        Thread.Sleep(10);
                    }
                }
            }
        }

        private void ProcessPacket(byte[] data, int length)
        {
            if (length < 20) return;

            byte versionIHL = data[0];
            int ipVersion = (versionIHL >> 4) & 0x0F;
            if (ipVersion != 4) return;

            int ihl = (versionIHL & 0x0F) * 4;
            if (ihl < 20 || ihl > length) return;

            byte protocolByte = data[9];

            uint srcAddr = BitConverter.ToUInt32(data, 12);
            uint dstAddr = BitConverter.ToUInt32(data, 16);

            string srcIP = new IPAddress(srcAddr).ToString();
            string dstIP = new IPAddress(dstAddr).ToString();

            int srcPort = 0;
            int dstPort = 0;
            string protocol = "IP";
            string info = "";

            switch (protocolByte)
            {
                case 6:
                    protocol = "TCP";
                    if (length >= ihl + 4)
                    {
                        srcPort = (data[ihl] << 8) | data[ihl + 1];
                        dstPort = (data[ihl + 2] << 8) | data[ihl + 3];
                        int tcpDataOffset = ihl + (((data[ihl + 12] >> 4) & 0x0F) * 4);
                        int tcpPayloadLen = length - tcpDataOffset;
                        info = GetTcpInfo(data, length, ihl, srcPort, dstPort);
                        if (tcpPayloadLen > 0)
                        {
                            string payloadType = DetectPayloadType(data, tcpDataOffset, tcpPayloadLen);
                            info += $" | {payloadType}";
                        }
                    }
                    break;

                case 17:
                    protocol = "UDP";
                    if (length >= ihl + 4)
                    {
                        srcPort = (data[ihl] << 8) | data[ihl + 1];
                        dstPort = (data[ihl + 2] << 8) | data[ihl + 3];
                        int udpPayloadLen = length - ihl - 8;
                        info = $"UDP {udpPayloadLen} bytes";
                        string dnsInfo = TryParseDns(data, ihl + 8, length, srcPort, dstPort);
                        if (!string.IsNullOrEmpty(dnsInfo))
                            info = dnsInfo;
                        else if (udpPayloadLen > 0)
                        {
                            string payloadType = DetectPayloadType(data, ihl + 8, udpPayloadLen);
                            info += $" | {payloadType}";
                        }
                    }
                    break;

                case 1:
                    protocol = "ICMP";
                    info = GetIcmpInfo(data, ihl, length);
                    break;

                default:
                    info = $"Protocol ID: {protocolByte}";
                    break;
            }

            var conn = ConnectionMapper.FindConnection(srcAddr, srcPort, dstAddr, dstPort, protocol);
            if (conn == null)
                conn = ConnectionMapper.FindConnection(dstAddr, dstPort, srcAddr, srcPort, protocol);
            uint pid = conn?.ProcessId ?? 0;

            if (pid != _targetPid) return;

            Interlocked.Increment(ref _matchedPackets);
            StatsUpdated?.Invoke(_totalPackets, _matchedPackets);

            string processName = "";
            if (pid > 0)
            {
                try
                {
                    var proc = System.Diagnostics.Process.GetProcessById((int)pid);
                    processName = proc.ProcessName;
                }
                catch { processName = "PID:" + pid; }
            }

            var packet = new CapturedPacket
            {
                Index = Interlocked.Increment(ref _packetIndex),
                Timestamp = DateTime.Now,
                Protocol = protocol,
                SourceIP = srcIP,
                SourcePort = srcPort,
                DestinationIP = dstIP,
                DestinationPort = dstPort,
                Length = length,
                Info = info,
                ProcessId = pid,
                ProcessName = processName,
                RawData = new byte[length]
            };
            Array.Copy(data, packet.RawData, length);

            PacketCaptured?.Invoke(packet);
        }

        private string GetTcpInfo(byte[] data, int length, int ihl, int srcPort, int dstPort)
        {
            if (length < ihl + 20) return "TCP (truncated)";

            byte flags = data[ihl + 13];
            var f = new List<string>();
            if ((flags & 0x02) != 0) f.Add("SYN");
            if ((flags & 0x10) != 0) f.Add("ACK");
            if ((flags & 0x01) != 0) f.Add("FIN");
            if ((flags & 0x04) != 0) f.Add("RST");
            if ((flags & 0x08) != 0) f.Add("PSH");
            if ((flags & 0x20) != 0) f.Add("URG");

            int seq = BitConverter.ToInt32(data, ihl + 4);
            int ack = BitConverter.ToInt32(data, ihl + 8);
            int window = (data[ihl + 14] << 8) | data[ihl + 15];
            int tcpPayloadLen = length - ihl - ((data[ihl + 12] >> 4) & 0x0F) * 4;

            return $"TCP [{string.Join("|", f)}] Seq={seq} Ack={ack} Win={window} Len={tcpPayloadLen}";
        }

        private string GetIcmpInfo(byte[] data, int ihl, int length)
        {
            if (length < ihl + 2) return "ICMP";

            byte type = data[ihl];
            byte code = data[ihl + 1];

            string typeName = type switch
            {
                0 => "Echo Reply",
                3 => code switch
                {
                    0 => "Net Unreachable",
                    1 => "Host Unreachable",
                    2 => "Protocol Unreachable",
                    3 => "Port Unreachable",
                    _ => $"Dest Unreachable (code {code})"
                },
                8 => "Echo Request",
                11 => "Time Exceeded",
                _ => $"Type {type}"
            };

            return $"ICMP [{typeName}]";
        }

        private string TryParseHttp(byte[] data, int httpStart, int totalLength)
        {
            if (httpStart >= totalLength) return "";
            int httpLen = totalLength - httpStart;
            if (httpLen < 4) return "";

            try
            {
                string text = Encoding.ASCII.GetString(data, httpStart, Math.Min(httpLen, 4096));

                string[] methods = { "GET ", "POST ", "PUT ", "DELETE ", "HEAD ", "OPTIONS ", "PATCH ", "CONNECT " };
                foreach (var method in methods)
                {
                    if (text.StartsWith(method, StringComparison.OrdinalIgnoreCase))
                    {
                        int lineEnd = text.IndexOf("\r\n");
                        string requestLine = lineEnd > 0 ? text.Substring(0, lineEnd) : text.Trim();
                        return $"HTTP {requestLine}";
                    }
                }

                if (text.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase))
                {
                    int lineEnd = text.IndexOf("\r\n");
                    string statusLine = lineEnd > 0 ? text.Substring(0, lineEnd) : text.Trim();
                    return $"HTTP {statusLine}";
                }

                return "";
            }
            catch { return ""; }
        }

        private string TryParseDns(byte[] data, int dnsStart, int totalLength, int srcPort, int dstPort)
        {
            if (dstPort != 53 && srcPort != 53) return "";
            if (dnsStart + 12 > totalLength) return "";

            try
            {
                ushort flags = (ushort)((data[dnsStart + 2] << 8) | data[dnsStart + 3]);
                bool isResponse = (flags & 0x8000) != 0;
                int anCount = (data[dnsStart + 6] << 8) | data[dnsStart + 7];

                int offset = dnsStart + 12;
                var parts = new List<string>();

                while (offset < totalLength)
                {
                    int labelLen = data[offset];
                    offset++;
                    if (labelLen == 0) break;
                    if (offset + labelLen > totalLength) break;
                    parts.Add(Encoding.ASCII.GetString(data, offset, labelLen));
                    offset += labelLen;
                }

                string queryName = parts.Count > 0 ? string.Join(".", parts) : "<root>";
                string direction = isResponse ? "Resp" : "Query";
                return $"DNS {direction} {queryName} (ans:{anCount})";
            }
            catch { return "DNS"; }
        }

        public static string FormatPacketDetails(CapturedPacket packet)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== Packet #{packet.Index} ===");
            sb.AppendLine($"Time:      {packet.Timestamp:yyyy-MM-dd HH:mm:ss.fff}");
            sb.AppendLine($"Protocol:  {packet.Protocol}");
            sb.AppendLine($"Length:    {packet.Length} bytes");
            sb.AppendLine($"Process:   {packet.ProcessName} (PID: {packet.ProcessId})");
            sb.AppendLine();
            sb.AppendLine($"Source:      {packet.SourceIP}:{packet.SourcePort}");
            sb.AppendLine($"Destination: {packet.DestinationIP}:{packet.DestinationPort}");
            sb.AppendLine();

            if (packet.Protocol == "TCP" && packet.RawData.Length >= 34)
            {
                int ihl = (packet.RawData[0] & 0x0F) * 4;
                byte flags = packet.RawData[ihl + 13];
                sb.AppendLine($"TCP Flags: {FormatTcpFlags(flags)}");
                sb.AppendLine($"Seq: {BitConverter.ToInt32(packet.RawData, ihl + 4)}");
                sb.AppendLine($"Ack: {BitConverter.ToInt32(packet.RawData, ihl + 8)}");
                sb.AppendLine($"Window: {(packet.RawData[ihl + 14] << 8) | packet.RawData[ihl + 15]}");
                sb.AppendLine();
            }

            string appData = ExtractHttpData(packet);
            if (!string.IsNullOrEmpty(appData))
            {
                sb.AppendLine("═══════════════════════════════════════════");
                sb.AppendLine("  Application Layer");
                sb.AppendLine("═══════════════════════════════════════════");
                sb.AppendLine(appData);
                sb.AppendLine();
            }

            string hex = GetPayloadHex(packet);
            if (!string.IsNullOrEmpty(hex))
            {
                sb.AppendLine("═══════════════════════════════════════════");
                sb.AppendLine("  Hex Dump");
                sb.AppendLine("═══════════════════════════════════════════");
                sb.AppendLine(hex);
            }

            return sb.ToString();
        }

        private static string FormatTcpFlags(byte flags)
        {
            var f = new List<string>();
            if ((flags & 0x01) != 0) f.Add("FIN");
            if ((flags & 0x02) != 0) f.Add("SYN");
            if ((flags & 0x04) != 0) f.Add("RST");
            if ((flags & 0x08) != 0) f.Add("PSH");
            if ((flags & 0x10) != 0) f.Add("ACK");
            if ((flags & 0x20) != 0) f.Add("URG");
            return string.Join("|", f);
        }

        private static int FindPayloadStart(byte[] rawData)
        {
            if (rawData.Length < 20) return -1;
            byte proto = rawData[9];
            int ihl = (rawData[0] & 0x0F) * 4;

            if (proto == 6 && rawData.Length >= ihl + 20)
                return ihl + ((rawData[ihl + 12] >> 4) & 0x0F) * 4;
            else if (proto == 17 && rawData.Length >= ihl + 8)
                return ihl + 8;
            return -1;
        }

        private static string DetectPayloadType(byte[] data, int offset, int length)
        {
            if (length < 2) return "Raw Data";

            byte b0 = data[offset];
            byte b1 = length > 1 ? data[offset + 1] : (byte)0;
            byte b2 = length > 2 ? data[offset + 2] : (byte)0;
            byte b3 = length > 3 ? data[offset + 3] : (byte)0;

            if (b0 == 0x16 && b1 == 0x03 && (b2 == 0x00 || b2 == 0x01 || b2 == 0x02 || b2 == 0x03))
            {
                string ver = b2 switch { 0x00 => "SSL 3.0", 0x01 => "TLS 1.0", 0x02 => "TLS 1.1", 0x03 => "TLS 1.2", _ => "TLS" };
                return $"TLS Handshake ({ver})";
            }

            if (b0 == 0x14 && b1 == 0x03 && b2 == 0x03)
                return "TLS Change Cipher Spec";

            if (b0 == 0x15 && b1 == 0x03 && b2 == 0x03)
                return "TLS Alert (encrypted)";

            if (b0 == 0x17 && b1 == 0x03 && (b2 == 0x00 || b2 == 0x01 || b2 == 0x02 || b2 == 0x03))
            {
                int contentLen = (b3 << 8) | (length > 4 ? data[offset + 4] : (byte)0);
                return $"TLS Application Data (encrypted, {contentLen} bytes)";
            }

            if (b0 == 0x16 && b1 == 0x03 && b2 == 0x03 && length > 5)
            {
                byte hsType = data[offset + 5];
                string hsName = hsType switch
                {
                    1 => "ClientHello",
                    2 => "ServerHello",
                    4 => "NewSessionTicket",
                    8 => "EncryptedExtensions",
                    11 => "Certificate",
                    12 => "ServerKeyExchange",
                    14 => "ServerHelloDone",
                    16 => "ClientKeyExchange",
                    _ => $"Type({hsType})"
                };
                return $"TLS Handshake — {hsName}";
            }

            if (b0 == 0x53 && b1 == 0x53 && b2 == 0x48 && b3 == 0x2D)
                return "SSH Protocol";

            if (b0 == 'G' && b1 == 'I' && b2 == 'T')
                return "Git Protocol";

            if (b0 == 0x16 && b1 == 0x03)
                return "TLS Record (encrypted)";

            string ascii = "";
            try
            {
                int checkLen = Math.Min(length, 64);
                var sb = new StringBuilder();
                for (int i = 0; i < checkLen; i++)
                {
                    byte ch = data[offset + i];
                    sb.Append(ch >= 0x20 && ch < 0x7F ? (char)ch : '.');
                }
                ascii = sb.ToString();
            }
            catch { }

            bool hasText = false;
            int printableCount = 0;
            int check = Math.Min(length, 100);
            for (int i = 0; i < check; i++)
            {
                byte ch = data[offset + i];
                if (ch >= 0x20 && ch < 0x7F) printableCount++;
            }
            if (check > 0 && (double)printableCount / check > 0.8) hasText = true;

            if (hasText)
            {
                try
                {
                    string text = Encoding.UTF8.GetString(data, offset, Math.Min(length, 4096));
                    if (text.StartsWith("GET ") || text.StartsWith("POST ") || text.StartsWith("PUT ") ||
                        text.StartsWith("DELETE ") || text.StartsWith("HEAD ") || text.StartsWith("HTTP/"))
                        return "HTTP (plaintext)";
                    if (text[0] == '{' || text[0] == '[')
                        return "JSON";
                    if (text.StartsWith("<?xml") || text.StartsWith("<html") || text.StartsWith("<!DOCTYPE"))
                        return "XML/HTML";
                    return "Text Data";
                }
                catch { }
            }

            return "Raw Binary Data";
        }

        private static string ExtractHttpData(CapturedPacket packet)
        {
            if (packet.RawData.Length < 20) return "";
            int payloadStart = FindPayloadStart(packet.RawData);
            if (payloadStart < 0 || payloadStart >= packet.RawData.Length) return "";

            int payloadLen = packet.RawData.Length - payloadStart;
            if (payloadLen <= 0) return "";

            string payloadType = DetectPayloadType(packet.RawData, payloadStart, payloadLen);
            var sb = new StringBuilder();

            sb.AppendLine($"Payload Type: {payloadType}");
            sb.AppendLine($"Payload Size: {payloadLen} bytes");

            try
            {
                string text = Encoding.UTF8.GetString(packet.RawData, payloadStart,
                    Math.Min(payloadLen, packet.RawData.Length - payloadStart));

                string[] httpMethods = { "GET ", "POST ", "PUT ", "DELETE ", "HEAD ", "OPTIONS ", "PATCH ", "CONNECT " };
                bool isHttp = text.StartsWith("HTTP/");
                if (!isHttp)
                    foreach (var m in httpMethods)
                        if (text.StartsWith(m, StringComparison.OrdinalIgnoreCase)) { isHttp = true; break; }

                if (isHttp)
                {
                    sb.AppendLine();
                    int headerEnd = text.IndexOf("\r\n\r\n");
                    if (headerEnd > 0)
                    {
                        string headers = text.Substring(0, headerEnd);
                        string body = text.Substring(headerEnd + 4);
                        sb.AppendLine("=== HTTP Headers ===");
                        sb.AppendLine(headers);
                        if (!string.IsNullOrEmpty(body))
                        {
                            sb.AppendLine();
                            sb.AppendLine("=== HTTP Body ===");
                            sb.AppendLine(body.Substring(0, Math.Min(body.Length, 3000)));
                        }
                    }
                    else
                    {
                        sb.AppendLine("=== HTTP Data ===");
                        sb.AppendLine(text.Substring(0, Math.Min(text.Length, 3000)));
                    }
                    return sb.ToString();
                }

                if (text.Length > 0 && (text[0] == '{' || text[0] == '['))
                {
                    sb.AppendLine();
                    sb.AppendLine("=== JSON Data ===");
                    sb.AppendLine(text.Substring(0, Math.Min(text.Length, 3000)));
                    return sb.ToString();
                }

                if (text.Length > 0 && (text.StartsWith("<?xml") || text.StartsWith("<html") || text.StartsWith("<!DOCTYPE")))
                {
                    sb.AppendLine();
                    sb.AppendLine("=== XML/HTML Data ===");
                    sb.AppendLine(text.Substring(0, Math.Min(text.Length, 3000)));
                    return sb.ToString();
                }

                if (payloadType.Contains("encrypted") || payloadType.Contains("TLS") || payloadType.Contains("SSH"))
                {
                    sb.AppendLine();
                    sb.AppendLine("=== Encrypted Content ===");
                    sb.AppendLine("Данные зашифрованы. Расшифровка требует ключей сессии.");
                    sb.AppendLine("Для расшифровки HTTPS используйте SSLKEYLOGFILE.");
                }
            }
            catch { }

            return sb.ToString();
        }

        private static string GetPayloadHex(CapturedPacket packet)
        {
            if (packet.RawData.Length < 20) return "";
            int payloadStart = FindPayloadStart(packet.RawData);
            if (payloadStart < 0 || payloadStart >= packet.RawData.Length) return "";

            int payloadLen = packet.RawData.Length - payloadStart;
            if (payloadLen <= 0) return "";

            var sb = new StringBuilder();
            int max = Math.Min(payloadLen, 1024);

            sb.AppendLine("Offset    Hex                                                             ASCII");
            sb.AppendLine("--------  --------------------------------------------------------------  ----------------");

            for (int i = 0; i < max; i += 16)
            {
                sb.Append($"{i:X8}  ");

                var hexPart = new StringBuilder();
                var asciiPart = new StringBuilder();

                for (int j = 0; j < 16; j++)
                {
                    if (i + j < max)
                    {
                        byte b = packet.RawData[payloadStart + i + j];
                        hexPart.Append($"{b:X2} ");
                        asciiPart.Append(b >= 0x20 && b < 0x7F ? (char)b : '.');
                    }
                    else
                    {
                        hexPart.Append("   ");
                        asciiPart.Append(' ');
                    }

                    if (j == 7) hexPart.Append(' ');
                }

                sb.Append(hexPart.ToString().PadRight(50));
                sb.Append(' ');
                sb.Append(asciiPart);
                sb.AppendLine();
            }

            if (payloadLen > max)
                sb.AppendLine($"... +{payloadLen - max} more bytes");

            return sb.ToString();
        }

        public void Dispose()
        {
            StopCapture();
            _cts?.Dispose();
        }
    }
}
