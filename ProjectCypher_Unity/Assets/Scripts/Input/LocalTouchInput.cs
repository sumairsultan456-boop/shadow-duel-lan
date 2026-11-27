using ProjectCypher.Combat;

namespace ProjectCypher.Input
{
    /// <summary>
    /// Collects mobile touch D-pad & action button inputs into a single-tick FighterInputFrame.
    /// </summary>
    public class LocalTouchInput : IFighterInput
    {
        private sbyte _moveX;
        private sbyte _moveY;
        private InputButtons _heldButtons;
        private InputButtons _pressedBuffer;

        public void SetDirection(sbyte x, sbyte y)
        {
            _moveX = x;
            _moveY = y;
        }

        public void SetButtonDown(InputButtons button)
        {
            if ((_heldButtons & button) == 0)
            {
                _pressedBuffer |= button;
            }
            _heldButtons |= button;
        }

        public void SetButtonUp(InputButtons button)
        {
            _heldButtons &= ~button;
        }

        public FighterInputFrame SampleInput(uint currentTick)
        {
            var frame = new FighterInputFrame
            {
                Tick = currentTick,
                MoveX = _moveX,
                MoveY = _moveY,
                HeldButtons = _heldButtons,
                PressedButtons = _pressedBuffer
            };
            _pressedBuffer = InputButtons.None;
            return frame;
        }

        public void ResetBuffer()
        {
            _moveX = 0;
            _moveY = 0;
            _heldButtons = InputButtons.None;
            _pressedBuffer = InputButtons.None;
        }
    }
}
