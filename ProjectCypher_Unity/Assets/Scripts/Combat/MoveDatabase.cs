using System.Collections.Generic;

namespace ProjectCypher.Combat
{
    /// <summary>
    /// Data-driven MoveDatabase calibrated to the exact frame counts of the 40 decoded
    /// Shadow Fight 2 .bin animations and moves.xml Attack intervals (scaled 2x for 60Hz).
    /// Supports Unarmed, Katana, and Nunchaku movesets + directional attacks + multi-hit combos.
    /// </summary>
    public class MoveDatabase
    {
        private readonly Dictionary<string, MoveDefinition> _moves = new Dictionary<string, MoveDefinition>();
        private readonly List<MoveDefinition> _attackPriorityList = new List<MoveDefinition>();

        public MoveDatabase()
        {
            RegisterAuthenticMoveset();
        }

        public void RegisterMove(MoveDefinition move)
        {
            _moves[move.MoveId] = move;
            if (move.TriggerButton != InputButtons.None)
            {
                _attackPriorityList.Add(move);
            }
        }

        public bool TryGetMove(string moveId, out MoveDefinition move)
        {
            if (string.IsNullOrEmpty(moveId))
            {
                move = null;
                return false;
            }
            return _moves.TryGetValue(moveId, out move);
        }

        public MoveDefinition FindTriggeredMove(
            FighterInputFrame input,
            int facing,
            bool grounded,
            WeaponType equippedWeapon,
            string currentMoveId,
            int currentFrame)
        {
            if (!string.IsNullOrEmpty(currentMoveId) && _moves.TryGetValue(currentMoveId, out var current))
            {
                if (currentFrame >= current.CancelWindowStartFrame && current.ChainNextMoveIds != null)
                {
                    foreach (var nextId in current.ChainNextMoveIds)
                    {
                        if (_moves.TryGetValue(nextId, out var nextMove) &&
                            MatchesInput(nextMove, input, facing, grounded, equippedWeapon))
                        {
                            return nextMove;
                        }
                    }
                }
                return null;
            }

            MoveDefinition bestMatch = null;
            int bestScore = -1;

            foreach (var move in _attackPriorityList)
            {
                if (!MatchesInput(move, input, facing, grounded, equippedWeapon)) continue;
                int specificity = (move.WeaponSpecific ? 4 : 0) +
                                  (move.RequiredDirX != 0 ? 2 : 0) +
                                  (move.RequiredDirY != 0 ? 2 : 0);
                if (specificity > bestScore)
                {
                    bestScore = specificity;
                    bestMatch = move;
                }
            }

            return bestMatch;
        }

        private static bool MatchesInput(
            MoveDefinition move,
            FighterInputFrame input,
            int facing,
            bool grounded,
            WeaponType equippedWeapon)
        {
            if (move.RequiresGrounded != grounded) return false;
            if (move.WeaponSpecific && move.RequiredWeapon != equippedWeapon) return false;
            if (!input.HasPressed(move.TriggerButton)) return false;

            if (move.RequiredDirX != 0)
            {
                int relativeX = input.MoveX * facing;
                if (relativeX != move.RequiredDirX) return false;
            }

            if (move.RequiredDirY != 0 && input.MoveY != move.RequiredDirY) return false;
            return true;
        }

