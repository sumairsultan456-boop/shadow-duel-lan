using System;
using ProjectCypher.Core;
using UnityEngine;

namespace ProjectCypher.Combat
{
    public struct HitEvent
    {
        public uint EventId;
        public int AttackerIndex;
        public int DefenderIndex;
        public float Damage;
        public bool WasBlocked;
        public float HitX;
        public float HitY;
        public bool CausedKnockdown;
        public int ComboCount;
    }

    /// <summary>
    /// Authoritative 60Hz combat simulation supporting multi-window attacks,
    /// weapon-specific movesets, hit-stop frames, combo tracking, and pushbox resolution.
    /// </summary>
    public class CombatSimulation
    {
        public readonly FighterState[] Fighters = new FighterState[2];
        public readonly MoveDatabase MoveDb = new MoveDatabase();
        public uint CurrentTick { get; private set; }
        public int HitStopFramesRemaining { get; private set; }

        private uint _nextHitEventId = 1;

        public event Action<HitEvent> OnHitResolved;
        public event Action<int, string> OnMoveStarted;
        public event Action<int> OnJumpStarted;

        public CombatSimulation()
        {
            Fighters[0] = new FighterState { PlayerIndex = 0, EquippedWeapon = WeaponType.Katana };
            Fighters[1] = new FighterState { PlayerIndex = 1, EquippedWeapon = WeaponType.Nunchaku };
            ResetRound();
        }

        public void SetFighterWeapons(WeaponType p0Weapon, WeaponType p1Weapon)
        {
            Fighters[0].EquippedWeapon = p0Weapon;
            Fighters[1].EquippedWeapon = p1Weapon;
        }

        public void ResetRound()
        {
            CurrentTick = 0;
            HitStopFramesRemaining = 0;
            Fighters[0].ResetForRound(-2.4f, +1);
            Fighters[1].ResetForRound(+2.4f, -1);
        }

        public void Step(FighterInputFrame p0Input, FighterInputFrame p1Input, bool allowControl)
        {
            CurrentTick++;

            if (HitStopFramesRemaining > 0)
            {
                if (allowControl)
                {
                    BufferPressedInput(Fighters[0], p0Input);
                    BufferPressedInput(Fighters[1], p1Input);
                }
                HitStopFramesRemaining--;
                return;
            }

            UpdateFighter(Fighters[0], Fighters[1], allowControl ? p0Input : FighterInputFrame.Empty(CurrentTick));
            UpdateFighter(Fighters[1], Fighters[0], allowControl ? p1Input : FighterInputFrame.Empty(CurrentTick));

            ResolveBodyPushbox();

            if (allowControl)
            {
                ResolveAttackHit(Fighters[0], Fighters[1]);
                ResolveAttackHit(Fighters[1], Fighters[0]);
            }
        }

        private static void BufferPressedInput(FighterState self, FighterInputFrame input)
        {
            if (input.PressedButtons != InputButtons.None)
            {
                self.BufferedButtons |= input.PressedButtons;
                self.BufferedMoveX = input.MoveX;
                self.BufferedMoveY = input.MoveY;
                self.BufferFramesRemaining = MatchConfig.InputBufferFrames;
            }
        }

