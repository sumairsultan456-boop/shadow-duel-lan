using System;
using ProjectCypher.Core;

namespace ProjectCypher.Combat
{
    [Serializable]
    public class FighterState
    {
        public int PlayerIndex;
        public float PosX;
        public float PosY;
        public float VelX;
        public float VelY;
        public int Facing = 1; // +1 facing right, -1 facing left

        public float Health = MatchConfig.DefaultMaxHealth;
        public float MaxHealth = MatchConfig.DefaultMaxHealth;
        public int RoundsWon;
        public int ComboCount;

        public WeaponType EquippedWeapon = WeaponType.Katana;
        public FighterActionState ActionState = FighterActionState.Idle;
        public string ActiveMoveId = string.Empty;
        public string ActiveAnimationKey = "stance_idle";
        public int MoveFrame;
        public int WindowsHitMask; // Bitmask per hitbox window so multi-hit moves work without repeat hits per window
        public int StunFramesRemaining;
        public int KnockdownFramesRemaining;

        // Short per-fighter input buffer for responsive touch combos/cancels
        [NonSerialized] public InputButtons BufferedButtons;
        [NonSerialized] public sbyte BufferedMoveX;
        [NonSerialized] public sbyte BufferedMoveY;
        [NonSerialized] public int BufferFramesRemaining;

        public float HurtboxWidth = 0.75f;
        public float HurtboxHeight = 1.85f;
        public float DuckHurtboxHeight = 1.10f;

        public bool IsGrounded => PosY <= MatchConfig.GroundY + 0.001f;
        public bool IsAlive => Health > 0f;

        public bool IsBlocking => ActionState == FighterActionState.Block;
        public bool IsCrouchBlocking => ActionState == FighterActionState.Block && ActiveAnimationKey == "middle_block";
        public bool IsStunned => ActionState == FighterActionState.HitStun;
        public bool IsKnockedDown => ActionState == FighterActionState.Knockdown || ActionState == FighterActionState.GetUp;

        public float CurrentHurtboxHeight =>
            (ActionState == FighterActionState.Duck || IsCrouchBlocking) ? DuckHurtboxHeight : HurtboxHeight;

        public void ClearInputBuffer()
        {
            BufferedButtons = InputButtons.None;
            BufferedMoveX = 0;
            BufferedMoveY = 0;
            BufferFramesRemaining = 0;
        }

        public FighterStatusFlags ToStatusFlags()
        {
            FighterStatusFlags flags = FighterStatusFlags.None;
            if (IsGrounded) flags |= FighterStatusFlags.Grounded;
            if (IsBlocking) flags |= FighterStatusFlags.Blocking;
            if (IsStunned) flags |= FighterStatusFlags.Stunned;
            if (IsKnockedDown) flags |= FighterStatusFlags.Knockdown;
            if (ActionState == FighterActionState.Attack) flags |= FighterStatusFlags.Attacking;
            return flags;
        }

        public void ResetForRound(float startX, int facing)
        {
            PosX = startX;
            PosY = MatchConfig.GroundY;
            VelX = 0f;
            VelY = 0f;
            Facing = facing;
            Health = MaxHealth;
            ComboCount = 0;
            ActionState = FighterActionState.Idle;
            ActiveMoveId = string.Empty;
            ActiveAnimationKey = WeaponCatalog.Get(EquippedWeapon).IdleAnimKey;
            MoveFrame = 0;
            WindowsHitMask = 0;
            StunFramesRemaining = 0;
            KnockdownFramesRemaining = 0;
            ClearInputBuffer();
        }
    }
}
