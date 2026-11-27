using System;
using System.Collections.Generic;
using ProjectCypher.Combat;
using ProjectCypher.Core;
using ProjectCypher.Input;
using ProjectCypher.Presentation;
using UnityEngine;

namespace ProjectCypher.Networking
{
    public enum NetworkRole
    {
        None,
        SinglePlayer,
        Host,
        Guest
    }

    /// <summary>
    /// Authoritative LAN + Single-Player match controller with sequence tracking,
    /// duplicate hit-event protection, weapon/ready synchronization, and disconnect recovery.
    /// </summary>
    public class NetworkMatchController : MonoBehaviour
    {
        public NetworkRole Role { get; private set; } = NetworkRole.None;
        public bool IsConnected { get; private set; }
        public bool InLobbyReadyPhase { get; private set; }
        public bool IsPaused { get; set; }
        public bool ConnectTimedOut { get; private set; }
        public string StatusMessage { get; private set; } = "Idle";

        public WeaponType HostWeapon { get; private set; } = WeaponType.Katana;
        public WeaponType GuestWeapon { get; private set; } = WeaponType.Nunchaku;
        public bool HostReady { get; private set; }
        public bool GuestReady { get; private set; }

        public readonly CombatSimulation Simulation = new CombatSimulation();
        public readonly RoundManager Rounds = new RoundManager();

        private readonly LanTransport _transport = new LanTransport();
        private readonly LanDiscoveryService _discovery = new LanDiscoveryService();
        public LanDiscoveryService Discovery => _discovery;

        public IFighterInput LocalInput { get; private set; }
        private readonly NetworkInputProvider _guestInputOnHost = new NetworkInputProvider();
        private readonly SimpleAiInput _practiceAi = new SimpleAiInput();

        private IFighterAnimator _fighter0View;
        private IFighterAnimator _fighter1View;

        private float _simAccumulator;
        private float _syncAccumulator;
        private float _guestInputAccumulator;
        private float _heartbeatTimer;
        private float _lastRemotePacketTime;
        private float _connectElapsed;
        private float _helloRetryTimer;
        private string _hostDisplayName = "Dojo_Host";
        private string _lastHostIp = string.Empty;
        private int _lastHostPort = MatchConfig.LanMatchPort;

        private struct PendingReliablePacket
        {
            public uint Sequence;
            public byte[] Data;
            public float NextRetryTime;
            public int RetriesLeft;
        }

        private uint _outboundSeq;
        private uint _lastReceivedStateSeq;
        private uint _lastRemoteLobbySeq;
        private uint _lastRemoteStartSeq;
        private uint _lastRemoteReturnSeq;
        private uint _guestInputTick;
        private bool _receivedSnapshotThisFrame;
        private readonly FighterInputFrame[] _guestInputHistory = new FighterInputFrame[MatchConfig.InputBatchMaxFrames];
        private int _guestInputHistoryCount;
        private readonly HashSet<uint> _processedHitIds = new HashSet<uint>();
        private readonly List<PendingReliablePacket> _pendingReliable = new List<PendingReliablePacket>(8);

        public event Action<string> OnStatusChanged;
        public event Action<HitEvent> OnHitFeedback;
        public event Action OnMatchStarted;
        public event Action OnLobbyUpdated;
        public event Action OnReturnedToLobby;
        public event Action<int, string> OnRemoteMoveStarted;
        public event Action<int> OnRemoteJump;

        public void InitializeViews(IFighterAnimator f0, IFighterAnimator f1, IFighterInput localInput)
        {
            _fighter0View = f0;
            _fighter1View = f1;
            LocalInput = localInput;
        }

        private void SetStatus(string msg)
        {
            StatusMessage = msg;
            OnStatusChanged?.Invoke(msg);
        }

        public void StartSinglePlayer(WeaponType playerWeapon, WeaponType aiWeapon = WeaponType.Nunchaku)
        {
            ShutdownNetwork();
            Role = NetworkRole.SinglePlayer;
            IsConnected = true;
            InLobbyReadyPhase = false;
            HostWeapon = playerWeapon;
            GuestWeapon = aiWeapon;

            Simulation.SetFighterWeapons(HostWeapon, GuestWeapon);
            Simulation.OnHitResolved -= HandleHostHitResolved;
            Simulation.OnHitResolved += HandleHostHitResolved;

            Rounds.StartNewMatch(Simulation);
            SetStatus("Single-Player Dojo Sparring Active");
            OnMatchStarted?.Invoke();
        }

