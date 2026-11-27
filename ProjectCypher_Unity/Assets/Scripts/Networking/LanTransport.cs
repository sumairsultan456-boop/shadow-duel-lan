using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using ProjectCypher.Core;

namespace ProjectCypher.Networking
{
    public struct ReceivedPacket
    {
        public IPEndPoint Sender;
        public byte[] Data;
    }

    /// <summary>
    /// Pure .NET UDP transport for Android IL2CPP (ARM64 & ARMv7) over local Wi-Fi.
    /// Runs a background receive loop and feeds a thread-safe queue to Unity's main thread.
    /// </summary>
    public class LanTransport : IDisposable
    {
        private UdpClient _udp;
        private Thread _recvThread;
        private volatile bool _running;

        public readonly ConcurrentQueue<ReceivedPacket> Incoming = new ConcurrentQueue<ReceivedPacket>();
        public IPEndPoint RemoteEndPoint { get; private set; }
        public bool IsBound => _udp != null && _running;

        public void StartHost(int port = MatchConfig.LanMatchPort)
        {
            Stop();
            _udp = new UdpClient();
            try
            {
                _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                try { _udp.ExclusiveAddressUse = false; } catch { }
                _udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            }
            catch
            {
                try { _udp?.Close(); } catch { }
                _udp = new UdpClient(port);
            }
            StartReceiveLoop();
        }

        public bool StartGuest(string hostIp, int port = MatchConfig.LanMatchPort)
        {
            Stop();
            if (!IPAddress.TryParse(hostIp, out var addr))
                return false;

            RemoteEndPoint = new IPEndPoint(addr, port);
            _udp = new UdpClient(0);
            StartReceiveLoop();
            return true;
        }

        public void SetRemoteEndPoint(IPEndPoint ep)
        {
            RemoteEndPoint = ep;
        }

        public void Send(byte[] data, IPEndPoint target = null)
        {
            var ep = target ?? RemoteEndPoint;
            if (_udp == null || ep == null || data == null) return;
            try
            {
                _udp.Send(data, data.Length, ep);
            }
            catch { /* ignore transient send error */ }
        }

        private void StartReceiveLoop()
        {
            _running = true;
            _recvThread = new Thread(() =>
            {
                var remote = new IPEndPoint(IPAddress.Any, 0);
                while (_running)
                {
                    try
                    {
                        byte[] bytes = _udp.Receive(ref remote);
                        if (!_running) break;
                        Incoming.Enqueue(new ReceivedPacket { Sender = remote, Data = bytes });
                    }
                    catch { /* socket closed on Stop() */ }
                }
            }) { IsBackground = true };
            _recvThread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { _udp?.Close(); } catch { }
            _udp = null;
            RemoteEndPoint = null;
            while (Incoming.TryDequeue(out _)) { }
        }

        public void Dispose() => Stop();
    }
}
