namespace ConceptHaus.Fighting.Sim
{
    public enum RoundPhase : byte
    {
        Ready,      // "Round N... Fight!": inputs ignored
        Fight,
        KO,         // someone was knocked out; play it out
        TimeOver,
        MatchOver,  // press Start to play again
        Finish,     // the match is decided and the loser still stands: the winner may enter a finisher
        Finisher,   // the finisher plays
    }

    /// <summary>Round flow: phase, timer and round wins. Lives in GameState so it rolls back too.</summary>
    public struct RoundState
    {
        public RoundPhase Phase;
        public short PhaseFrame;
        /// <summary>Frames left on the round timer.</summary>
        public int Timer;
        public byte Round;
        public byte P1Wins, P2Wins;
        /// <summary>Last round's result: 0 none yet, 1 P1, 2 P2, 3 draw.</summary>
        public byte LastWinner;
        /// <summary>Match winner once Phase is MatchOver: 1 P1, 2 P2, 3 draw.</summary>
        public byte MatchWinner;
        /// <summary>The finisher that ends this match, from the moment it was entered.</summary>
        public FinisherId Finisher;
        /// <summary>What the winner has pressed since the time for a finisher began. Their fighter does not react to it.</summary>
        public InputHistory FinishInput;

        /// <summary>Timer as shown on screen (99 counts down to 0).</summary>
        public int TimerSeconds(in RulesConfig c) => (Timer + c.FramesPerTimerCount - 1) / c.FramesPerTimerCount;

        internal void Hash(ref StateHasher h)
        {
            h.Add((byte)Phase); h.Add(PhaseFrame); h.Add(Timer); h.Add(Round);
            h.Add(P1Wins); h.Add(P2Wins); h.Add(LastWinner); h.Add(MatchWinner);
            if (Phase != RoundPhase.Finish && Finisher == FinisherId.None) return;
            h.Add((byte)Finisher);
            FinishInput.Hash(ref h);
        }
    }
}
