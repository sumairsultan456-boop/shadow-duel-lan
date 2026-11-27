using System;

namespace ProjectCypher.Combat
{
    /// <summary>
    /// Normalized per-tick input frame shared identically by LocalTouchInput,
    /// KeyboardDebugInput, and NetworkInputProvider.
    /// </summary>
    [Serializable]
    public struct FighterInputFrame
    {
        public uint Tick;
        public sbyte MoveX; // -1 (left), 0 (neutral), +1 (right)
        public sbyte MoveY; // -1 (duck), 0 (neutral), +1 (jump)
        public InputButtons HeldButtons;
        public InputButtons PressedButtons;

        public bool HasPressed(InputButtons btn) => (PressedButtons & btn) != 0;
        public bool HasHeld(InputButtons btn) => (HeldButtons & btn) != 0;

        public static FighterInputFrame Empty(uint tick = 0) => new FighterInputFrame
        {
            Tick = tick,
            MoveX = 0,
            MoveY = 0,
            HeldButtons = InputButtons.None,
            PressedButtons = InputButtons.None
        };
    }
}