        private void UpdateFighter(FighterState self, FighterState other, FighterInputFrame input)
        {
            // Record attack presses into a short input buffer for crisp touch/combo responsiveness
            if (input.PressedButtons != InputButtons.None)
            {
                BufferPressedInput(self, input);
            }
            else if (self.BufferFramesRemaining > 0)
            {
                self.BufferFramesRemaining--;
                if (self.BufferFramesRemaining == 0)
                {
                    self.BufferedButtons = InputButtons.None;
                }
            }

            // Preserve post-round Victory / Defeat animations (apply physics/friction only)
            if (self.ActionState == FighterActionState.Victory || self.ActionState == FighterActionState.Defeat)
            {
                ApplyPhysicsAndBounds(self);
                if (self.IsGrounded)
                    self.VelX = Mathf.MoveTowards(self.VelX, 0f, 18f * MatchConfig.FixedDeltaTime);
                return;
            }

            if (self.IsGrounded && (self.ActionState == FighterActionState.Idle ||
                                    self.ActionState == FighterActionState.WalkForward ||
                                    self.ActionState == FighterActionState.WalkBackward ||
                                    self.ActionState == FighterActionState.Duck ||
                                    self.ActionState == FighterActionState.Block))
            {
                self.Facing = other.PosX >= self.PosX ? 1 : -1;
            }

            if (self.ActionState == FighterActionState.HitStun)
            {
                self.StunFramesRemaining--;
                if (self.StunFramesRemaining <= 0)
                {
                    self.ActionState = FighterActionState.Idle;
                    other.ComboCount = 0;
                }
            }
            else if (self.ActionState == FighterActionState.Knockdown)
            {
                self.KnockdownFramesRemaining--;
                if (self.KnockdownFramesRemaining <= 0 && self.IsGrounded)
                {
                    self.ActionState = FighterActionState.GetUp;
                    self.ActiveAnimationKey = "standup";
                    self.KnockdownFramesRemaining = 24;
                    other.ComboCount = 0;
                }
            }
            else if (self.ActionState == FighterActionState.GetUp)
            {
                self.KnockdownFramesRemaining--;
                if (self.KnockdownFramesRemaining <= 0)
                    self.ActionState = FighterActionState.Idle;
            }
            else if (self.ActionState == FighterActionState.Attack)
            {
                self.MoveFrame++;
                if (MoveDb.TryGetMove(self.ActiveMoveId, out var activeMove))
                {
                    if (self.MoveFrame == activeMove.ImpulseStartFrame)
                    {
                        self.VelX = self.Facing * activeMove.HorizontalImpulse;
                    }

                    FighterInputFrame bufferedFrame = BuildBufferedInput(self, input);
                    var chainMove = MoveDb.FindTriggeredMove(
                        bufferedFrame, self.Facing, self.IsGrounded, self.EquippedWeapon, self.ActiveMoveId, self.MoveFrame);
                    if (chainMove != null)
                    {
                        StartMove(self, chainMove);
                    }
                    else if (self.MoveFrame >= activeMove.TotalFrames ||
                             (!activeMove.RequiresGrounded && self.IsGrounded && self.MoveFrame > 8 && self.VelY <= 0f))
                    {
                        self.ActionState = self.IsGrounded ? FighterActionState.Idle : FighterActionState.Jump;
                        self.ActiveMoveId = string.Empty;
                        self.ActiveAnimationKey = self.IsGrounded ? WeaponCatalog.Get(self.EquippedWeapon).IdleAnimKey : "jump";
                        self.MoveFrame = 0;
                        self.WindowsHitMask = 0;
                    }
                }
                else
                {
                    self.ActionState = FighterActionState.Idle;
                }
            }
            else if (self.ActionState == FighterActionState.Block && self.StunFramesRemaining > 0)
            {
                // Locked in blockstun until blockstun frames expire
                self.StunFramesRemaining--;
                self.VelX = Mathf.MoveTowards(self.VelX, 0f, 18f * MatchConfig.FixedDeltaTime);
            }
            else
            {
                FighterInputFrame effectiveInput = BuildBufferedInput(self, input);

                // Unarmed players pressing Weapon button fallback to punch
                if (self.EquippedWeapon == WeaponType.Unarmed && effectiveInput.HasPressed(InputButtons.Weapon))
                {
                    effectiveInput.PressedButtons |= InputButtons.Punch;
                }

                var triggered = MoveDb.FindTriggeredMove(
                    effectiveInput, self.Facing, self.IsGrounded, self.EquippedWeapon, null, 0);
                if (triggered != null)
                {
                    StartMove(self, triggered);
                }
                else if (self.IsGrounded)
                {
                    bool holdingBack = (input.MoveX * self.Facing) < 0;
                    bool wantsCrouch = input.MoveY < 0 || input.HasHeld(InputButtons.Duck);
                    if (input.HasHeld(InputButtons.Block) ||
                        (holdingBack && input.MoveY <= 0 && other.ActionState == FighterActionState.Attack))
                    {
                        self.ActionState = FighterActionState.Block;
                        self.ActiveAnimationKey = wantsCrouch ? "middle_block" : "high_block";
                        self.VelX = 0f;
                    }
                    else if (input.MoveY > 0 || input.HasPressed(InputButtons.Jump))
                    {
                        self.ActionState = FighterActionState.Jump;
                        self.ActiveAnimationKey = "jump";
                        self.VelY = MatchConfig.JumpVelocityY;
                        self.VelX = input.MoveX * MatchConfig.JumpVelocityX;
                        OnJumpStarted?.Invoke(self.PlayerIndex);
                    }
                    else if (wantsCrouch)
                    {
                        self.ActionState = FighterActionState.Duck;
                        self.ActiveAnimationKey = "duck";
                        self.VelX = 0f;
                    }
                    else if (input.MoveX != 0)
                    {
                        int rel = input.MoveX * self.Facing;
                        self.ActionState = rel > 0 ? FighterActionState.WalkForward : FighterActionState.WalkBackward;
                        self.ActiveAnimationKey = rel > 0 ? "step_forward" : "step_back";
                        float spd = rel > 0 ? MatchConfig.WalkForwardSpeed : MatchConfig.WalkBackwardSpeed;
                        self.VelX = input.MoveX * spd;
                    }
                    else
                    {
                        self.ActionState = FighterActionState.Idle;
                        self.ActiveAnimationKey = WeaponCatalog.Get(self.EquippedWeapon).IdleAnimKey;
                        self.VelX = 0f;
                    }
                }
            }

            ApplyPhysicsAndBounds(self);

            if (self.IsGrounded && (self.ActionState == FighterActionState.Attack ||
                                    self.ActionState == FighterActionState.HitStun ||
                                    self.ActionState == FighterActionState.Knockdown ||
                                    self.ActionState == FighterActionState.Block))
            {
                self.VelX = Mathf.MoveTowards(self.VelX, 0f, 18f * MatchConfig.FixedDeltaTime);
            }
        }

