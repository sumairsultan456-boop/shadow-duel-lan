using System.Collections.Generic;
using ProjectCypher.Combat;

namespace ProjectCypher.Input
{
    /// <summary>
    /// Host-side input provider for Fighter 1 (Guest). Replaces the single-player AI
    /// without altering CombatSimulation, preserving per-tick directional + button timing.
    /// </summary>
    public class NetworkInputProvider : IFighterInput
    {
        private const int MaxQueuedFrames = 4;

        private readonly Queue<FighterInputFrame> _pendingFrames = new Queue<FighterInputFrame>(8);
        private FighterInputFrame _latestInput = FighterInputFrame.Empty();
        private InputButtons _overflowPressed;
        private sbyte _overflowMoveX;
        private sbyte _overflowMoveY;
        private uint _lastProcessedTick;

        public void PushRemoteInputBatch(FighterInputFrame[] frames, int count)
        {
            if (frames == null || count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                PushRemoteInput(frames[i]);
            }
        }

        public void PushRemoteInput(FighterInputFrame remoteFrame)
        {
            if (remoteFrame.Tick <= _lastProcessedTick && _lastProcessedTick != 0)
            {
                return; // Ignore out-of-order stale packets
            }

            _lastProcessedTick = remoteFrame.Tick;
            _latestInput.MoveX = remoteFrame.MoveX;
            _latestInput.MoveY = remoteFrame.MoveY;
            _latestInput.HeldButtons = remoteFrame.HeldButtons;
            _pendingFrames.Enqueue(remoteFrame);

            while (_pendingFrames.Count > MaxQueuedFrames)
            {
                var dropped = _pendingFrames.Dequeue();
                if (dropped.PressedButtons != InputButtons.None)
                {
                    _overflowPressed |= dropped.PressedButtons;
                    if (dropped.MoveX != 0) _overflowMoveX = dropped.MoveX;
                    if (dropped.MoveY != 0) _overflowMoveY = dropped.MoveY;
                }
            }
        }

        public FighterInputFrame SampleInput(uint currentTick)
        {
            bool hasQueued = _pendingFrames.Count > 0;
            FighterInputFrame baseFrame = hasQueued ? _pendingFrames.Dequeue() : _latestInput;
            InputButtons pressed = (hasQueued ? baseFrame.PressedButtons : InputButtons.None) | _overflowPressed;
            sbyte mx = baseFrame.MoveX != 0 ? baseFrame.MoveX : (_overflowPressed != InputButtons.None ? _overflowMoveX : (sbyte)0);
            sbyte my = baseFrame.MoveY != 0 ? baseFrame.MoveY : (_overflowPressed != InputButtons.None ? _overflowMoveY : (sbyte)0);

            _overflowPressed = InputButtons.None;
            _overflowMoveX = 0;
            _overflowMoveY = 0;

            return new FighterInputFrame
            {
                Tick = currentTick,
                MoveX = mx,
                MoveY = my,
                HeldButtons = baseFrame.HeldButtons,
                PressedButtons = pressed
            };
        }

        /// <summary>
        /// Clears held/pressed buttons across round/rematch transitions while preserving
        /// _lastProcessedTick so monotonically numbered Guest input packets are never rejected.
        /// </summary>
        public void ClearPendingInputs()
        {
            _pendingFrames.Clear();
            _latestInput = FighterInputFrame.Empty();
            _overflowPressed = InputButtons.None;
            _overflowMoveX = 0;
            _overflowMoveY = 0;
        }

        public void ResetBuffer()
        {
            ClearPendingInputs();
            _lastProcessedTick = 0;
        }
    }
}
