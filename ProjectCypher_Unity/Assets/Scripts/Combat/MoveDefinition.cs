using System;
using System.Collections.Generic;

namespace ProjectCypher.Combat
{
    [Serializable]
    public struct HitboxWindow
    {
        public int StartFrame;
        public int EndFrame;
        public float OffsetX;
        public float OffsetY;
        public float Width;
        public float Height;
        public float Damage;
        public float KnockbackX;
        public float KnockbackY;
        public int HitStunFrames;
        public int BlockStunFrames;
        public HitHeight HeightType;
        public bool CausesKnockdown;
    }

    [Serializable]
    public class MoveDefinition
    {
        public string MoveId;
        public string AnimationKey;
        public WeaponType RequiredWeapon = WeaponType.Unarmed; // Unarmed = any weapon can use (punches/kicks)
        public bool WeaponSpecific;
        public MoveCategory Category;
        public int TotalFrames;
        public int CancelWindowStartFrame;
        public float HorizontalImpulse;
        public int ImpulseStartFrame;
        public InputButtons TriggerButton;
        public sbyte RequiredDirX; // 0 = any, 1 = forward, -1 = back
        public sbyte RequiredDirY; // 0 = neutral, 1 = up, -1 = down
        public bool RequiresGrounded = true;
        public string SwingSfxKey = "swish1";
        public string[] ChainNextMoveIds = Array.Empty<string>();
        public List<HitboxWindow> Hitboxes = new List<HitboxWindow>();
    }
}