        private static FighterInputFrame BuildBufferedInput(FighterState self, FighterInputFrame live)
        {
            if (self.BufferFramesRemaining <= 0 || self.BufferedButtons == InputButtons.None)
                return live;

            return new FighterInputFrame
            {
                Tick = live.Tick,
                MoveX = live.MoveX != 0 ? live.MoveX : self.BufferedMoveX,
                MoveY = live.MoveY != 0 ? live.MoveY : self.BufferedMoveY,
                HeldButtons = live.HeldButtons,
                PressedButtons = live.PressedButtons | self.BufferedButtons
            };
        }

        private static void ApplyPhysicsAndBounds(FighterState self)
        {
            if (!self.IsGrounded || self.VelY > 0f)
            {
                self.VelY += MatchConfig.Gravity * MatchConfig.FixedDeltaTime;
            }

            self.PosX += self.VelX * MatchConfig.FixedDeltaTime;
            self.PosY += self.VelY * MatchConfig.FixedDeltaTime;

            if (self.PosY <= MatchConfig.GroundY)
            {
                self.PosY = MatchConfig.GroundY;
                self.VelY = 0f;
                if (self.ActionState == FighterActionState.Jump)
                {
                    self.ActionState = FighterActionState.Idle;
                }
            }

            self.PosX = Mathf.Clamp(self.PosX, -MatchConfig.ArenaHalfWidth, MatchConfig.ArenaHalfWidth);
        }

        private void StartMove(FighterState self, MoveDefinition move)
        {
            self.ActionState = FighterActionState.Attack;
            self.ActiveMoveId = move.MoveId;
            self.ActiveAnimationKey = move.AnimationKey;
            self.MoveFrame = 0;
            self.WindowsHitMask = 0;
            self.ClearInputBuffer();
            OnMoveStarted?.Invoke(self.PlayerIndex, move.SwingSfxKey);
        }

        private void ResolveBodyPushbox()
        {
            float minDist = 0.72f;
            float dx = Fighters[1].PosX - Fighters[0].PosX;
            if (Mathf.Abs(dx) < minDist && Mathf.Abs(Fighters[1].PosY - Fighters[0].PosY) < 1.3f)
            {
                float push = (minDist - Mathf.Abs(dx)) * 0.5f;
                float dir = dx >= 0f ? 1f : -1f;
                Fighters[0].PosX = Mathf.Clamp(Fighters[0].PosX - dir * push, -MatchConfig.ArenaHalfWidth, MatchConfig.ArenaHalfWidth);
                Fighters[1].PosX = Mathf.Clamp(Fighters[1].PosX + dir * push, -MatchConfig.ArenaHalfWidth, MatchConfig.ArenaHalfWidth);
            }
        }