        public void StartGuestDiscovery()
        {
            ShutdownNetwork();
            Role = NetworkRole.Guest;
            IsConnected = false;
            InLobbyReadyPhase = true;
            _discovery.StartListening();
            SetStatus($"Scanning UDP port {MatchConfig.LanDiscoveryPort} for LAN hosts...");
        }

        public void StartAsHost(string hostName)
        {
            ShutdownNetwork();
            Role = NetworkRole.Host;
            IsConnected = false;
            InLobbyReadyPhase = true;
            ConnectTimedOut = false;
            HostReady = false;
            GuestReady = false;
            _hostDisplayName = string.IsNullOrEmpty(hostName) ? "Dojo_Host" : hostName;
            _guestInputOnHost.ResetBuffer();

            _transport.StartHost(MatchConfig.LanMatchPort);
            _discovery.StartBroadcasting(_hostDisplayName, MatchConfig.LanMatchPort);

            Simulation.OnHitResolved -= HandleHostHitResolved;
            Simulation.OnHitResolved += HandleHostHitResolved;
            Rounds.Phase = MatchPhase.WaitingForPlayers;

            SetStatus($"Hosting on {LanDiscoveryService.GetLocalIPv4()}:{MatchConfig.LanMatchPort} — Waiting for Guest...");
        }

        public bool StartAsGuest(string hostIp, int port = MatchConfig.LanMatchPort)
        {
            ShutdownNetwork();
            Role = NetworkRole.Guest;
            IsConnected = false;
            InLobbyReadyPhase = true;
            ConnectTimedOut = false;
            HostReady = false;
            GuestReady = false;
            _lastHostIp = hostIp;
            _lastHostPort = port;
            _guestInputTick = 0;
            _guestInputHistoryCount = 0;
            _guestInputAccumulator = 0f;
            _connectElapsed = 0f;
            _helloRetryTimer = 0f;

            if (!_transport.StartGuest(hostIp, port))
            {
                ConnectTimedOut = true;
                SetStatus($"Invalid Host IP address: {hostIp}");
                OnLobbyUpdated?.Invoke();
                return false;
            }
            _lastRemotePacketTime = Time.realtimeSinceStartup;
            _transport.Send(NetworkMessages.SerializeSimple(PacketType.Hello, ++_outboundSeq, SystemInfo.deviceModel));
            SetStatus($"Connecting to {hostIp}:{port}...");
            return true;
        }

        public void RetryConnectAsGuest()
        {
            if (string.IsNullOrEmpty(_lastHostIp)) return;
            WeaponType savedWeapon = GuestWeapon;
            StartAsGuest(_lastHostIp, _lastHostPort);
            GuestWeapon = savedWeapon;
        }

        public void SetLocalLoadout(WeaponType weapon, bool ready)
        {
            if (Role == NetworkRole.Host)
            {
                HostWeapon = weapon;
                HostReady = ready;
                if (IsConnected)
                {
                    uint seq = ++_outboundSeq;
                    SendReliable(NetworkMessages.SerializeLobbyLoadout(seq, new LobbyLoadoutData
                    {
                        SelectedWeapon = HostWeapon,
                        IsReady = HostReady
                    }), seq);
                    CheckHostStartMatch();
                }
            }
            else if (Role == NetworkRole.Guest)
            {
                GuestWeapon = weapon;
                GuestReady = ready;
                if (IsConnected)
                {
                    uint seq = ++_outboundSeq;
                    SendReliable(NetworkMessages.SerializeLobbyLoadout(seq, new LobbyLoadoutData
                    {
                        SelectedWeapon = GuestWeapon,
                        IsReady = GuestReady
                    }), seq);
                }
            }
            OnLobbyUpdated?.Invoke();
        }

        public void ForceHostStartMatch()
        {
            if (Role == NetworkRole.Host && IsConnected && InLobbyReadyPhase)
            {
                HostReady = true;
                GuestReady = true;
                CheckHostStartMatch();
            }
        }

        private void CheckHostStartMatch()
        {
            if (Role == NetworkRole.Host && IsConnected && InLobbyReadyPhase && HostReady && GuestReady)
            {
                InLobbyReadyPhase = false;
                HostReady = false;
                GuestReady = false;
                IsPaused = false;
                _pendingReliable.Clear();
                _processedHitIds.Clear();
                _guestInputOnHost.ClearPendingInputs();
                LocalInput?.ResetBuffer();
                Simulation.SetFighterWeapons(HostWeapon, GuestWeapon);
                Rounds.StartNewMatch(Simulation);
                uint startSeq = ++_outboundSeq;
                SendReliable(NetworkMessages.SerializeStartMatch(startSeq, HostWeapon, GuestWeapon), startSeq);
                BroadcastSnapshot();
                SetStatus("LAN Match Started");
                OnMatchStarted?.Invoke();
            }
        }

