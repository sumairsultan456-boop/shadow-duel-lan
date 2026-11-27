using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectCypher.Combat
{
    public enum WeaponType : byte
    {
        Unarmed = 0,
        Katana = 1,
        Nunchaku = 2
    }

    [Serializable]
    public class WeaponDefinition
    {
        public WeaponType Type;
        public string WeaponXmlName;
        public string IdleAnimKey;
        public string SlashMoveId;
        public string HeavySlashMoveId;
        public string SwingSfxKey;
        public string ImpactSfxKey;
        public float RangeMultiplier = 1f;
        public float DamageMultiplier = 1f;
    }

    public static class WeaponCatalog
    {
        private static readonly Dictionary<WeaponType, WeaponDefinition> Weapons = new Dictionary<WeaponType, WeaponDefinition>
        {
            [WeaponType.Unarmed] = new WeaponDefinition
            {
                Type = WeaponType.Unarmed,
                WeaponXmlName = string.Empty,
                IdleAnimKey = "stance_idle",
                SlashMoveId = "punch_high",
                HeavySlashMoveId = "punch_uppercut",
                SwingSfxKey = "swish1",
                ImpactSfxKey = "hit1",
                RangeMultiplier = 1.0f,
                DamageMultiplier = 1.0f
            },
            [WeaponType.Katana] = new WeaponDefinition
            {
                Type = WeaponType.Katana,
                WeaponXmlName = "weapon_katana",
                IdleAnimKey = "katana_stance_idle",
                SlashMoveId = "katana_slash",
                HeavySlashMoveId = "katana_heavy_slash",
                SwingSfxKey = "swish_sword1",
                ImpactSfxKey = "sword_pierce",
                RangeMultiplier = 1.35f,
                DamageMultiplier = 1.25f
            },
            [WeaponType.Nunchaku] = new WeaponDefinition
            {
                Type = WeaponType.Nunchaku,
                WeaponXmlName = "weapon_nunchaku",
                IdleAnimKey = "nunchaku_stance_idle",
                SlashMoveId = "nunchaku_slash",
                HeavySlashMoveId = "nunchaku_heavy_slash",
                SwingSfxKey = "swish_nunchaku1",
                ImpactSfxKey = "hit2",
                RangeMultiplier = 1.15f,
                DamageMultiplier = 1.15f
            }
        };

        public static WeaponDefinition Get(WeaponType type) =>
            Weapons.TryGetValue(type, out var def) ? def : Weapons[WeaponType.Katana];
    }
}
