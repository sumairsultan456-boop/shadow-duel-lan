using ProjectCypher.Combat;
using UnityEngine;

namespace ProjectCypher.Input
{
    /// <summary>
    /// Combines Mobile Touch Controls (LocalTouchInput) with Editor/Desktop Keyboard keys
    /// so both Android multi-touch and PC/Mac keyboard debugging work simultaneously.
    /// </summary>
    public class KeyboardDebugInput : IFighterInput
    {
        private readonly bool _isPlayerTwo;
        public LocalTouchInput TouchFallback;
#if ENABLE_LEGACY_INPUT_MANAGER || ENABLE_INPUT_SYSTEM
        private int _lastPressSampleFrame = -1;
#endif

        public KeyboardDebugInput(bool isPlayerTwo = false, LocalTouchInput touchFallback = null)
        {
            _isPlayerTwo = isPlayerTwo;
            TouchFallback = touchFallback;
        }

        public FighterInputFrame SampleInput(uint currentTick)
        {
            FighterInputFrame touchFrame = TouchFallback != null
                ? TouchFallback.SampleInput(currentTick)
                : FighterInputFrame.Empty(currentTick);

            sbyte mx = touchFrame.MoveX;
            sbyte my = touchFrame.MoveY;
            InputButtons held = touchFrame.HeldButtons;
            InputButtons pressed = touchFrame.PressedButtons;

#if ENABLE_LEGACY_INPUT_MANAGER || ENABLE_INPUT_SYSTEM
            int frame = Time.frameCount;
            bool samplePresses = frame != _lastPressSampleFrame;
            if (samplePresses)
                _lastPressSampleFrame = frame;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_isPlayerTwo)
            {
                if (UnityEngine.Input.GetKey(KeyCode.A)) mx = -1;
                if (UnityEngine.Input.GetKey(KeyCode.D)) mx = 1;
                if (UnityEngine.Input.GetKey(KeyCode.W)) my = 1;
                if (UnityEngine.Input.GetKey(KeyCode.S)) my = -1;
                if (samplePresses)
                {
                    if (UnityEngine.Input.GetKeyDown(KeyCode.J)) pressed |= InputButtons.Punch;
                    if (UnityEngine.Input.GetKeyDown(KeyCode.K)) pressed |= InputButtons.Kick;
                    if (UnityEngine.Input.GetKeyDown(KeyCode.L)) pressed |= InputButtons.Weapon;
                }
                if (UnityEngine.Input.GetKey(KeyCode.Space)) held |= InputButtons.Block;
            }
            else
            {
                if (UnityEngine.Input.GetKey(KeyCode.LeftArrow)) mx = -1;
                if (UnityEngine.Input.GetKey(KeyCode.RightArrow)) mx = 1;
                if (UnityEngine.Input.GetKey(KeyCode.UpArrow)) my = 1;
                if (UnityEngine.Input.GetKey(KeyCode.DownArrow)) my = -1;
                if (samplePresses)
                {
                    if (UnityEngine.Input.GetKeyDown(KeyCode.Keypad1)) pressed |= InputButtons.Punch;
                    if (UnityEngine.Input.GetKeyDown(KeyCode.Keypad2)) pressed |= InputButtons.Kick;
                    if (UnityEngine.Input.GetKeyDown(KeyCode.Keypad3)) pressed |= InputButtons.Weapon;
                }
                if (UnityEngine.Input.GetKey(KeyCode.RightShift)) held |= InputButtons.Block;
            }
#elif ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (!_isPlayerTwo)
                {
                    if (kb.aKey.isPressed) mx = -1;
                    if (kb.dKey.isPressed) mx = 1;
                    if (kb.wKey.isPressed) my = 1;
                    if (kb.sKey.isPressed) my = -1;
                    if (samplePresses)
                    {
                        if (kb.jKey.wasPressedThisFrame) pressed |= InputButtons.Punch;
                        if (kb.kKey.wasPressedThisFrame) pressed |= InputButtons.Kick;
                        if (kb.lKey.wasPressedThisFrame) pressed |= InputButtons.Weapon;
                    }
                    if (kb.spaceKey.isPressed) held |= InputButtons.Block;
                }
                else
                {
                    if (kb.leftArrowKey.isPressed) mx = -1;
                    if (kb.rightArrowKey.isPressed) mx = 1;
                    if (kb.upArrowKey.isPressed) my = 1;
                    if (kb.downArrowKey.isPressed) my = -1;
                    if (samplePresses)
                    {
                        if (kb.numpad1Key.wasPressedThisFrame) pressed |= InputButtons.Punch;
                        if (kb.numpad2Key.wasPressedThisFrame) pressed |= InputButtons.Kick;
                        if (kb.numpad3Key.wasPressedThisFrame) pressed |= InputButtons.Weapon;
                    }
                    if (kb.rightShiftKey.isPressed) held |= InputButtons.Block;
                }
            }
#endif

            return new FighterInputFrame
            {
                Tick = currentTick,
                MoveX = mx,
                MoveY = my,
                HeldButtons = held,
                PressedButtons = pressed
            };
        }

        public void ResetBuffer()
        {
            TouchFallback?.ResetBuffer();
        }
    }
}