        public void RequestRematch()
        {
            if ((Role == NetworkRole.Host || Role == NetworkRole.SinglePlayer) && IsConnected)
            {
                IsPaused = false;
                _pendingReliable.Clear();
                _processedHitIds.Clear();
                _guestInputOnHost.ClearPendingInputs();
                LocalInput?.ResetBuffer();
                Rounds.StartNewMatch(Simulation);
                if (Role == NetworkRole.Host)
                {
                    uint startSeq = ++_outboundSeq;
                    SendReliable(NetworkMessages.SerializeStartMatch(startSeq, HostWeapon, GuestWeapon), startSeq);
                    BroadcastSnapshot();
                }
            }
            else if (Role == NetworkRole.Guest && IsConnected && Rounds.Phase == MatchPhase.MatchEnd)
            {
                uint seq = ++_outboundSeq;
                SendReliable(NetworkMessages.SerializeSimple(PacketType.RematchRequest, seq), seq);
            }
        }

        public void ReturnToLobby()
        {
            if (Role == NetworkRole.SinglePlayer)
            {
                IsPaused = false;
                InLobbyReadyPhase = true;
                Rounds.Phase = MatchPhase.WaitingForPlayers;
                OnReturnedToLobby?.Invoke();
                return;
            }

            if (Role == NetworkRole.Host || Role == NetworkRole.Guest)
            {
                IsPaused = false;
                InLobbyReadyPhase = true;
                HostReady = false;
                GuestReady = false;
                _pendingReliable.Clear();
                _processedHitIds.Clear();
                _guestInputOnHost.ClearPendingInputs();
                LocalInput?.ResetBuffer();
                Rounds.Phase = MatchPhase.WaitingForPlayers;
                if (IsConnected)
                {
                    uint seq = ++_outboundSeq;
                    SendReliable(NetworkMessages.SerializeSimple(PacketType.ReturnToLobby, seq), seq);
                    SetStatus("Returned to Weapon Loadout & Ready-Up");
                }
                else if (Role == NetworkRole.Host)
                {
                    _discovery.StartBroadcasting(_hostDisplayName, MatchConfig.LanMatchPort);
                    SetStatus($"Hosting on {LanDiscoveryService.GetLocalIPv4()}:{MatchConfig.LanMatchPort} — Waiting for Guest...");
                }
                else
                {
                    SetStatus("Returned to Lobby (Disconnected)");
                }
                OnReturnedToLobby?.Invoke();
                OnLobbyUpdated?.Invoke();
            }
        }

        private void Update()
        {
            _discovery.PollOnMainThread();

            if (Role == NetworkRole.None) return;

            if (Role == NetworkRole.SinglePlayer)
            {
                if (!IsPaused) StepSinglePlayerSimulation(Time.deltaTime);
                UpdateViews();
                return;
            }

            _receivedSnapshotThisFrame = false;
            ProcessIncomingPackets();

            float dt = Time.unscaledDeltaTime;

            if (Role == NetworkRole.Guest && !IsConnected && !string.IsNullOrEmpty(_lastHostIp))
            {
                _connectElapsed += dt;
                _helloRetryTimer += dt;
                if (!ConnectTimedOut && _helloRetryTimer >= 0.6f)
                {
                    _helloRetryTimer = 0f;
                    _transport.Send(NetworkMessages.SerializeSimple(PacketType.Hello, ++_outboundSeq, SystemInfo.deviceModel));
                }
                if (!ConnectTimedOut && _connectElapsed > MatchConfig.DisconnectTimeoutSeconds)
                {
                    ConnectTimedOut = true;
                    SetStatus($"Host unreachable at {_lastHostIp}:{_lastHostPort} (timeout).");
                    OnLobbyUpdated?.Invoke();
                }
            }

            if (IsConnected && Time.realtimeSinceStartup - _lastRemotePacketTime > MatchConfig.DisconnectTimeoutSeconds)
            {
                IsConnected = false;
                _pendingReliable.Clear();
                if (InLobbyReadyPhase)
                {
                    GuestReady = false;
                    if (Role == NetworkRole.Host)
                        _discovery.StartBroadcasting(_hostDisplayName, MatchConfig.LanMatchPort);
                    SetStatus("Connection timed out in lobby.");
                    OnLobbyUpdated?.Invoke();
                }
                else
                {
                    Rounds.Phase = MatchPhase.PausedDisconnect;
                    SetStatus("Connection lost (timeout). Waiting for reconnect or exit.");
                }
            }

            if (IsConnected && _transport.RemoteEndPoint != null)
            {
                ProcessReliableRetries();
            }

            _heartbeatTimer += dt;
            if (_heartbeatTimer >= 0.5f && _transport.RemoteEndPoint != null && IsConnected)
            {
                _heartbeatTimer = 0f;
                _transport.Send(NetworkMessages.SerializeSimple(PacketType.Heartbeat, ++_outboundSeq));
            }

            if (!InLobbyReadyPhase && IsConnected)
            {
                if (Role == NetworkRole.Host)
                {
                    StepHostSimulation(Time.deltaTime);
                }
                else if (Role == NetworkRole.Guest)
                {
                    StepGuestInputAndSmoothing(Time.deltaTime);
                }
            }

            UpdateViews();
        }

