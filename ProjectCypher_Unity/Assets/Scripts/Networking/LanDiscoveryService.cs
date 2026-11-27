using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using ProjectCypher.Core;
using UnityEngine;

namespace ProjectCypher.Networking
{
    [Serializable]
    public struct DiscoveredHost
    {
        public string HostName;
        public string IpAddress;
        public int MatchPort;
        public float LastSeenTime;
    }

    /// <summary>
    /// Zero-internet UDP LAN beacon for automatic Wi-Fi host discovery,
    /// with direct IP fallback for routers that block broadcast packets.
    /// </summary>
    public class LanDiscoveryService : IDisposable
    {
        private const string BeaconPrefix = "CYPHER_SF2_HOST|";

        private UdpClient _broadcastClient;
        private UdpClient _listenClient;
        private Thread _listenThread;
        private volatile bool _running;

        private readonly ConcurrentQueue<(string name, string ip, int port)> _pendingBeacons =
            new ConcurrentQueue<(string, string, int)>();

        public readonly Dictionary<string, DiscoveredHost> Hosts = new Dictionary<string, DiscoveredHost>();

        public void StartBroadcasting(string hostName, int matchPort = MatchConfig.LanMatchPort)
        {
            Stop();
            _broadcastClient = new UdpClient { EnableBroadcast = true };
            try { _broadcastClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); } catch { }
            _running = true;

            byte[] payload = Encoding.UTF8.GetBytes($"{BeaconPrefix}{hostName}|{matchPort}");
            _listenThread = new Thread(() =>
            {
                while (_running)
                {
                    var targets = GetBroadcastEndPoints(MatchConfig.LanDiscoveryPort);
                    for (int i = 0; i < targets.Count; i++)
                    {
                        try { _broadcastClient?.Send(payload, payload.Length, targets[i]); }
                        catch { /* ignore transient Wi-Fi errors */ }
                    }
                    Thread.Sleep(450);
                }
            }) { IsBackground = true };
            _listenThread.Start();
        }

        public void StartListening()
        {
            Stop();
            _listenClient = new UdpClient();
            try
            {
                _listenClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                try { _listenClient.ExclusiveAddressUse = false; } catch { }
                _listenClient.Client.Bind(new IPEndPoint(IPAddress.Any, MatchConfig.LanDiscoveryPort));
                _listenClient.EnableBroadcast = true;
            }
            catch
            {
                try { _listenClient?.Close(); } catch { }
                _listenClient = new UdpClient(MatchConfig.LanDiscoveryPort) { EnableBroadcast = true };
            }
            _running = true;

            _listenThread = new Thread(() =>
            {
                var remoteEp = new IPEndPoint(IPAddress.Any, 0);
                while (_running)
                {
                    try
                    {
                        byte[] data = _listenClient.Receive(ref remoteEp);
                        if (!_running) break;
                        string msg = Encoding.UTF8.GetString(data);
                        if (!msg.StartsWith(BeaconPrefix)) continue;

                        string[] parts = msg.Substring(BeaconPrefix.Length).Split('|');
                        if (parts.Length >= 2 && int.TryParse(parts[1], out int port))
                        {
                            _pendingBeacons.Enqueue((parts[0], remoteEp.Address.ToString(), port));
                        }
                    }
                    catch { /* socket closed on Stop() */ }
                }
            }) { IsBackground = true };
            _listenThread.Start();
        }

        public void PollOnMainThread()
        {
            float now = Time.realtimeSinceStartup;
            while (_pendingBeacons.TryDequeue(out var item))
            {
                Hosts[item.ip] = new DiscoveredHost
                {
                    HostName = item.name,
                    IpAddress = item.ip,
                    MatchPort = item.port,
                    LastSeenTime = now
                };
            }

            var expired = new List<string>();
            foreach (var kv in Hosts)
            {
                if (now - kv.Value.LastSeenTime > 3.5f) expired.Add(kv.Key);
            }
            foreach (var k in expired) Hosts.Remove(k);
        }

        private static List<IPEndPoint> GetBroadcastEndPoints(int port)
        {
            var list = new List<IPEndPoint> { new IPEndPoint(IPAddress.Broadcast, port) };
            var seen = new HashSet<string> { IPAddress.Broadcast.ToString() };

            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    var props = ni.GetIPProperties();
                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;

                        byte[] ipBytes = ua.Address.GetAddressBytes();
                        byte[] maskBytes = ua.IPv4Mask != null
                            ? ua.IPv4Mask.GetAddressBytes()
                            : new byte[] { 255, 255, 255, 0 };

                        if (ipBytes.Length == 4 && maskBytes.Length == 4)
                        {
                            byte[] bcast = new byte[4];
                            for (int i = 0; i < 4; i++)
                                bcast[i] = (byte)(ipBytes[i] | (byte)~maskBytes[i]);

                            var bAddr = new IPAddress(bcast);
                            if (seen.Add(bAddr.ToString()))
                                list.Add(new IPEndPoint(bAddr, port));
                        }
                    }
                }
            }
            catch { /* fallback to global broadcast only */ }

            return list;
        }

        public static string GetLocalIPv4()
        {
            try
            {
                string bestIp = null;
                int bestScore = int.MinValue;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    string name = (ni.Name ?? string.Empty).ToLowerInvariant();
                    bool isWifiOrAp = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                                      name.Contains("wlan") || name.Contains("ap") ||
                                      name.Contains("swlan") || name.Contains("wifi");
                    bool isCellularOrTunnel = name.Contains("rmnet") || name.Contains("ccmni") ||
                                              name.Contains("pdp") || name.Contains("tun") ||
                                              name.Contains("ppp");

                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;

                        string ip = ua.Address.ToString();
                        int score = 0;
                        if (isWifiOrAp) score += 100;
                        if (isCellularOrTunnel) score -= 200;
                        if (ip.StartsWith("192.168.")) score += 50;
                        else if (IsPrivateLanIp(ip)) score += 20;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestIp = ip;
                        }
                    }
                }
                if (!string.IsNullOrEmpty(bestIp)) return bestIp;

                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect("192.168.1.1", 65530);
                return (socket.LocalEndPoint as IPEndPoint)?.Address.ToString() ?? "127.0.0.1";
            }
            catch
            {
                return "127.0.0.1";
            }
        }

        private static bool IsPrivateLanIp(string ip)
        {
            if (ip.StartsWith("192.168.") || ip.StartsWith("10.")) return true;
            if (ip.StartsWith("172."))
            {
                string[] p = ip.Split('.');
                if (p.Length >= 2 && int.TryParse(p[1], out int b) && b >= 16 && b <= 31) return true;
            }
            return false;
        }

        public void Stop()
        {
            _running = false;
            try { _broadcastClient?.Close(); } catch { }
            try { _listenClient?.Close(); } catch { }
            _broadcastClient = null;
            _listenClient = null;
            while (_pendingBeacons.TryDequeue(out _)) { }
        }

        public void Dispose() => Stop();
    }
}
