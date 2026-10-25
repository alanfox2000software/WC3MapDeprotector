using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Sniffs and captures Warcraft III network packets on local interfaces.
    /// Supports Windows Raw Sockets (SIO_RCVALL) for promiscuous IP/TCP/UDP capture,
    /// a dedicated UDP port 6112 broadcast listener, and direct synthetic injection.
    /// </summary>
    public class War3NetworkSniffer : IDisposable
    {
        public const int DefaultWarcraftPort = 6112;
        public const int DefaultWarcraftPortRangeEnd = 6119;

        private readonly List<Socket> _rawSockets = new();
        private readonly List<Thread> _listenerThreads = new();
        private readonly War3StreamReassembler _streamReassembler = new();
        private UdpClient _udpBroadcastListener;
        private Thread _udpListenerThread;

        private volatile bool _isRunning;
        private readonly object _stateLock = new();

        public bool IsRunning => _isRunning;
        public int FilterPortStart { get; set; } = DefaultWarcraftPort;
        public int FilterPortEnd { get; set; } = DefaultWarcraftPortRangeEnd;

        private long _totalPacketsCaptured;
        private long _totalBytesCaptured;
        private int _packetCounterSinceCleanup;

        public long TotalPacketsCaptured => Interlocked.Read(ref _totalPacketsCaptured);
        public long TotalBytesCaptured => Interlocked.Read(ref _totalBytesCaptured);

        public event Action<W3GSPacket> PacketReceived;
        public event Action<string> StatusChanged;
        public event Action<Exception> ErrorOccurred;

        /// <summary>
        /// Retrieves all local IPv4 unicast addresses suitable for raw socket binding.
        /// </summary>
        public static List<IPAddress> GetAvailableIPv4Addresses()
        {
            var addresses = new List<IPAddress>();
            try
            {
                var interfaces = NetworkInterface.GetAllNetworkInterfaces();
                foreach (var netInterface in interfaces)
                {
                    if (netInterface.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }

                    var ipProps = netInterface.GetIPProperties();
                    foreach (var addr in ipProps.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(addr.Address))
                        {
                            addresses.Add(addr.Address);
                        }
                    }
                }

                // Also include loopback for local testing/single machine multiplayer
                addresses.Add(IPAddress.Loopback);
            }
            catch
            {
                addresses.Add(IPAddress.Loopback);
            }

            return addresses;
        }

        /// <summary>
        /// Starts packet sniffing on the specified local address, or on all available interfaces if null.
        /// </summary>
        public bool Start(IPAddress bindAddress = null)
        {
            lock (_stateLock)
            {
                if (_isRunning)
                {
                    return true;
                }

                _isRunning = true;
                Interlocked.Exchange(ref _totalPacketsCaptured, 0);
                Interlocked.Exchange(ref _totalBytesCaptured, 0);
                Interlocked.Exchange(ref _packetCounterSinceCleanup, 0);
                _streamReassembler.Clear();

                var addressesToBind = bindAddress != null ? new List<IPAddress> { bindAddress } : GetAvailableIPv4Addresses();
                var boundAny = false;

                foreach (var address in addressesToBind)
                {
                    try
                    {
                        var rawSocket = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.IP);
                        rawSocket.Bind(new IPEndPoint(address, 0));

                        // SIO_RCVALL enables receiving all packets on Windows when running as Administrator
                        try
                        {
                            rawSocket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.HeaderIncluded, true);
                            var inValue = new byte[] { 1, 0, 0, 0 };
                            var outValue = new byte[4];
                            rawSocket.IOControl(IOControlCode.ReceiveAll, inValue, outValue);
                        }
                        catch (Exception ex)
                        {
                            StatusChanged?.Invoke($"Promiscuous mode (SIO_RCVALL) not supported on {address}: {ex.Message}");
                        }

                        _rawSockets.Add(rawSocket);
                        boundAny = true;

                        var thread = new Thread(() => ListenLoop(rawSocket, address))
                        {
                            IsBackground = true,
                            Name = $"War3RawSniffer_{address}"
                        };
                        _listenerThreads.Add(thread);
                        thread.Start();

                        StatusChanged?.Invoke($"Raw socket listener active on {address}.");
                    }
                    catch (Exception ex)
                    {
                        StatusChanged?.Invoke($"Could not bind raw socket on {address}: {ex.Message}");
                    }
                }

                // Also start UDP Port 6112 broadcast listener to capture game discovery/LAN broadcasts
                StartUdpBroadcastListener();

                if (!boundAny && _udpBroadcastListener == null)
                {
                    _isRunning = false;
                    StatusChanged?.Invoke("Failed to bind any network sockets for packet capture.");
                    return false;
                }

                StatusChanged?.Invoke($"Warcraft III Network Sniffer running (Monitoring ports {FilterPortStart}-{FilterPortEnd}).");
                return true;
            }
        }

        private void StartUdpBroadcastListener()
        {
            try
            {
                _udpBroadcastListener = new UdpClient();
                _udpBroadcastListener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udpBroadcastListener.Client.Bind(new IPEndPoint(IPAddress.Any, FilterPortStart));

                _udpListenerThread = new Thread(ListenUdpBroadcastLoop)
                {
                    IsBackground = true,
                    Name = "War3UdpBroadcastSniffer"
                };
                _udpListenerThread.Start();
                StatusChanged?.Invoke($"UDP broadcast listener active on port {FilterPortStart}.");
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke($"UDP listener on port {FilterPortStart} unavailable: {ex.Message}");
                try { _udpBroadcastListener?.Dispose(); } catch { }
                _udpBroadcastListener = null;
            }
        }

        private void ListenUdpBroadcastLoop()
        {
            var remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
            while (_isRunning)
            {
                try
                {
                    var datagram = _udpBroadcastListener?.Receive(ref remoteEndPoint);
                    if (datagram == null || datagram.Length == 0)
                    {
                        continue;
                    }

                    ProcessPayloadData(datagram, "UDP", remoteEndPoint.ToString(), $"Local:{FilterPortStart}");
                }
                catch (SocketException) when (!_isRunning)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_isRunning)
                    {
                        ErrorOccurred?.Invoke(ex);
                    }
                }
            }
        }

        private void ListenLoop(Socket rawSocket, IPAddress boundAddress)
        {
            var buffer = new byte[65536];
            while (_isRunning)
            {
                try
                {
                    var bytesReceived = rawSocket.Receive(buffer, 0, buffer.Length, SocketFlags.None);
                    if (bytesReceived <= 0)
                    {
                        continue;
                    }

                    ProcessRawIpPacket(buffer, bytesReceived);
                }
                catch (SocketException) when (!_isRunning)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_isRunning)
                    {
                        ErrorOccurred?.Invoke(ex);
                    }
                }
            }
        }

        /// <summary>
        /// Processes a captured raw IPv4 packet buffer.
        /// </summary>
        public void ProcessRawIpPacket(byte[] buffer, int length)
        {
            if (buffer == null || length <= 0)
            {
                return;
            }

            var decoded = RawPacketDecoder.Decode(buffer, 0, length);
            if (!decoded.IsValid)
            {
                return;
            }

            if (!RawPacketDecoder.MatchesPort(decoded, FilterPortStart, FilterPortEnd))
            {
                return;
            }

            Interlocked.Increment(ref _totalPacketsCaptured);
            Interlocked.Add(ref _totalBytesCaptured, length);

            if (Interlocked.Increment(ref _packetCounterSinceCleanup) >= 1000)
            {
                Interlocked.Exchange(ref _packetCounterSinceCleanup, 0);
                _streamReassembler.CleanupIdleSessions(TimeSpan.FromMinutes(5));
            }

            if (decoded.Protocol == "TCP")
            {
                var connectionKey = $"{decoded.SourceEndPoint}->{decoded.DestinationEndPoint}";
                var packets = _streamReassembler.AddData(
                    connectionKey,
                    decoded.RawBuffer,
                    decoded.PayloadOffset,
                    decoded.PayloadLength,
                    decoded.Protocol,
                    decoded.SourceEndPoint,
                    decoded.DestinationEndPoint);

                foreach (var packet in packets)
                {
                    PacketReceived?.Invoke(packet);
                }
            }
            else if (decoded.Protocol == "UDP")
            {
                var packets = W3GSPacketParser.ParsePackets(
                    decoded.RawBuffer,
                    decoded.PayloadOffset,
                    decoded.PayloadLength,
                    decoded.Protocol,
                    decoded.SourceEndPoint,
                    decoded.DestinationEndPoint);

                foreach (var packet in packets)
                {
                    PacketReceived?.Invoke(packet);
                }
            }
        }

        /// <summary>
        /// Ingests payload data directly (useful for testing or UDP listeners).
        /// </summary>
        public void ProcessPayloadData(byte[] payload, string protocol, string source, string destination)
        {
            if (payload == null || payload.Length == 0)
            {
                return;
            }

            Interlocked.Increment(ref _totalPacketsCaptured);
            Interlocked.Add(ref _totalBytesCaptured, payload.Length);

            var packets = W3GSPacketParser.ParsePackets(payload, 0, payload.Length, protocol, source, destination);
            foreach (var packet in packets)
            {
                PacketReceived?.Invoke(packet);
            }
        }

        /// <summary>
        /// Stops packet sniffing and releases all socket resources.
        /// </summary>
        public void Stop()
        {
            lock (_stateLock)
            {
                if (!_isRunning)
                {
                    return;
                }

                _isRunning = false;

                foreach (var socket in _rawSockets)
                {
                    try { socket.Close(); } catch { }
                    try { socket.Dispose(); } catch { }
                }
                _rawSockets.Clear();

                try { _udpBroadcastListener?.Close(); } catch { }
                try { _udpBroadcastListener?.Dispose(); } catch { }
                _udpBroadcastListener = null;

                _listenerThreads.Clear();
                _streamReassembler.Clear();

                StatusChanged?.Invoke("Warcraft III Network Sniffer stopped.");
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
