using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace HttpDebugger
{
    public partial class MainForm : Form
    {
        private PacketSniffer? _sniffer;
        private string? _selectedFilePath;
        private uint _targetPid;
        private readonly List<CapturedPacket> _packets = new();
        private readonly object _packetsLock = new();
        private System.Windows.Forms.Timer? _refreshTimer;
        private volatile bool _needsRefresh;
        private int _selectedPacketIndex = -1;
        private bool _isCapturing;

        private readonly HashSet<string> _selectedProtos = new() { "All" };
        private readonly string[] _protoItems = { "All", "TCP", "UDP", "ICMP", "HTTP" };

        private RichTextBox? _hexTab;
        private RichTextBox? _responseTab;
        private RichTextBox? _rawTab;
        private RichTextBox? _timingTab;
        private RichTextBox? _tlsTab;

        public MainForm()
        {
            InitializeComponent();
            SetupListView();
            SetupTabs();
            SetupEvents();
            SetupProtoFilter();
        }

        private void SetupListView()
        {
            listViewPackets.VirtualMode = true;
            listViewPackets.RetrieveVirtualItem += ListViewPackets_RetrieveVirtualItem;
            listViewPackets.SelectedIndexChanged += ListViewPackets_SelectedIndexChanged;
            listViewPackets.Font = new Font("Segoe UI", 9F);
        }

        private void ListViewPackets_RetrieveVirtualItem(object? sender, RetrieveVirtualItemEventArgs e)
        {
            lock (_packetsLock)
            {
                if (e.ItemIndex < 0 || e.ItemIndex >= _packets.Count) return;
                var p = _packets[e.ItemIndex];

                string src = $"{p.SourceIP}:{p.SourcePort}";
                string dst = $"{p.DestinationIP}:{p.DestinationPort}";

                var item = new ListViewItem(p.Index.ToString());
                item.SubItems.Add(p.Timestamp.ToString("HH:mm:ss.fff"));
                item.SubItems.Add(p.Protocol);
                item.SubItems.Add(src);
                item.SubItems.Add(dst);
                item.SubItems.Add(p.Length.ToString());
                item.SubItems.Add(p.Info);

                item.ForeColor = p.Protocol switch
                {
                    "TCP" => Color.FromArgb(0, 100, 200),
                    "UDP" => Color.FromArgb(0, 150, 80),
                    "ICMP" => Color.FromArgb(200, 120, 0),
                    _ => Color.Black
                };

                e.Item = item;
            }
        }

        private void ListViewPackets_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (listViewPackets.SelectedIndices.Count == 0) return;
            int idx = listViewPackets.SelectedIndices[0];

            lock (_packetsLock)
            {
                if (idx < 0 || idx >= _packets.Count) return;
                _selectedPacketIndex = idx;
                ShowPacketDetails(_packets[idx]);
            }
        }

        private void SetupTabs()
        {
            _hexTab = CreateTabRichTextBox(tabPage1, Color.White, Color.Black);
            _responseTab = CreateTabRichTextBox(tabPage2, Color.White, Color.Black);
            _rawTab = CreateTabRichTextBox(tabPage3, Color.White, Color.Black);
            _timingTab = CreateTabRichTextBox(tabPage4, Color.White, Color.Black);
            _tlsTab = CreateTabRichTextBox(tabPage5, Color.White, Color.Black);
        }

        private RichTextBox CreateTabRichTextBox(TabPage page, Color back, Color fore)
        {
            var rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = back,
                ForeColor = fore,
                Font = new Font("Consolas", 9.5F),
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Both,
                WordWrap = false
            };
            page.Controls.Add(rtb);
            return rtb;
        }

        private void SetupProtoFilter()
        {
            comboBox1.Items.Clear();
            comboBox1.Items.AddRange(_protoItems);
            comboBox1.SelectedIndex = 0;
            comboBox1.SelectedIndexChanged += ComboBox1_SelectedIndexChanged;
        }

        private void ComboBox1_SelectedIndexChanged(object? sender, EventArgs e)
        {
            string? selected = comboBox1.SelectedItem?.ToString();
            _selectedProtos.Clear();
            if (string.IsNullOrEmpty(selected) || selected == "All")
                _selectedProtos.Add("All");
            else
                _selectedProtos.Add(selected);
            _needsRefresh = true;
        }

        private void SetupEvents()
        {
            button1.Click += Button1_Click;
            button2.Click += Button2_Click;
            this.FormClosing += MainForm_FormClosing;
        }

        private void Button1_Click(object? sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Select executable file",
                Filter = "Executables (*.exe)|*.exe|All files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                _selectedFilePath = dialog.FileName;
                textBox1.Text = _selectedFilePath;
            }
        }

        private void Button2_Click(object? sender, EventArgs e)
        {
            if (_isCapturing)
                StopCapture();
            else
                StartCapture();
        }

        private void StartCapture()
        {
            if (string.IsNullOrEmpty(_selectedFilePath) || !File.Exists(_selectedFilePath))
            {
                MessageBox.Show("Please select a valid file.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string fileName = Path.GetFileNameWithoutExtension(_selectedFilePath);
            _targetPid = FindProcessByName(fileName);

            if (_targetPid == 0)
            {
                try
                {
                    var proc = Process.Start(_selectedFilePath);
                    if (proc != null)
                        _targetPid = (uint)proc.Id;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to launch:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            if (_targetPid == 0)
            {
                _targetPid = FindProcessByName(fileName);
                if (_targetPid == 0)
                {
                    MessageBox.Show($"Process \"{fileName}\" not found.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            try
            {
                _sniffer = new PacketSniffer();
                _sniffer.PacketCaptured += OnPacketCaptured;
                _sniffer.ErrorOccurred += OnSnifferError;
                _sniffer.StartCapture(_targetPid);

                _isCapturing = true;
                button2.Text = "Stop";
                button1.Enabled = false;
                comboBox1.Enabled = false;

                _refreshTimer = new System.Windows.Forms.Timer { Interval = 250 };
                _refreshTimer.Tick += RefreshTimer_Tick;
                _refreshTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void StopCapture()
        {
            _sniffer?.StopCapture();
            _refreshTimer?.Stop();
            _refreshTimer?.Dispose();
            _refreshTimer = null;

            _isCapturing = false;
            button2.Text = "Start";
            button1.Enabled = true;
            comboBox1.Enabled = true;
        }

        private void OnPacketCaptured(CapturedPacket packet)
        {
            lock (_packetsLock) { _packets.Add(packet); }
            _needsRefresh = true;
        }

        private void OnSnifferError(string error)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action<string>(OnSnifferError), error);
                return;
            }
        }

        private void RefreshTimer_Tick(object? sender, EventArgs e)
        {
            if (!_needsRefresh) return;
            _needsRefresh = false;

            lock (_packetsLock)
            {
                int count = _packets.Count;
                listViewPackets.VirtualListSize = count;
                if (count > 0)
                {
                    try { listViewPackets.EnsureVisible(count - 1); } catch { }
                }
            }
        }

        private void ShowPacketDetails(CapturedPacket packet)
        {
            if (_hexTab != null) _hexTab.Text = FormatHexDump(packet);
            if (_responseTab != null) _responseTab.Text = FormatResponse(packet);
            if (_rawTab != null) _rawTab.Text = FormatRaw(packet);
            if (_timingTab != null) _timingTab.Text = FormatTiming(packet);
            if (_tlsTab != null) _tlsTab.Text = FormatTlsInfo(packet);
        }

        private string FormatHexDump(CapturedPacket packet)
        {
            int payloadStart = FindPayloadStart(packet.RawData);
            if (payloadStart < 0) return "No data";

            int payloadLen = packet.RawData.Length - payloadStart;
            if (payloadLen <= 0) return "No data";

            var sb = new StringBuilder();
            int max = Math.Min(payloadLen, 1024);

            sb.AppendLine("Offset    Hex                                                             ASCII");
            sb.AppendLine("--------  --------------------------------------------------------------  ----------------");

            for (int i = 0; i < max; i += 16)
            {
                sb.Append($"{i:X8}  ");
                var hex = new StringBuilder();
                var ascii = new StringBuilder();

                for (int j = 0; j < 16; j++)
                {
                    if (i + j < max)
                    {
                        byte b = packet.RawData[payloadStart + i + j];
                        hex.Append($"{b:X2} ");
                        ascii.Append(b >= 0x20 && b < 0x7F ? (char)b : '.');
                    }
                    else
                    {
                        hex.Append("   ");
                        ascii.Append(' ');
                    }
                    if (j == 7) hex.Append(' ');
                }

                sb.Append(hex.ToString().PadRight(50));
                sb.Append(' ');
                sb.Append(ascii);
                sb.AppendLine();
            }

            if (payloadLen > max)
                sb.AppendLine($"\n... +{payloadLen - max} bytes");

            return sb.ToString();
        }

        private string FormatResponse(CapturedPacket packet)
        {
            int payloadStart = FindPayloadStart(packet.RawData);
            if (payloadStart < 0) return "No payload data";

            int payloadLen = packet.RawData.Length - payloadStart;
            if (payloadLen <= 0) return "No payload data";

            string text;
            try
            {
                text = Encoding.UTF8.GetString(packet.RawData, payloadStart,
                    Math.Min(payloadLen, packet.RawData.Length - payloadStart));
            }
            catch { return "Cannot decode payload as text"; }

            var sb = new StringBuilder();

            string[] httpMethods = { "GET ", "POST ", "PUT ", "DELETE ", "HEAD ", "OPTIONS ", "PATCH ", "CONNECT " };
            bool isHttp = text.StartsWith("HTTP/");
            if (!isHttp)
                foreach (var m in httpMethods)
                    if (text.StartsWith(m, StringComparison.OrdinalIgnoreCase)) { isHttp = true; break; }

            if (isHttp)
            {
                int lineEnd = text.IndexOf("\r\n");
                string firstLine = lineEnd > 0 ? text.Substring(0, lineEnd) : text.Trim();

                sb.AppendLine(text.StartsWith("HTTP/") ? "=== HTTP Response ===" : "=== HTTP Request ===");
                sb.AppendLine(firstLine);
                sb.AppendLine();

                int headerEnd = text.IndexOf("\r\n\r\n");
                if (headerEnd > 0)
                {
                    sb.AppendLine("--- Headers ---");
                    string[] headers = text.Substring(0, headerEnd).Split(new[] { "\r\n" }, StringSplitOptions.None);
                    foreach (var h in headers)
                        sb.AppendLine($"  {h}");

                    string body = text.Substring(headerEnd + 4);
                    if (!string.IsNullOrEmpty(body))
                    {
                        sb.AppendLine();
                        sb.AppendLine("--- Body ---");
                        sb.AppendLine(body.Substring(0, Math.Min(body.Length, 4000)));
                    }
                }
                else
                {
                    sb.AppendLine(text.Substring(0, Math.Min(text.Length, 4000)));
                }
                return sb.ToString();
            }

            if (text.Length > 0 && (text[0] == '{' || text[0] == '['))
            {
                sb.AppendLine("=== JSON Data ===");
                try
                {
                    var obj = System.Text.Json.JsonDocument.Parse(text);
                    sb.AppendLine(obj.RootElement.GetRawText());
                }
                catch
                {
                    sb.AppendLine(text.Substring(0, Math.Min(text.Length, 4000)));
                }
                return sb.ToString();
            }

            if (text.Length > 0 && (text.StartsWith("<?xml") || text.StartsWith("<html") || text.StartsWith("<!DOCTYPE")))
            {
                sb.AppendLine("=== HTML / XML ===");
                sb.AppendLine(text.Substring(0, Math.Min(text.Length, 4000)));
                return sb.ToString();
            }

            int printable = 0;
            int check = Math.Min(payloadLen, 200);
            for (int i = 0; i < check; i++)
            {
                byte ch = packet.RawData[payloadStart + i];
                if (ch >= 0x20 && ch < 0x7F) printable++;
            }

            if (check > 0 && (double)printable / check > 0.7)
            {
                sb.AppendLine("=== Text Data ===");
                for (int i = 0; i < Math.Min(payloadLen, 4000); i++)
                {
                    byte ch = packet.RawData[payloadStart + i];
                    sb.Append(ch >= 0x20 && ch < 0x7F ? (char)ch : '.');
                }
                return sb.ToString();
            }

            byte b0 = packet.RawData[payloadStart];
            byte b1 = payloadLen > 1 ? packet.RawData[payloadStart + 1] : (byte)0;
            byte b2 = payloadLen > 2 ? packet.RawData[payloadStart + 2] : (byte)0;

            if (b0 == 0x17 && b1 == 0x03)
            {
                int contentLen = payloadLen > 4 ? (packet.RawData[payloadStart + 3] << 8) | packet.RawData[payloadStart + 4] : payloadLen;
                sb.AppendLine($"=== TLS Application Data ===");
                sb.AppendLine($"Length: {contentLen} bytes");
                sb.AppendLine();
                FormatPayloadHex(sb, packet.RawData, payloadStart, payloadLen);
                return sb.ToString();
            }

            if (b0 == 0x16 && b1 == 0x03)
            {
                string ver = b2 switch { 0x00 => "SSL 3.0", 0x01 => "TLS 1.0", 0x02 => "TLS 1.1", 0x03 => "TLS 1.2/1.3", _ => $"0x{b2:X2}" };
                sb.AppendLine($"=== TLS Handshake ({ver}) ===");

                if (payloadLen > 5)
                {
                    byte hsType = packet.RawData[payloadStart + 5];
                    string hsName = hsType switch
                    {
                        1 => "ClientHello", 2 => "ServerHello", 4 => "NewSessionTicket",
                        8 => "EncryptedExtensions", 11 => "Certificate", 12 => "ServerKeyExchange",
                        14 => "ServerHelloDone", 16 => "ClientKeyExchange", 20 => "Finished",
                        _ => $"Unknown (0x{hsType:X2})"
                    };
                    sb.AppendLine($"  Type:    {hsName}");
                    sb.AppendLine($"  Version: {ver}");
                    sb.AppendLine($"  Size:    {payloadLen} bytes");
                }
                sb.AppendLine();
                FormatPayloadHex(sb, packet.RawData, payloadStart, payloadLen);
                return sb.ToString();
            }

            sb.AppendLine($"=== Binary Data ({payloadLen} bytes) ===");
            FormatPayloadHex(sb, packet.RawData, payloadStart, payloadLen);
            return sb.ToString();
        }

        private static void FormatPayloadHex(StringBuilder sb, byte[] data, int start, int len)
        {
            int max = Math.Min(len, 512);
            for (int i = 0; i < max; i += 16)
            {
                sb.Append($"{i:X8}  ");
                var hexPart = new StringBuilder();
                var asciiPart = new StringBuilder();
                for (int j = 0; j < 16; j++)
                {
                    if (i + j < max)
                    {
                        byte b = data[start + i + j];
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
                sb.Append(asciiPart);
                sb.AppendLine();
            }
            if (len > max)
                sb.AppendLine($"\n... +{len - max} more bytes");
        }

        private string FormatRaw(CapturedPacket packet)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== Packet #{packet.Index} ===");
            sb.AppendLine($"  Time:      {packet.Timestamp:yyyy-MM-dd HH:mm:ss.fff}");
            sb.AppendLine($"  Protocol:  {packet.Protocol}");
            sb.AppendLine($"  Length:    {packet.Length} bytes");
            sb.AppendLine($"  Process:   {packet.ProcessName} (PID: {packet.ProcessId})");
            sb.AppendLine();
            sb.AppendLine($"  Source:      {packet.SourceIP}:{packet.SourcePort}");
            sb.AppendLine($"  Destination: {packet.DestinationIP}:{packet.DestinationPort}");

            if (packet.Protocol == "TCP" && packet.RawData.Length >= 34)
            {
                int ihl = (packet.RawData[0] & 0x0F) * 4;
                byte flags = packet.RawData[ihl + 13];
                sb.AppendLine();
                sb.AppendLine("--- TCP Header ---");
                sb.AppendLine($"  Flags:   {FormatTcpFlags(flags)}");
                sb.AppendLine($"  Seq:     {BitConverter.ToInt32(packet.RawData, ihl + 4)}");
                sb.AppendLine($"  Ack:     {BitConverter.ToInt32(packet.RawData, ihl + 8)}");
                sb.AppendLine($"  Window:  {(packet.RawData[ihl + 14] << 8) | packet.RawData[ihl + 15]}");
            }

            if (packet.Protocol == "UDP" && packet.RawData.Length >= 28)
            {
                int ihl = (packet.RawData[0] & 0x0F) * 4;
                int udpLen = (packet.RawData[ihl + 4] << 8) | packet.RawData[ihl + 5];
                sb.AppendLine();
                sb.AppendLine("--- UDP Header ---");
                sb.AppendLine($"  Length:  {udpLen}");
            }

            return sb.ToString();
        }

        private string FormatTiming(CapturedPacket packet)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Timing Info ===");
            sb.AppendLine($"  Captured: {packet.Timestamp:yyyy-MM-dd HH:mm:ss.fff}");

            int ihl = (packet.RawData[0] & 0x0F) * 4;
            int totalHeaders = ihl;
            sb.AppendLine($"  IP Header:    {ihl} bytes");

            if (packet.Protocol == "TCP" && packet.RawData.Length >= ihl + 20)
            {
                int tcpHeaderLen = ((packet.RawData[ihl + 12] >> 4) & 0x0F) * 4;
                totalHeaders += tcpHeaderLen;
                sb.AppendLine($"  TCP Header:   {tcpHeaderLen} bytes");
            }
            else if (packet.Protocol == "UDP")
            {
                totalHeaders += 8;
                sb.AppendLine($"  UDP Header:   8 bytes");
            }

            int payloadLen = packet.RawData.Length - totalHeaders;
            sb.AppendLine($"  Payload:      {Math.Max(0, payloadLen)} bytes");
            sb.AppendLine($"  Total:        {packet.Length} bytes");
            sb.AppendLine();
            sb.AppendLine($"  Source: {packet.SourceIP}:{packet.SourcePort}");
            sb.AppendLine($"  Dest:   {packet.DestinationIP}:{packet.DestinationPort}");
            sb.AppendLine($"  Process: {packet.ProcessName} (PID: {packet.ProcessId})");

            return sb.ToString();
        }

        private string FormatTlsInfo(CapturedPacket packet)
        {
            int payloadStart = FindPayloadStart(packet.RawData);
            if (payloadStart < 0) return "No TLS data";

            int payloadLen = packet.RawData.Length - payloadStart;
            if (payloadLen < 5) return "Payload too small";

            byte b0 = packet.RawData[payloadStart];
            byte b1 = packet.RawData[payloadStart + 1];
            byte b2 = packet.RawData[payloadStart + 2];

            var sb = new StringBuilder();
            sb.AppendLine("=== TLS / SSL Info ===");
            sb.AppendLine();

            if (b0 == 0x16 && b1 == 0x03)
            {
                string ver = b2 switch { 0x00 => "SSL 3.0", 0x01 => "TLS 1.0", 0x02 => "TLS 1.1", 0x03 => "TLS 1.2/1.3", _ => $"0x{b2:X2}" };
                sb.AppendLine($"  Record Type:  Handshake (0x{b0:X2})");
                sb.AppendLine($"  TLS Version:  {ver}");
                sb.AppendLine($"  Content Len:  {(packet.RawData[payloadStart + 3] << 8) | packet.RawData[payloadStart + 4]} bytes");

                if (payloadLen > 5)
                {
                    byte hsType = packet.RawData[payloadStart + 5];
                    string hsName = hsType switch
                    {
                        1 => "ClientHello", 2 => "ServerHello", 4 => "NewSessionTicket",
                        8 => "EncryptedExtensions", 11 => "Certificate", 12 => "ServerKeyExchange",
                        14 => "ServerHelloDone", 16 => "ClientKeyExchange", 20 => "Finished",
                        _ => $"Unknown (0x{hsType:X2})"
                    };
                    sb.AppendLine($"  Handshake:    {hsName}");

                    if (hsType == 1 && payloadLen > 43)
                    {
                        byte major = packet.RawData[payloadStart + 9];
                        byte minor = packet.RawData[payloadStart + 10];
                        sb.AppendLine($"  Client Ver:   TLS {major}.{minor}");
                    }
                    if (hsType == 2 && payloadLen > 43)
                    {
                        byte major = packet.RawData[payloadStart + 9];
                        byte minor = packet.RawData[payloadStart + 10];
                        sb.AppendLine($"  Server Ver:   TLS {major}.{minor}");
                    }
                }
            }
            else if (b0 == 0x17 && b1 == 0x03)
            {
                sb.AppendLine($"  Record Type:  Application Data (0x{b0:X2})");
                int contentLen = (packet.RawData[payloadStart + 3] << 8) | packet.RawData[payloadStart + 4];
                sb.AppendLine($"  Content Len:  {contentLen} bytes");
                sb.AppendLine();
                sb.AppendLine("  Encrypted payload. Use SSLKEYLOGFILE to decrypt.");
            }
            else if (b0 == 0x14 && b1 == 0x03)
            {
                sb.AppendLine($"  Record Type:  Change Cipher Spec (0x{b0:X2})");
                sb.AppendLine("  Client switches to encrypted communication.");
            }
            else if (b0 == 0x15 && b1 == 0x03)
            {
                sb.AppendLine($"  Record Type:  Alert (0x{b0:X2})");
                if (payloadLen > 5)
                {
                    string level = packet.RawData[payloadStart + 5] == 1 ? "Warning" : "Fatal";
                    sb.AppendLine($"  Alert Level:  {level}");
                }
            }
            else
            {
                sb.AppendLine($"  First Byte:   0x{b0:X2}");
                sb.AppendLine($"  Second Byte:  0x{b1:X2}");
                sb.AppendLine($"  Third Byte:   0x{b2:X2}");
                sb.AppendLine();
                sb.AppendLine("  Not recognized as TLS Record.");
            }

            return sb.ToString();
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

        private uint FindProcessByName(string processName)
        {
            try
            {
                var processes = Process.GetProcessesByName(processName);
                if (processes.Length > 0) return (uint)processes[0].Id;
            }
            catch { }

            try
            {
                foreach (var proc in Process.GetProcesses())
                {
                    try
                    {
                        if (proc.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase))
                            return (uint)proc.Id;
                    }
                    catch { }
                }
            }
            catch { }

            return 0;
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            _sniffer?.StopCapture();
            _sniffer?.Dispose();
            _refreshTimer?.Stop();
            _refreshTimer?.Dispose();
        }

        private void tabPage1_Click(object? sender, EventArgs e) { }
    }
}
