using System;
using System.IO;
using System.Text;
using ProjectCypher.Combat;

namespace ProjectCypher.Networking
{
    public enum PacketType : byte
    {
        Hello = 1,
        Welcome = 2,
        Input = 3,
        MatchState = 4,
        HitEvent = 5,
        Heartbeat = 6,
        Disconnect = 7,
        RematchRequest = 8,
        LobbyLoadout = 9,
        StartMatch = 10,
        ReturnToLobby = 11,
        Ack = 12
    }

    public struct LobbyLoadoutData
    {
        public WeaponType SelectedWeapon;
        public bool IsReady;
    }

    public struct FighterSnapshot
    {
        public float PosX;
        public float PosY;
        public float VelX;
        public float VelY;
        public sbyte Facing;
        public float Health;
        public float MaxHealth;
        public byte RoundsWon;
        public byte ComboCount;
        public WeaponType EquippedWeapon;
        public FighterActionState ActionState;
        public string ActiveMoveId;
        public string ActiveAnimationKey;
        public ushort MoveFrame;
        public FighterStatusFlags StatusFlags;
    }

    public struct MatchStateSnapshot
    {
        public uint Sequence;
        public uint ServerTick;
        public byte CurrentRound;
        public float RoundTimer;
        public MatchPhase Phase;
        public sbyte LastRoundWinner;
        public sbyte MatchWinner;
        public FighterSnapshot Fighter0;
        public FighterSnapshot Fighter1;
    }

    /// <summary>
    /// Hardened binary LAN protocol with magic header, protocol version, sequence numbers,
    /// finite-float validation, and strict payload bounds checking.
    /// </summary>
    public static class NetworkMessages
    {
        public const uint ProtocolMagic = 0x43595048; // "CYPH"
        public const byte ProtocolVersion = 2;

        public static byte[] SerializeSimple(PacketType type, uint seq, string payload = "")
        {
            using var ms = new MemoryStream(64);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, type, seq);
            bw.Write(payload ?? string.Empty);
            return ms.ToArray();
        }

