using System;

namespace ProjectCypher.Combat
{
    public enum FighterActionState
    {
        Idle = 0,
        WalkForward = 1,
        WalkBackward = 2,
        Duck = 3,
        Jump = 4,
        Block = 5,
        Attack = 6,
        HitStun = 7,
        Knockdown = 8,
        GetUp = 9,
        Victory = 10,
        Defeat = 11
    }

    public enum MoveCategory
    {
        Movement,
        Punch,
        Kick,
        Weapon,
        Ranged,
        Magic,
        Defense,
        Reaction
    }

    public enum HitHeight
    {
        Low,
        Mid,
        High
    }

    public enum MatchPhase
    {
        WaitingForPlayers = 0,
        RoundIntro = 1,
        Fighting = 2,
        RoundEnd = 3,
        MatchEnd = 4,
        PausedDisconnect = 5
    }

    [Flags]
    public enum InputButtons : ushort
    {
        None   = 0,
        Punch  = 1 << 0,
        Kick   = 1 << 1,
        Weapon = 1 << 2,
        Ranged = 1 << 3,
        Magic  = 1 << 4,
        Block  = 1 << 5,
        Jump   = 1 << 6,
        Duck   = 1 << 7
    }

    [Flags]
    public enum FighterStatusFlags : byte
    {
        None       = 0,
        Grounded   = 1 << 0,
        Blocking   = 1 << 1,
        Stunned    = 1 << 2,
        Knockdown  = 1 << 3,
        Invincible = 1 << 4,
        Attacking  = 1 << 5
    }
}
