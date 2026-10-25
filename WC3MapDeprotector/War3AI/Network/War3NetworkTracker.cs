using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using System.Net;

namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Represents a high-level network connection or transfer event detected via ETW.
    /// </summary>
    public class War3NetworkActivityEvent
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public int ProcessId { get; set; }
        public string ActivityType { get; set; } = "Transfer";
        public string Protocol { get; set; } = "TCP";
        public IPAddress SourceAddress { get; set; }
        public int SourcePort { get; set; }
        public IPAddress DestinationAddress { get; set; }
        public int DestinationPort { get; set; }
        public int Size { get; set; }

        public override string ToString()
        {
            return $"[{Timestamp:HH:mm:ss.fff}] [PID:{ProcessId}] {ActivityType} {Protocol} {SourceAddress}:{SourcePort} -> {DestinationAddress}:{DestinationPort} ({Size} bytes)";
        }
    }

    /// <summary>
    /// Uses Windows ETW (KernelTraceEventParser) to track network activity specifically
    /// for the running Warcraft III process PID.
    /// </summary>
    public class War3NetworkTracker : IDisposable
    {
        public int TargetProcessId { get; set; }

        public event Action<War3NetworkActivityEvent> ActivityDetected;
        public event Action<string> StatusChanged;

        private TraceEventSession _kernelSession;
        private Thread _processingThread;
        private volatile bool _isRunning;
        private readonly object _lock = new();

        public bool IsRunning => _isRunning;

        public bool Start(int targetProcessId)
        {
            lock (_lock)
            {
                if (_isRunning)
                {
                    TargetProcessId = targetProcessId;
                    return true;
                }

                TargetProcessId = targetProcessId;

                try
                {
                    var sessionName = "War3NetworkKernelSession_" + Guid.NewGuid().ToString("N")[..8];
                    _kernelSession = new TraceEventSession(sessionName, TraceEventSessionOptions.Create)
                    {
                        BufferSizeMB = 64,
                        StopOnDispose = true
                    };

                    _isRunning = true;

                    _processingThread = new Thread(() =>
                    {
                        try
                        {
                            _kernelSession.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);
                            var kernelParser = new KernelTraceEventParser(_kernelSession.Source);

                            kernelParser.TcpIpSend += OnTcpIpSend;
                            kernelParser.TcpIpRecv += OnTcpIpRecv;
                            kernelParser.UdpIpSend += OnUdpIpSend;
                            kernelParser.UdpIpRecv += OnUdpIpRecv;

                            _kernelSession.Source.Process();
                        }
                        catch (Exception ex)
                        {
                            StatusChanged?.Invoke($"ETW Network tracking error: {ex.Message}");
                        }
                    })
                    {
                        IsBackground = true,
                        Name = "War3ETWNetworkThread"
                    };

                    _processingThread.Start();
                    StatusChanged?.Invoke($"ETW Network monitoring active for PID {targetProcessId}.");
                    return true;
                }
                catch (Exception ex)
                {
                    StatusChanged?.Invoke($"Failed to start ETW Network tracking: {ex.Message}");
                    _isRunning = false;
                    return false;
                }
            }
        }

        private void OnTcpIpSend(TcpIpSendTraceData data)
        {
            if (!_isRunning || (TargetProcessId > 0 && data.ProcessID != TargetProcessId))
            {
                return;
            }

            ActivityDetected?.Invoke(new War3NetworkActivityEvent
            {
                ProcessId = data.ProcessID,
                ActivityType = "Send",
                Protocol = "TCP",
                SourceAddress = data.saddr,
                SourcePort = data.sport,
                DestinationAddress = data.daddr,
                DestinationPort = data.dport,
                Size = data.size
            });
        }

        private void OnTcpIpRecv(TcpIpTraceData data)
        {
            if (!_isRunning || (TargetProcessId > 0 && data.ProcessID != TargetProcessId))
            {
                return;
            }

            ActivityDetected?.Invoke(new War3NetworkActivityEvent
            {
                ProcessId = data.ProcessID,
                ActivityType = "Recv",
                Protocol = "TCP",
                SourceAddress = data.saddr,
                SourcePort = data.sport,
                DestinationAddress = data.daddr,
                DestinationPort = data.dport,
                Size = data.size
            });
        }

        private void OnUdpIpSend(UdpIpTraceData data)
        {
            if (!_isRunning || (TargetProcessId > 0 && data.ProcessID != TargetProcessId))
            {
                return;
            }

            ActivityDetected?.Invoke(new War3NetworkActivityEvent
            {
                ProcessId = data.ProcessID,
                ActivityType = "Send",
                Protocol = "UDP",
                SourceAddress = data.saddr,
                SourcePort = data.sport,
                DestinationAddress = data.daddr,
                DestinationPort = data.dport,
                Size = data.size
            });
        }

        private void OnUdpIpRecv(UdpIpTraceData data)
        {
            if (!_isRunning || (TargetProcessId > 0 && data.ProcessID != TargetProcessId))
            {
                return;
            }

            ActivityDetected?.Invoke(new War3NetworkActivityEvent
            {
                ProcessId = data.ProcessID,
                ActivityType = "Recv",
                Protocol = "UDP",
                SourceAddress = data.saddr,
                SourcePort = data.sport,
                DestinationAddress = data.daddr,
                DestinationPort = data.dport,
                Size = data.size
            });
        }

        public void Stop()
        {
            lock (_lock)
            {
                if (!_isRunning)
                {
                    return;
                }

                _isRunning = false;
                try
                {
                    _kernelSession?.Dispose();
                }
                catch { }

                _kernelSession = null;
                StatusChanged?.Invoke("ETW Network tracking stopped.");
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
