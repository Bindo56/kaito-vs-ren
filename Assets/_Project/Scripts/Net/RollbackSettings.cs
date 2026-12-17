namespace ConceptHaus.Fighting.Net
{
    /// <summary>Rollback tuning (NETWORKING.md section 5.2).</summary>
    public struct RollbackSettings
    {
        public const int DefaultStateRing = 16;

        /// <summary>Frames between pressing a button and it taking effect, on both screens.</summary>
        public int InputDelay;
        /// <summary>How far ahead of the remote player's last known input the sim may run before stalling.</summary>
        public int MaxPrediction;
        /// <summary>Confirmed frames between desync checks.</summary>
        public int HashInterval;
        /// <summary>Ticks averaged by time sync.</summary>
        public int TimeSyncWindow;
        /// <summary>Minimum ticks between two time-sync waits, so a correction never stutters.</summary>
        public int TimeSyncCooldown;

        public static RollbackSettings Default => new RollbackSettings
        {
            InputDelay = 2,
            MaxPrediction = 8,
            HashInterval = 16,
            TimeSyncWindow = 32,
            TimeSyncCooldown = 8,
        };

        /// <summary>Input delay picked from the round trip: 1 under 60 ms, 2 under 120 ms, 3 above.</summary>
        public static int AutoInputDelay(int roundTripMs) => roundTripMs < 60 ? 1 : roundTripMs < 120 ? 2 : 3;
    }
}
