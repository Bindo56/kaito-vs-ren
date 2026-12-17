namespace ConceptHaus.Fighting.Net
{
    /// <summary>What a <see cref="RollbackSession"/> has been doing, for the debug overlay and tests.</summary>
    public struct NetStats
    {
        public int Frame;
        /// <summary>Newest frame the remote player had reached, by its last packet.</summary>
        public int RemoteFrame;
        /// <summary>Newest remote input frame held with no gap.</summary>
        public int ConfirmedFrame;
        public int RoundTripMs;
        /// <summary>This side's frame minus its estimate of the remote frame, averaged by time sync.</summary>
        public float FrameAdvantage;
        public int Rollbacks;
        public int RolledBackFrames;
        public int LastRollback;
        public int MaxRollback;
        /// <summary>Ticks skipped because the remote input was too far behind.</summary>
        public int Stalls;
        /// <summary>Ticks skipped by time sync because this side was ahead.</summary>
        public int Waits;
        public int HashesCompared;
        public int Desyncs;
        public int FirstDesyncFrame;
        public int TicksSinceReceive;
    }
}