        private void RegisterAuthenticMoveset()
        {
            // ================= UNARMED PUNCHES & KICKS =================
            RegisterMove(new MoveDefinition
            {
                MoveId = "punch_high",
                AnimationKey = "high_punch", // 12 frames @ 30fps -> 24 ticks @ 60Hz
                Category = MoveCategory.Punch,
                TotalFrames = 24,
                CancelWindowStartFrame = 12,
                HorizontalImpulse = 1.6f,
                ImpulseStartFrame = 4,
                TriggerButton = InputButtons.Punch,
                SwingSfxKey = "swish1",
                ChainNextMoveIds = new[] { "punch_double" },
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 8, EndFrame = 12, OffsetX = 0.85f, OffsetY = 1.35f,
                        Width = 0.9f, Height = 0.45f, Damage = 7f, KnockbackX = 2.4f, KnockbackY = 0f,
                        HitStunFrames = 14, BlockStunFrames = 8, HeightType = HitHeight.High
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "punch_double",
                AnimationKey = "double_punch", // 26 frames @ 30fps -> 52 ticks @ 60Hz; moves.xml intervals [6..8] & [15..17]
                Category = MoveCategory.Punch,
                TotalFrames = 52,
                CancelWindowStartFrame = 38,
                HorizontalImpulse = 2.4f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Punch,
                SwingSfxKey = "swish2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 12, EndFrame = 16, OffsetX = 0.90f, OffsetY = 1.30f,
                        Width = 0.95f, Height = 0.50f, Damage = 6f, KnockbackX = 1.8f, KnockbackY = 0f,
                        HitStunFrames = 14, BlockStunFrames = 8, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 30, EndFrame = 35, OffsetX = 1.00f, OffsetY = 1.28f,
                        Width = 1.05f, Height = 0.55f, Damage = 9f, KnockbackX = 3.8f, KnockbackY = 1.0f,
                        HitStunFrames = 18, BlockStunFrames = 10, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "punch_uppercut",
                AnimationKey = "upper_cut", // 27 frames @ 30fps -> 54 ticks @ 60Hz; moves.xml [9..12]
                Category = MoveCategory.Punch,
                TotalFrames = 54,
                CancelWindowStartFrame = 36,
                HorizontalImpulse = 2.1f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Punch,
                RequiredDirY = 1,
                SwingSfxKey = "swish2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 18, EndFrame = 25, OffsetX = 0.88f, OffsetY = 1.45f,
                        Width = 0.95f, Height = 0.85f, Damage = 14f, KnockbackX = 3.4f, KnockbackY = 5.2f,
                        HitStunFrames = 22, BlockStunFrames = 12, HeightType = HitHeight.High, CausesKnockdown = true
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "kick_front",
                AnimationKey = "front_kick", // 26 frames -> 52 ticks; moves.xml [8..9]
                Category = MoveCategory.Kick,
                TotalFrames = 52,
                CancelWindowStartFrame = 26,
                HorizontalImpulse = 2.2f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Kick,
                SwingSfxKey = "swish1",
                ChainNextMoveIds = new[] { "kick_high" },
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 15, EndFrame = 20, OffsetX = 1.05f, OffsetY = 1.05f,
                        Width = 1.15f, Height = 0.50f, Damage = 10f, KnockbackX = 3.8f, KnockbackY = 0f,
                        HitStunFrames = 16, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "kick_high",
                AnimationKey = "high_kick", // 21 frames -> 42 ticks; moves.xml [6..8]
                Category = MoveCategory.Kick,
                TotalFrames = 42,
                CancelWindowStartFrame = 28,
                HorizontalImpulse = 2.5f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Kick,
                SwingSfxKey = "swish2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 12, EndFrame = 18, OffsetX = 1.10f, OffsetY = 1.45f,
                        Width = 1.20f, Height = 0.55f, Damage = 14f, KnockbackX = 5.0f, KnockbackY = 1.8f,
                        HitStunFrames = 20, BlockStunFrames = 11, HeightType = HitHeight.High
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "kick_sweep",
                AnimationKey = "sweep", // 24 frames -> 48 ticks; moves.xml [9..11]
                Category = MoveCategory.Kick,
                TotalFrames = 48,
                CancelWindowStartFrame = 34,
                HorizontalImpulse = 2.4f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Kick,
                RequiredDirY = -1,
                SwingSfxKey = "swish2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 18, EndFrame = 24, OffsetX = 1.10f, OffsetY = 0.35f,
                        Width = 1.25f, Height = 0.45f, Damage = 12f, KnockbackX = 3.0f, KnockbackY = 2.4f,
                        HitStunFrames = 20, BlockStunFrames = 10, HeightType = HitHeight.Low, CausesKnockdown = true
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "kick_jump",
                AnimationKey = "front_jump_kick", // 31 frames -> 62 ticks; moves.xml [12..15]
                Category = MoveCategory.Kick,
                TotalFrames = 44,
                CancelWindowStartFrame = 40,
                HorizontalImpulse = 1.8f,
                ImpulseStartFrame = 2,
                TriggerButton = InputButtons.Kick,
                RequiresGrounded = false,
                SwingSfxKey = "swish2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 10, EndFrame = 28, OffsetX = 0.98f, OffsetY = 0.80f,
                        Width = 1.15f, Height = 0.70f, Damage = 13f, KnockbackX = 4.6f, KnockbackY = 1.5f,
                        HitStunFrames = 18, BlockStunFrames = 10, HeightType = HitHeight.Mid
                    }
                }
            });

