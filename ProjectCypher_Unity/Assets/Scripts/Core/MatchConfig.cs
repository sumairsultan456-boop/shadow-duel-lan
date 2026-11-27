namespace ProjectCypher.Core
{
    public static class MatchConfig
    {
        public const int SimulationHz = 60;
        public const float FixedDeltaTime = 1f / SimulationHz;
        public const int StateSyncHz = 60;
        public const int InputBatchMaxFrames = 4;
        public const int InputBufferFrames = 7;

        public const float ArenaHalfWidth = 6.0f;
        public const float GroundY = 0f;
        public const float Gravity = -26f;

        public const float DefaultMaxHealth = 100f;
        public const float WalkForwardSpeed = 4.2f;
        public const float WalkBackwardSpeed = 3.2f;
        public const float JumpVelocityY = 10.5f;
        public const float JumpVelocityX = 3.8f;

        public const float RoundDurationSeconds = 99f;
        public const int RoundsToWinMatch = 2;
        public const float RoundIntroSeconds = 1.5f;
        public const float RoundEndSeconds = 2.5f;

        public const int LanDiscoveryPort = 47777;
        public const int LanMatchPort = 47778;
        public const float DisconnectTimeoutSeconds = 4.0f;
    }
}