        public static byte[] SerializeAck(uint seq, uint ackedSeq)
        {
            using var ms = new MemoryStream(16);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.Ack, seq);
            bw.Write(ackedSeq);
            return ms.ToArray();
        }

        public static byte[] SerializeLobbyLoadout(uint seq, LobbyLoadoutData loadout)
        {
            using var ms = new MemoryStream(24);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.LobbyLoadout, seq);
            bw.Write((byte)loadout.SelectedWeapon);
            bw.Write(loadout.IsReady);
            return ms.ToArray();
        }

        public static byte[] SerializeStartMatch(uint seq, WeaponType hostWeapon, WeaponType guestWeapon)
        {
            using var ms = new MemoryStream(24);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.StartMatch, seq);
            bw.Write((byte)hostWeapon);
            bw.Write((byte)guestWeapon);
            return ms.ToArray();
        }

        public static byte[] SerializeInput(uint seq, FighterInputFrame input)
        {
            return SerializeInputBatch(seq, new[] { input }, 1);
        }

        public static byte[] SerializeInputBatch(uint seq, FighterInputFrame[] frames, int count)
        {
            int safeCount = ClampInt(count, 0, frames != null ? frames.Length : 0);
            if (safeCount > 8) safeCount = 8;
            using var ms = new MemoryStream(16 + safeCount * 10);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.Input, seq);
            bw.Write((byte)safeCount);
            for (int i = 0; i < safeCount; i++)
            {
                FighterInputFrame input = frames[i];
                bw.Write(input.Tick);
                bw.Write(input.MoveX);
                bw.Write(input.MoveY);
                bw.Write((ushort)input.HeldButtons);
                bw.Write((ushort)input.PressedButtons);
            }
            return ms.ToArray();
        }

        public static byte[] SerializeMatchState(uint seq, MatchStateSnapshot snap)
        {
            using var ms = new MemoryStream(220);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.MatchState, seq);
            bw.Write(snap.ServerTick);
            bw.Write(snap.CurrentRound);
            bw.Write(snap.RoundTimer);
            bw.Write((byte)snap.Phase);
            bw.Write(snap.LastRoundWinner);
            bw.Write(snap.MatchWinner);
            WriteFighter(bw, snap.Fighter0);
            WriteFighter(bw, snap.Fighter1);
            return ms.ToArray();
        }

        public static byte[] SerializeHitEvent(uint seq, HitEvent evt)
        {
            using var ms = new MemoryStream(40);
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            WriteHeader(bw, PacketType.HitEvent, seq);
            bw.Write(evt.EventId);
            bw.Write((byte)evt.AttackerIndex);
            bw.Write((byte)evt.DefenderIndex);
            bw.Write(evt.Damage);
            bw.Write(evt.WasBlocked);
            bw.Write(evt.HitX);
            bw.Write(evt.HitY);
            bw.Write(evt.CausedKnockdown);
            bw.Write((byte)evt.ComboCount);
            return ms.ToArray();
        }

        public static bool TryReadHeader(byte[] data, out PacketType type, out uint seq, out BinaryReader reader)
        {
            type = 0;
            seq = 0;
            reader = null;
            if (data == null || data.Length < 10 || data.Length > 1024) return false;

            var ms = new MemoryStream(data);
            var br = new BinaryReader(ms, Encoding.UTF8);
            uint magic = br.ReadUInt32();
            byte ver = br.ReadByte();
            byte rawType = br.ReadByte();
            uint packetSeq = br.ReadUInt32();

            if (magic != ProtocolMagic || ver != ProtocolVersion || rawType < 1 || rawType > 12)
            {
                br.Dispose();
                return false;
            }

            type = (PacketType)rawType;
            seq = packetSeq;
            reader = br;
            return true;
        }

        public static bool TryReadAck(BinaryReader br, out uint ackedSeq)
        {
            ackedSeq = 0;
            try
            {
                ackedSeq = br.ReadUInt32();
                return true;
            }
            catch { return false; }
        }

        public static bool TryReadLobbyLoadout(BinaryReader br, out LobbyLoadoutData loadout)
        {
            loadout = default;
            try
            {
                byte w = br.ReadByte();
                if (w > 2) w = 1;
                loadout.SelectedWeapon = (WeaponType)w;
                loadout.IsReady = br.ReadBoolean();
                return true;
            }
            catch { return false; }
        }

        public static bool TryReadStartMatch(BinaryReader br, out WeaponType hostWeapon, out WeaponType guestWeapon)
        {
            hostWeapon = WeaponType.Katana;
            guestWeapon = WeaponType.Nunchaku;
            try
            {
                hostWeapon = (WeaponType)ClampInt((int)br.ReadByte(), 0, 2);
                guestWeapon = (WeaponType)ClampInt((int)br.ReadByte(), 0, 2);
                return true;
            }
            catch { return false; }
        }

        public static bool TryReadInputBatch(BinaryReader br, out FighterInputFrame[] frames, out int count)
        {
            frames = Array.Empty<FighterInputFrame>();
            count = 0;
            try
            {
                byte rawCount = br.ReadByte();
                if (rawCount == 0 || rawCount > 8) return false;
                frames = new FighterInputFrame[rawCount];
                for (int i = 0; i < rawCount; i++)
                {
                    var f = FighterInputFrame.Empty();
                    f.Tick = br.ReadUInt32();
                    sbyte mx = br.ReadSByte();
                    sbyte my = br.ReadSByte();
                    f.MoveX = (sbyte)ClampInt((int)mx, -1, 1);
                    f.MoveY = (sbyte)ClampInt((int)my, -1, 1);
                    f.HeldButtons = (InputButtons)br.ReadUInt16();
                    f.PressedButtons = (InputButtons)br.ReadUInt16();
                    frames[i] = f;
                }
                count = rawCount;
                return true;
            }
            catch { return false; }
        }

        public static bool TryReadInput(BinaryReader br, out FighterInputFrame input)
        {
            input = FighterInputFrame.Empty();
            if (TryReadInputBatch(br, out var frames, out int count) && count > 0)
            {
                input = frames[count - 1];
                return true;
            }
            return false;
        }

        public static bool TryReadMatchState(BinaryReader br, uint seq, out MatchStateSnapshot snap)
        {
            snap = default;
            try
            {
                snap.Sequence = seq;
                snap.ServerTick = br.ReadUInt32();
                snap.CurrentRound = br.ReadByte();
                snap.RoundTimer = SanitizeFloat(br.ReadSingle(), 0f, 999f);
                snap.Phase = (MatchPhase)ClampInt((int)br.ReadByte(), 0, 5);
                snap.LastRoundWinner = br.ReadSByte();
                snap.MatchWinner = br.ReadSByte();
                snap.Fighter0 = ReadFighter(br);
                snap.Fighter1 = ReadFighter(br);
                return true;
            }
            catch { return false; }
        }

        public static bool TryReadHitEvent(BinaryReader br, out HitEvent evt)
        {
            evt = default;
            try
            {
                evt.EventId = br.ReadUInt32();
                evt.AttackerIndex = br.ReadByte();
                evt.DefenderIndex = br.ReadByte();
                evt.Damage = SanitizeFloat(br.ReadSingle(), 0f, 500f);
                evt.WasBlocked = br.ReadBoolean();
                evt.HitX = SanitizeFloat(br.ReadSingle(), -20f, 20f);
                evt.HitY = SanitizeFloat(br.ReadSingle(), -5f, 20f);
                evt.CausedKnockdown = br.ReadBoolean();
                evt.ComboCount = br.ReadByte();
                return true;
            }
            catch { return false; }
        }

        private static void WriteHeader(BinaryWriter bw, PacketType type, uint seq)
        {
            bw.Write(ProtocolMagic);
            bw.Write(ProtocolVersion);
            bw.Write((byte)type);
            bw.Write(seq);
        }

        private static void WriteFighter(BinaryWriter bw, FighterSnapshot f)
        {
            bw.Write(f.PosX);
            bw.Write(f.PosY);
            bw.Write(f.VelX);
            bw.Write(f.VelY);
            bw.Write(f.Facing);
            bw.Write(f.Health);
            bw.Write(f.MaxHealth);
            bw.Write(f.RoundsWon);
            bw.Write(f.ComboCount);
            bw.Write((byte)f.EquippedWeapon);
            bw.Write((byte)f.ActionState);
            bw.Write(f.ActiveMoveId ?? string.Empty);
            bw.Write(f.ActiveAnimationKey ?? string.Empty);
            bw.Write(f.MoveFrame);
            bw.Write((byte)f.StatusFlags);
        }

        private static FighterSnapshot ReadFighter(BinaryReader br) => new FighterSnapshot
        {
            PosX = SanitizeFloat(br.ReadSingle(), -20f, 20f),
            PosY = SanitizeFloat(br.ReadSingle(), -5f, 20f),
            VelX = SanitizeFloat(br.ReadSingle(), -50f, 50f),
            VelY = SanitizeFloat(br.ReadSingle(), -50f, 50f),
            Facing = (sbyte)(br.ReadSByte() >= 0 ? 1 : -1),
            Health = SanitizeFloat(br.ReadSingle(), 0f, 500f),
            MaxHealth = SanitizeFloat(br.ReadSingle(), 1f, 500f),
            RoundsWon = br.ReadByte(),
            ComboCount = br.ReadByte(),
            EquippedWeapon = (WeaponType)ClampInt((int)br.ReadByte(), 0, 2),
            ActionState = (FighterActionState)ClampInt((int)br.ReadByte(), 0, 11),
            ActiveMoveId = br.ReadString(),
            ActiveAnimationKey = br.ReadString(),
            MoveFrame = br.ReadUInt16(),
            StatusFlags = (FighterStatusFlags)br.ReadByte()
        };

        private static float SanitizeFloat(float v, float min, float max)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return min;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static int ClampInt(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