            // ================= KATANA MOVESET =================
            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_slash",
                AnimationKey = "katana_slash", // 26 frames -> 52 ticks; moves.xml [10..10]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 52,
                CancelWindowStartFrame = 26,
                HorizontalImpulse = 2.8f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                SwingSfxKey = "swish_sword1",
                ChainNextMoveIds = new[] { "katana_double_slash", "katana_super_slash" },
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 18, EndFrame = 24, OffsetX = 1.32f, OffsetY = 1.15f,
                        Width = 1.50f, Height = 0.65f, Damage = 14f, KnockbackX = 4.2f, KnockbackY = 0.5f,
                        HitStunFrames = 18, BlockStunFrames = 11, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_double_slash",
                AnimationKey = "katana_double_slash", // 34 frames -> 68 ticks; moves.xml [10..10] & [16..18]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 68,
                CancelWindowStartFrame = 44,
                HorizontalImpulse = 3.0f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                SwingSfxKey = "swish_sword2",
                ChainNextMoveIds = new[] { "katana_super_slash" },
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 18, EndFrame = 23, OffsetX = 1.30f, OffsetY = 1.15f,
                        Width = 1.48f, Height = 0.60f, Damage = 10f, KnockbackX = 2.5f, KnockbackY = 0f,
                        HitStunFrames = 16, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 32, EndFrame = 38, OffsetX = 1.38f, OffsetY = 1.12f,
                        Width = 1.55f, Height = 0.68f, Damage = 14f, KnockbackX = 5.2f, KnockbackY = 1.4f,
                        HitStunFrames = 22, BlockStunFrames = 12, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_heavy_slash",
                AnimationKey = "katana_heavy_slash", // 26 frames -> 52 ticks; moves.xml [11..13]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 52,
                CancelWindowStartFrame = 38,
                HorizontalImpulse = 3.8f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                RequiredDirX = 1,
                SwingSfxKey = "swish_sword3",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 20, EndFrame = 28, OffsetX = 1.45f, OffsetY = 1.15f,
                        Width = 1.65f, Height = 0.85f, Damage = 22f, KnockbackX = 6.8f, KnockbackY = 3.0f,
                        HitStunFrames = 26, BlockStunFrames = 14, HeightType = HitHeight.Mid, CausesKnockdown = true
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_upper_slash",
                AnimationKey = "katana_upper_slash", // 28 frames -> 56 ticks; moves.xml [11..14]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 56,
                CancelWindowStartFrame = 40,
                HorizontalImpulse = 2.4f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                RequiredDirY = 1,
                SwingSfxKey = "swish_sword2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 21, EndFrame = 29, OffsetX = 1.25f, OffsetY = 1.50f,
                        Width = 1.40f, Height = 0.95f, Damage = 18f, KnockbackX = 3.8f, KnockbackY = 5.0f,
                        HitStunFrames = 24, BlockStunFrames = 12, HeightType = HitHeight.High, CausesKnockdown = true
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_low_slash",
                AnimationKey = "katana_low_slash", // 30 frames -> 60 ticks; moves.xml [8..10]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 60,
                CancelWindowStartFrame = 42,
                HorizontalImpulse = 2.5f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Weapon,
                RequiredDirY = -1,
                SwingSfxKey = "swish_sword1",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 15, EndFrame = 22, OffsetX = 1.32f, OffsetY = 0.45f,
                        Width = 1.50f, Height = 0.50f, Damage = 15f, KnockbackX = 4.0f, KnockbackY = 1.2f,
                        HitStunFrames = 20, BlockStunFrames = 11, HeightType = HitHeight.Low
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_spinning_slash",
                AnimationKey = "katana_spinning_slash", // 30 frames -> 60 ticks; moves.xml [8..10]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 60,
                CancelWindowStartFrame = 42,
                HorizontalImpulse = 2.8f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Weapon,
                RequiredDirX = -1,
                SwingSfxKey = "swish_sword3",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 15, EndFrame = 22, OffsetX = 1.35f, OffsetY = 1.20f,
                        Width = 1.55f, Height = 0.70f, Damage = 17f, KnockbackX = 5.4f, KnockbackY = 1.5f,
                        HitStunFrames = 22, BlockStunFrames = 12, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "katana_super_slash",
                AnimationKey = "katana_super_slash", // 37 frames -> 74 ticks; moves.xml [5..6] & [15..21]
                RequiredWeapon = WeaponType.Katana,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 74,
                CancelWindowStartFrame = 62,
                HorizontalImpulse = 3.6f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                SwingSfxKey = "swish_sword3",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 10, EndFrame = 15, OffsetX = 1.25f, OffsetY = 1.15f,
                        Width = 1.45f, Height = 0.65f, Damage = 10f, KnockbackX = 2.2f, KnockbackY = 0f,
                        HitStunFrames = 16, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 30, EndFrame = 42, OffsetX = 1.48f, OffsetY = 1.10f,
                        Width = 1.70f, Height = 0.85f, Damage = 20f, KnockbackX = 7.2f, KnockbackY = 3.5f,
                        HitStunFrames = 28, BlockStunFrames = 14, HeightType = HitHeight.Mid, CausesKnockdown = true
                    }
                }
            });

            // ================= NUNCHAKU MOVESET =================
            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_slash",
                AnimationKey = "nunchaku_slash", // 30 frames -> 60 ticks; moves.xml [7..9]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 60,
                CancelWindowStartFrame = 24,
                HorizontalImpulse = 2.5f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Weapon,
                SwingSfxKey = "swish_nunchaku1",
                ChainNextMoveIds = new[] { "nunchaku_double_slash", "nunchaku_super_slash" },
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 14, EndFrame = 20, OffsetX = 1.18f, OffsetY = 1.20f,
                        Width = 1.35f, Height = 0.60f, Damage = 12f, KnockbackX = 3.6f, KnockbackY = 0f,
                        HitStunFrames = 17, BlockStunFrames = 10, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_double_slash",
                AnimationKey = "nunchaku_double_slash", // 45 frames -> 90 ticks; moves.xml [8..9], [20..21], [31..33]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 90,
                CancelWindowStartFrame = 70,
                HorizontalImpulse = 2.8f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                SwingSfxKey = "swish_nunchaku2",
                ChainNextMoveIds = new[] { "nunchaku_super_slash" },
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 15, EndFrame = 20, OffsetX = 1.15f, OffsetY = 1.20f,
                        Width = 1.30f, Height = 0.55f, Damage = 7f, KnockbackX = 1.8f, KnockbackY = 0f,
                        HitStunFrames = 14, BlockStunFrames = 8, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 39, EndFrame = 44, OffsetX = 1.20f, OffsetY = 1.22f,
                        Width = 1.35f, Height = 0.60f, Damage = 8f, KnockbackX = 2.2f, KnockbackY = 0f,
                        HitStunFrames = 16, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 61, EndFrame = 67, OffsetX = 1.25f, OffsetY = 1.18f,
                        Width = 1.40f, Height = 0.65f, Damage = 11f, KnockbackX = 5.0f, KnockbackY = 1.6f,
                        HitStunFrames = 22, BlockStunFrames = 12, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_heavy_slash",
                AnimationKey = "nunchaku_heavy_slash", // 45 frames -> 90 ticks; moves.xml [6..13] & [24..25]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 90,
                CancelWindowStartFrame = 66,
                HorizontalImpulse = 3.2f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                RequiredDirX = 1,
                SwingSfxKey = "swish_nunchaku3",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 12, EndFrame = 26, OffsetX = 1.22f, OffsetY = 1.25f,
                        Width = 1.40f, Height = 0.70f, Damage = 10f, KnockbackX = 2.4f, KnockbackY = 0f,
                        HitStunFrames = 16, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 47, EndFrame = 53, OffsetX = 1.30f, OffsetY = 1.15f,
                        Width = 1.48f, Height = 0.75f, Damage = 15f, KnockbackX = 6.2f, KnockbackY = 2.8f,
                        HitStunFrames = 24, BlockStunFrames = 13, HeightType = HitHeight.Mid, CausesKnockdown = true
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_upper_slash",
                AnimationKey = "nunchaku_upper_slash", // 40 frames -> 80 ticks; moves.xml [11..13]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 80,
                CancelWindowStartFrame = 52,
                HorizontalImpulse = 2.2f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                RequiredDirY = 1,
                SwingSfxKey = "swish_nunchaku2",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 21, EndFrame = 28, OffsetX = 1.15f, OffsetY = 1.48f,
                        Width = 1.30f, Height = 0.90f, Damage = 16f, KnockbackX = 3.5f, KnockbackY = 4.8f,
                        HitStunFrames = 22, BlockStunFrames = 11, HeightType = HitHeight.High, CausesKnockdown = true
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_low_slash",
                AnimationKey = "nunchaku_low_slash", // 29 frames -> 58 ticks; moves.xml [10..12] & [14..15]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 58,
                CancelWindowStartFrame = 40,
                HorizontalImpulse = 2.4f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Weapon,
                RequiredDirY = -1,
                SwingSfxKey = "swish_nunchaku1",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 19, EndFrame = 25, OffsetX = 1.18f, OffsetY = 0.50f,
                        Width = 1.35f, Height = 0.50f, Damage = 8f, KnockbackX = 2.0f, KnockbackY = 0f,
                        HitStunFrames = 14, BlockStunFrames = 8, HeightType = HitHeight.Low
                    },
                    new HitboxWindow
                    {
                        StartFrame = 27, EndFrame = 32, OffsetX = 1.22f, OffsetY = 0.55f,
                        Width = 1.38f, Height = 0.55f, Damage = 9f, KnockbackX = 3.8f, KnockbackY = 1.2f,
                        HitStunFrames = 18, BlockStunFrames = 10, HeightType = HitHeight.Low
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_spinning_slash",
                AnimationKey = "nunchaku_spinning_slash", // 31 frames -> 62 ticks; moves.xml [9..10] & [13..14]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 62,
                CancelWindowStartFrame = 42,
                HorizontalImpulse = 2.6f,
                ImpulseStartFrame = 6,
                TriggerButton = InputButtons.Weapon,
                RequiredDirX = -1,
                SwingSfxKey = "swish_nunchaku3",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 17, EndFrame = 22, OffsetX = 1.20f, OffsetY = 1.20f,
                        Width = 1.38f, Height = 0.60f, Damage = 9f, KnockbackX = 2.2f, KnockbackY = 0f,
                        HitStunFrames = 15, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 25, EndFrame = 30, OffsetX = 1.25f, OffsetY = 1.22f,
                        Width = 1.42f, Height = 0.65f, Damage = 11f, KnockbackX = 4.6f, KnockbackY = 1.4f,
                        HitStunFrames = 20, BlockStunFrames = 11, HeightType = HitHeight.Mid
                    }
                }
            });

            RegisterMove(new MoveDefinition
            {
                MoveId = "nunchaku_super_slash",
                AnimationKey = "nunchaku_super_slash", // 38 frames -> 76 ticks; moves.xml [7..10], [16..18], [30..32]
                RequiredWeapon = WeaponType.Nunchaku,
                WeaponSpecific = true,
                Category = MoveCategory.Weapon,
                TotalFrames = 76,
                CancelWindowStartFrame = 66,
                HorizontalImpulse = 3.2f,
                ImpulseStartFrame = 8,
                TriggerButton = InputButtons.Weapon,
                SwingSfxKey = "swish_nunchaku3",
                Hitboxes = new List<HitboxWindow>
                {
                    new HitboxWindow
                    {
                        StartFrame = 14, EndFrame = 20, OffsetX = 1.18f, OffsetY = 1.20f,
                        Width = 1.35f, Height = 0.60f, Damage = 8f, KnockbackX = 2.0f, KnockbackY = 0f,
                        HitStunFrames = 15, BlockStunFrames = 8, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 31, EndFrame = 37, OffsetX = 1.22f, OffsetY = 1.22f,
                        Width = 1.38f, Height = 0.60f, Damage = 9f, KnockbackX = 2.2f, KnockbackY = 0f,
                        HitStunFrames = 16, BlockStunFrames = 9, HeightType = HitHeight.Mid
                    },
                    new HitboxWindow
                    {
                        StartFrame = 59, EndFrame = 65, OffsetX = 1.30f, OffsetY = 1.18f,
                        Width = 1.45f, Height = 0.70f, Damage = 14f, KnockbackX = 6.5f, KnockbackY = 3.0f,
                        HitStunFrames = 26, BlockStunFrames = 13, HeightType = HitHeight.Mid, CausesKnockdown = true
                    }
                }
            });
        }
    }
}