        private void StepSinglePlayerSimulation(float dt)
        {
            _simAccumulator += Mathf.Min(dt, 0.1f);
            while (_simAccumulator >= MatchConfig.FixedDeltaTime)
            {
                _simAccumulator -= MatchConfig.FixedDeltaTime;
                Rounds.Tick(Simulation, MatchConfig.FixedDeltaTime);

                bool allowControl = Rounds.Phase == MatchPhase.Fighting;
                var p0 = LocalInput != null ? LocalInput.SampleInput(Simulation.CurrentTick + 1) : FighterInputFrame.Empty();
                _practiceAi.UpdateContext(Simulation.Fighters[1], Simulation.Fighters[0]);
                var p1 = _practiceAi.SampleInput(Simulation.CurrentTick + 1);
                Simulation.Step(p0, p1, allowControl);
            }
        }

        private void StepHostSimulation(float dt)
        {
            _simAccumulator += Mathf.Min(dt, 0.1f);
            while (_simAccumulator >= MatchConfig.FixedDeltaTime)
            {
                _simAccumulator -= MatchConfig.FixedDeltaTime;
                Rounds.Tick(Simulation, MatchConfig.FixedDeltaTime);

                bool allowControl = Rounds.Phase == MatchPhase.Fighting;
                var p0 = (!IsPaused && LocalInput != null)
                    ? LocalInput.SampleInput(Simulation.CurrentTick + 1)
                    : FighterInputFrame.Empty(Simulation.CurrentTick + 1);
                var p1 = _guestInputOnHost.SampleInput(Simulation.CurrentTick + 1);
                Simulation.Step(p0, p1, allowControl);
            }

            _syncAccumulator += dt;
            if (_syncAccumulator >= 1f / MatchConfig.StateSyncHz)
            {
                _syncAccumulator = 0f;
                BroadcastSnapshot();
            }
        }

        private void StepGuestInputAndSmoothing(float dt)
        {
            _guestInputAccumulator += Mathf.Min(dt, 0.1f);
            while (_guestInputAccumulator >= MatchConfig.FixedDeltaTime)
            {
                _guestInputAccumulator -= MatchConfig.FixedDeltaTime;
                if (LocalInput != null)
                {
                    _guestInputTick++;
                    FighterInputFrame frame = IsPaused
                        ? FighterInputFrame.Empty(_guestInputTick)
                        : LocalInput.SampleInput(_guestInputTick);

                    PushGuestInputHistory(frame);
                    _transport.Send(NetworkMessages.SerializeInputBatch(++_outboundSeq, _guestInputHistory, _guestInputHistoryCount));
                }
            }

            // Smooth velocity extrapolation between snapshot arrivals on Guest
            if (!_receivedSnapshotThisFrame && Rounds.Phase == MatchPhase.Fighting)
            {
                ExtrapolateFighterVisuals(Simulation.Fighters[0], dt);
                ExtrapolateFighterVisuals(Simulation.Fighters[1], dt);
            }
        }

        private void PushGuestInputHistory(FighterInputFrame frame)
        {
            int max = _guestInputHistory.Length;
            if (_guestInputHistoryCount < max)
            {
                _guestInputHistory[_guestInputHistoryCount++] = frame;
            }
            else
            {
                for (int i = 1; i < max; i++)
                    _guestInputHistory[i - 1] = _guestInputHistory[i];
                _guestInputHistory[max - 1] = frame;
            }
        }