        private void ResolveAttackHit(FighterState attacker, FighterState defender)
        {
            if (attacker.ActionState != FighterActionState.Attack) return;
            if (defender.ActionState == FighterActionState.Knockdown || defender.ActionState == FighterActionState.GetUp) return;
            if (!MoveDb.TryGetMove(attacker.ActiveMoveId, out var move)) return;

            for (int w = 0; w < move.Hitboxes.Count; w++)
            {
                int windowBit = 1 << w;
                if ((attacker.WindowsHitMask & windowBit) != 0) continue;

                var hb = move.Hitboxes[w];
                if (attacker.MoveFrame < hb.StartFrame || attacker.MoveFrame > hb.EndFrame) continue;

                float hbCenterX = attacker.PosX + attacker.Facing * hb.OffsetX;
                float hbCenterY = attacker.PosY + hb.OffsetY;

                float defCenterX = defender.PosX;
                float defH = defender.CurrentHurtboxHeight;
                float defCenterY = defender.PosY + defH * 0.5f;

                bool overlapX = Mathf.Abs(hbCenterX - defCenterX) <= (hb.Width * 0.5f + defender.HurtboxWidth * 0.5f);
                bool overlapY = Mathf.Abs(hbCenterY - defCenterY) <= (hb.Height * 0.5f + defH * 0.5f);

                if (overlapX && overlapY)
                {
                    attacker.WindowsHitMask |= windowBit;
                    bool crouchBlock = defender.IsCrouchBlocking;
                    bool blocked = defender.IsBlocking && (crouchBlock
                        ? (hb.HeightType == HitHeight.Low || hb.HeightType == HitHeight.Mid)
                        : (hb.HeightType != HitHeight.Low));
                    float dmg = blocked ? Mathf.Max(1f, hb.Damage * 0.2f) : hb.Damage;
                    defender.Health = Mathf.Max(0f, defender.Health - dmg);

                    float kbDir = attacker.Facing;
                    defender.VelX = kbDir * (blocked ? hb.KnockbackX * 0.55f : hb.KnockbackX);

                    if (!blocked)
                    {
                        attacker.ComboCount++;
                        HitStopFramesRemaining = hb.CausesKnockdown ? 5 : 3;

                        if (hb.CausesKnockdown || defender.Health <= 0f)
                        {
                            defender.VelY = Mathf.Max(hb.KnockbackY, 3.2f);
                            defender.ActionState = FighterActionState.Knockdown;
                            defender.ActiveAnimationKey = "high_hit_fall";
                            defender.KnockdownFramesRemaining = 42;
                            defender.ActiveMoveId = string.Empty;
                        }
                        else
                        {
                            defender.VelY = hb.KnockbackY;
                            defender.ActionState = FighterActionState.HitStun;
                            defender.ActiveAnimationKey = hb.HeightType == HitHeight.High ? "high_hit" : "middle_hit";
                            defender.StunFramesRemaining = hb.HitStunFrames;
                            defender.ActiveMoveId = string.Empty;
                        }
                    }
                    else
                    {
                        HitStopFramesRemaining = 2;
                        defender.StunFramesRemaining = hb.BlockStunFrames;
                    }

                    OnHitResolved?.Invoke(new HitEvent
                    {
                        EventId = _nextHitEventId++,
                        AttackerIndex = attacker.PlayerIndex,
                        DefenderIndex = defender.PlayerIndex,
                        Damage = dmg,
                        WasBlocked = blocked,
                        HitX = (hbCenterX + defCenterX) * 0.5f,
                        HitY = hbCenterY,
                        CausedKnockdown = !blocked && (hb.CausesKnockdown || defender.Health <= 0f),
                        ComboCount = attacker.ComboCount
                    });
                    break;
                }
            }
        }
    }
}
