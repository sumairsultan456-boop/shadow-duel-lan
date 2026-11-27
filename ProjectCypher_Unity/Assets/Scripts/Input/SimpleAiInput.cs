using ProjectCypher.Combat;
using UnityEngine;

namespace ProjectCypher.Input
{
    /// <summary>
    /// Lightweight AI opponent for single-player Dojo practice when a second device is not connected.
    /// Uses the exact same IFighterInput contract as LocalTouchInput and NetworkInputProvider.
    /// </summary>
    public class SimpleAiInput : IFighterInput
    {
        private FighterState _self;
        private FighterState _opponent;
        private int _cooldownTicks;

        public void UpdateContext(FighterState self, FighterState opponent)
        {
            _self = self;
            _opponent = opponent;
        }

        public FighterInputFrame SampleInput(uint currentTick)
        {
            var frame = FighterInputFrame.Empty(currentTick);
            if (_self == null || _opponent == null) return frame;

            float dx = _opponent.PosX - _self.PosX;
            float dist = Mathf.Abs(dx);
            sbyte dirToEnemy = (sbyte)(dx >= 0f ? 1 : -1);

            if (_cooldownTicks > 0) _cooldownTicks--;

            if (_opponent.ActionState == FighterActionState.Attack && dist < 1.8f && Random.value < 0.45f)
            {
                frame.HeldButtons |= InputButtons.Block;
                frame.MoveX = (sbyte)(-dirToEnemy);
                return frame;
            }

            if (dist > 1.45f)
            {
                frame.MoveX = dirToEnemy;
            }
            else if (_cooldownTicks == 0)
            {
                float r = Random.value;
                if (r < 0.45f) frame.PressedButtons |= InputButtons.Weapon;
                else if (r < 0.75f) frame.PressedButtons |= InputButtons.Kick;
                else frame.PressedButtons |= InputButtons.Punch;

                if (Random.value < 0.25f) frame.MoveY = -1;
                else if (Random.value < 0.25f) frame.MoveY = 1;

                _cooldownTicks = 18;
            }

            return frame;
        }

        public void ResetBuffer() => _cooldownTicks = 0;
    }
}