        private static void ExtrapolateFighterVisuals(FighterState f, float dt)
        {
            if (f.ActionState == FighterActionState.HitStun) return;
            f.PosX = Mathf.Clamp(f.PosX + f.VelX * dt, -MatchConfig.ArenaHalfWidth, MatchConfig.ArenaHalfWidth);
            if (!f.IsGrounded || f.VelY > 0f)
            {
                f.VelY += MatchConfig.Gravity * dt;
                f.PosY = Mathf.Max(MatchConfig.GroundY, f.PosY + f.VelY * dt);
            }
        }

        private void ProcessIncomingPackets()
        {
            while (_transport.Incoming.TryDequeue(out var pkt))
            {
                if (!NetworkMessages.TryReadHeader(pkt.Data, out var type, out uint seq, out var br)) continue;
                using (br)
                {
                    _lastRemotePacketTime = Time.realtimeSinceStartup;

                    if (Role == NetworkRole.Host)
                    {
                        switch (type)
                        {
                            case PacketType.Ack:
                                if (NetworkMessages.TryReadAck(br, out uint hostAckSeq))
                                    AcknowledgePacket(hostAckSeq);
                                break;

                            case PacketType.Hello:
                                bool wasPausedDisconnect = Rounds.Phase == MatchPhase.PausedDisconnect;
                                bool isNewPeer = !IsConnected || wasPausedDisconnect || !InLobbyReadyPhase ||
                                                 _transport.RemoteEndPoint == null || !_transport.RemoteEndPoint.Equals(pkt.Sender);
                                _transport.SetRemoteEndPoint(pkt.Sender);
                                IsConnected = true;
                                ConnectTimedOut = false;
                                _discovery.Stop();
                                _transport.Send(NetworkMessages.SerializeSimple(PacketType.Welcome, ++_outboundSeq, "OK"), pkt.Sender);

                                if (isNewPeer)
                                {
                                    _lastRemoteLobbySeq = 0;
                                    _lastRemoteReturnSeq = 0;
                                    _pendingReliable.Clear();
                                    _guestInputOnHost.ResetBuffer();

                                    if (wasPausedDisconnect || !InLobbyReadyPhase)
                                    {
                                        InLobbyReadyPhase = true;
                                        HostReady = false;
                                        GuestReady = false;
                                        Rounds.Phase = MatchPhase.WaitingForPlayers;
                                        uint retSeq = ++_outboundSeq;
                                        SendReliable(NetworkMessages.SerializeSimple(PacketType.ReturnToLobby, retSeq), retSeq);
                                        OnReturnedToLobby?.Invoke();
                                    }

                                    uint loadoutSeq = ++_outboundSeq;
                                    SendReliable(NetworkMessages.SerializeLobbyLoadout(loadoutSeq, new LobbyLoadoutData
                                    {
                                        SelectedWeapon = HostWeapon,
                                        IsReady = HostReady
                                    }), loadoutSeq);
                                    SetStatus($"Guest connected ({pkt.Sender.Address}) — Select Weapons & Ready Up!");
                                    OnLobbyUpdated?.Invoke();
                                }
                                break;

                            case PacketType.LobbyLoadout:
                                SendAck(seq, pkt.Sender);
                                if (seq > _lastRemoteLobbySeq && NetworkMessages.TryReadLobbyLoadout(br, out var guestLoadout))
                                {
                                    _lastRemoteLobbySeq = seq;
                                    GuestWeapon = guestLoadout.SelectedWeapon;
                                    GuestReady = guestLoadout.IsReady;
                                    OnLobbyUpdated?.Invoke();
                                    CheckHostStartMatch();
                                }
                                break;

                            case PacketType.Input:
                                if (NetworkMessages.TryReadInputBatch(br, out var batch, out int batchCount))
                                    _guestInputOnHost.PushRemoteInputBatch(batch, batchCount);
                                break;

                            case PacketType.RematchRequest:
                                SendAck(seq, pkt.Sender);
                                if (Rounds.Phase == MatchPhase.MatchEnd)
                                {
                                    IsPaused = false;
                                    _pendingReliable.Clear();
                                    _processedHitIds.Clear();
                                    _guestInputOnHost.ClearPendingInputs();
                                    LocalInput?.ResetBuffer();
                                    Rounds.StartNewMatch(Simulation);
                                    uint startSeq = ++_outboundSeq;
                                    SendReliable(NetworkMessages.SerializeStartMatch(startSeq, HostWeapon, GuestWeapon), startSeq);
                                    BroadcastSnapshot();
                                }
                                break;

                            case PacketType.ReturnToLobby:
                                SendAck(seq, pkt.Sender);
                                if (seq > _lastRemoteReturnSeq)
                                {
                                    _lastRemoteReturnSeq = seq;
                                    IsPaused = false;
                                    InLobbyReadyPhase = true;
                                    HostReady = false;
                                    GuestReady = false;
                                    _pendingReliable.Clear();
                                    _processedHitIds.Clear();
                                    _guestInputOnHost.ClearPendingInputs();
                                    LocalInput?.ResetBuffer();
                                    Rounds.Phase = MatchPhase.WaitingForPlayers;
                                    SetStatus("Returned to Weapon Loadout & Ready-Up");
                                    OnReturnedToLobby?.Invoke();
                                    OnLobbyUpdated?.Invoke();
                                }
                                break;

                            case PacketType.Disconnect:
                                IsConnected = false;
                                _pendingReliable.Clear();
                                if (InLobbyReadyPhase)
                                {
                                    GuestReady = false;
                                    _discovery.StartBroadcasting(_hostDisplayName, MatchConfig.LanMatchPort);
                                    SetStatus("Guest left lobby. Waiting for Guest...");
                                    OnLobbyUpdated?.Invoke();
                                }
                                else
                                {
                                    Rounds.Phase = MatchPhase.PausedDisconnect;
                                    SetStatus("Guest disconnected.");
                                }
                                break;
                        }
                    }
                    else if (Role == NetworkRole.Guest)
                    {
                        switch (type)
                        {
                            case PacketType.Ack:
                                if (NetworkMessages.TryReadAck(br, out uint guestAckSeq))
                                    AcknowledgePacket(guestAckSeq);
                                break;

                            case PacketType.Welcome:
                                bool firstWelcome = !IsConnected;
                                IsConnected = true;
                                ConnectTimedOut = false;
                                _discovery.Stop();
                                if (firstWelcome)
                                {
                                    _lastReceivedStateSeq = 0;
                                    _lastRemoteLobbySeq = 0;
                                    _lastRemoteStartSeq = 0;
                                    _lastRemoteReturnSeq = 0;
                                    _pendingReliable.Clear();
                                    _processedHitIds.Clear();
                                    _connectElapsed = 0f;
                                    _helloRetryTimer = 0f;

                                    if (!InLobbyReadyPhase)
                                    {
                                        IsPaused = false;
                                        InLobbyReadyPhase = true;
                                        HostReady = false;
                                        GuestReady = false;
                                        LocalInput?.ResetBuffer();
                                        Rounds.Phase = MatchPhase.WaitingForPlayers;
                                        OnReturnedToLobby?.Invoke();
                                    }

                                    SetStatus("Connected to Host — Select Weapon & Ready Up!");
                                    uint loadoutSeq = ++_outboundSeq;
                                    SendReliable(NetworkMessages.SerializeLobbyLoadout(loadoutSeq, new LobbyLoadoutData
                                    {
                                        SelectedWeapon = GuestWeapon,
                                        IsReady = GuestReady
                                    }), loadoutSeq);
                                    OnLobbyUpdated?.Invoke();
                                }
                                break;

                            case PacketType.LobbyLoadout:
                                SendAck(seq, pkt.Sender);
                                if (seq > _lastRemoteLobbySeq && NetworkMessages.TryReadLobbyLoadout(br, out var hostLoadout))
                                {
                                    _lastRemoteLobbySeq = seq;
                                    HostWeapon = hostLoadout.SelectedWeapon;
                                    HostReady = hostLoadout.IsReady;
                                    OnLobbyUpdated?.Invoke();
                                }
                                break;

                            case PacketType.StartMatch:
                                SendAck(seq, pkt.Sender);
                                if (seq > _lastRemoteStartSeq && NetworkMessages.TryReadStartMatch(br, out var hw, out var gw))
                                {
                                    _lastRemoteStartSeq = seq;
                                    TransitionGuestToMatch(hw, gw);
                                }
                                break;

                            case PacketType.ReturnToLobby:
                                SendAck(seq, pkt.Sender);
                                if (seq > _lastRemoteReturnSeq)
                                {
                                    _lastRemoteReturnSeq = seq;
                                    IsPaused = false;
                                    InLobbyReadyPhase = true;
                                    HostReady = false;
                                    GuestReady = false;
                                    _pendingReliable.Clear();
                                    _processedHitIds.Clear();
                                    LocalInput?.ResetBuffer();
                                    Rounds.Phase = MatchPhase.WaitingForPlayers;
                                    SetStatus("Returned to Weapon Loadout & Ready-Up");
                                    OnReturnedToLobby?.Invoke();
                                    OnLobbyUpdated?.Invoke();
                                }
                                break;

                            case PacketType.MatchState:
                                if (seq > _lastReceivedStateSeq && NetworkMessages.TryReadMatchState(br, seq, out var snap))
                                {
                                    _lastReceivedStateSeq = seq;
                                    _receivedSnapshotThisFrame = true;
                                    if (InLobbyReadyPhase &&
                                        (snap.Phase == MatchPhase.RoundIntro ||
                                         snap.Phase == MatchPhase.Fighting ||
                                         snap.Phase == MatchPhase.RoundEnd))
                                    {
                                        TransitionGuestToMatch(snap.Fighter0.EquippedWeapon, snap.Fighter1.EquippedWeapon);
                                    }
                                    ApplyGuestSnapshot(snap);
                                }
                                break;

                            case PacketType.HitEvent:
                                SendAck(seq, pkt.Sender);
                                if (NetworkMessages.TryReadHitEvent(br, out var evt) && _processedHitIds.Add(evt.EventId))
                                {
                                    OnHitFeedback?.Invoke(evt);
                                }
                                break;

                            case PacketType.Disconnect:
                                IsConnected = false;
                                _pendingReliable.Clear();
                                if (InLobbyReadyPhase)
                                {
                                    HostReady = false;
                                    GuestReady = false;
                                    SetStatus("Host left lobby.");
                                    OnLobbyUpdated?.Invoke();
                                }
                                else
                                {
                                    Rounds.Phase = MatchPhase.PausedDisconnect;
                                    SetStatus("Host disconnected.");
                                }
                                break;
                        }
                    }
                }
            }
        }

        private void TransitionGuestToMatch(WeaponType hw, WeaponType gw)
        {
            bool wasInLobby = InLobbyReadyPhase;
            HostWeapon = hw;
            GuestWeapon = gw;
            InLobbyReadyPhase = false;
            HostReady = false;
            GuestReady = false;
            IsPaused = false;
            _guestInputAccumulator = 0f;
            _processedHitIds.Clear();
            LocalInput?.ResetBuffer();
            Simulation.SetFighterWeapons(HostWeapon, GuestWeapon);
            if (wasInLobby || Rounds.Phase == MatchPhase.MatchEnd || Rounds.Phase == MatchPhase.PausedDisconnect)
            {
                Rounds.StartNewMatch(Simulation);
            }
            SetStatus("Match Started by Host");
            if (wasInLobby)
                OnMatchStarted?.Invoke();
        }

        private void SendReliable(byte[] data, uint seq)
        {
            _transport.Send(data);
            if (_transport.RemoteEndPoint != null)
            {
                _pendingReliable.Add(new PendingReliablePacket
                {
                    Sequence = seq,
                    Data = data,
                    NextRetryTime = Time.realtimeSinceStartup + 0.14f,
                    RetriesLeft = 22
                });
            }
        }

        private void ProcessReliableRetries()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = _pendingReliable.Count - 1; i >= 0; i--)
            {
                var p = _pendingReliable[i];
                if (now >= p.NextRetryTime)
                {
                    _transport.Send(p.Data);
                    p.RetriesLeft--;
                    if (p.RetriesLeft <= 0)
                        _pendingReliable.RemoveAt(i);
                    else
                    {
                        p.NextRetryTime = now + 0.14f;
                        _pendingReliable[i] = p;
                    }
                }
            }
        }

        private void AcknowledgePacket(uint ackSeq)
        {
            for (int i = _pendingReliable.Count - 1; i >= 0; i--)
            {
                if (_pendingReliable[i].Sequence == ackSeq)
                    _pendingReliable.RemoveAt(i);
            }
        }

        private void SendAck(uint targetSeq, System.Net.IPEndPoint sender)
        {
            _transport.Send(NetworkMessages.SerializeAck(++_outboundSeq, targetSeq), sender);
        }

        private void HandleHostHitResolved(HitEvent evt)
        {
            if (Role == NetworkRole.Host && IsConnected)
            {
                uint seq = ++_outboundSeq;
                SendReliable(NetworkMessages.SerializeHitEvent(seq, evt), seq);
            }
            OnHitFeedback?.Invoke(evt);
        }

        private void BroadcastSnapshot()
        {
            var snap = new MatchStateSnapshot
            {
                Sequence = ++_outboundSeq,
                ServerTick = Simulation.CurrentTick,
                CurrentRound = (byte)Rounds.CurrentRound,
                RoundTimer = Rounds.RoundTimer,
                Phase = Rounds.Phase,
                LastRoundWinner = (sbyte)Rounds.LastRoundWinner,
                MatchWinner = (sbyte)Rounds.MatchWinner,
                Fighter0 = ToSnapshot(Simulation.Fighters[0]),
                Fighter1 = ToSnapshot(Simulation.Fighters[1])
            };
            _transport.Send(NetworkMessages.SerializeMatchState(snap.Sequence, snap));
        }

        private void ApplyGuestSnapshot(MatchStateSnapshot snap)
        {
            Rounds.SetFromSnapshot(snap.CurrentRound, snap.RoundTimer, snap.Phase, snap.LastRoundWinner, snap.MatchWinner);
            ApplyFighterSnapshot(0, Simulation.Fighters[0], snap.Fighter0);
            ApplyFighterSnapshot(1, Simulation.Fighters[1], snap.Fighter1);
        }

        private void ApplyFighterSnapshot(int idx, FighterState target, FighterSnapshot s)
        {
            bool newAttack = s.ActionState == FighterActionState.Attack &&
                             (target.ActionState != FighterActionState.Attack ||
                              target.ActiveMoveId != s.ActiveMoveId ||
                              s.MoveFrame < target.MoveFrame);
            bool newJump = target.ActionState != FighterActionState.Jump &&
                           s.ActionState == FighterActionState.Jump;

            float distX = Mathf.Abs(target.PosX - s.PosX);
            target.PosX = distX > 1.2f ? s.PosX : Mathf.Lerp(target.PosX, s.PosX, 0.72f);
            target.PosY = Mathf.Lerp(target.PosY, s.PosY, 0.75f);
            target.VelX = s.VelX;
            target.VelY = s.VelY;
            target.Facing = s.Facing;
            target.Health = s.Health;
            target.MaxHealth = s.MaxHealth;
            target.RoundsWon = s.RoundsWon;
            target.ComboCount = s.ComboCount;
            target.EquippedWeapon = s.EquippedWeapon;
            target.ActionState = s.ActionState;
            target.ActiveMoveId = s.ActiveMoveId;
            target.ActiveAnimationKey = s.ActiveAnimationKey;
            target.MoveFrame = s.MoveFrame;

            if (newAttack && Simulation.MoveDb.TryGetMove(s.ActiveMoveId, out var mv))
            {
                OnRemoteMoveStarted?.Invoke(idx, mv.SwingSfxKey);
            }
            if (newJump)
            {
                OnRemoteJump?.Invoke(idx);
            }
        }

        private static FighterSnapshot ToSnapshot(FighterState f) => new FighterSnapshot
        {
            PosX = f.PosX,
            PosY = f.PosY,
            VelX = f.VelX,
            VelY = f.VelY,
            Facing = (sbyte)f.Facing,
            Health = f.Health,
            MaxHealth = f.MaxHealth,
            RoundsWon = (byte)f.RoundsWon,
            ComboCount = (byte)f.ComboCount,
            EquippedWeapon = f.EquippedWeapon,
            ActionState = f.ActionState,
            ActiveMoveId = f.ActiveMoveId,
            ActiveAnimationKey = f.ActiveAnimationKey,
            MoveFrame = (ushort)f.MoveFrame,
            StatusFlags = f.ToStatusFlags()
        };

        private void UpdateViews()
        {
            _fighter0View?.SyncFromState(Simulation.Fighters[0]);
            _fighter1View?.SyncFromState(Simulation.Fighters[1]);
        }

        public void ShutdownNetwork()
        {
            if (IsConnected && _transport.RemoteEndPoint != null)
            {
                _transport.Send(NetworkMessages.SerializeSimple(PacketType.Disconnect, ++_outboundSeq));
            }
            _discovery.Stop();
            _transport.Stop();
            IsConnected = false;
            InLobbyReadyPhase = false;
            HostReady = false;
            GuestReady = false;
            IsPaused = false;
            ConnectTimedOut = false;
            Role = NetworkRole.None;
            Rounds.Phase = MatchPhase.WaitingForPlayers;
            _lastReceivedStateSeq = 0;
            _lastRemoteLobbySeq = 0;
            _lastRemoteStartSeq = 0;
            _lastRemoteReturnSeq = 0;
            _guestInputTick = 0;
            _guestInputHistoryCount = 0;
            _guestInputAccumulator = 0f;
            _guestInputOnHost.ResetBuffer();
            _processedHitIds.Clear();
            _pendingReliable.Clear();
        }

        private void OnDestroy() => ShutdownNetwork();
    }
}
