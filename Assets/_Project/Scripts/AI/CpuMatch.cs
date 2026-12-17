using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    public struct CpuMatchResult
    {
        /// <summary>1 or 2, 0 for a draw or a match that ran out of frames.</summary>
        public int Winner;
        public int Frames;
        public int P1Wins, P2Wins;
        /// <summary>The longest combo each side landed.</summary>
        public int P1MaxCombo, P2MaxCombo;
    }

    /// <summary>Headless CPU-vs-CPU matches on the sim, for tuning and the difficulty ladder test.</summary>
    public static class CpuMatch
    {
        public static CpuMatchResult Run(SimData data, DifficultyProfile p1, DifficultyProfile p2, uint seed, int maxFrames = 60 * 60 * 8)
        {
            var state = GameState.Create(data.Rules, seed);
            var events = new SimEvents();
            var a = new CpuBrain(data, 0, p1, seed * 2 + 1);
            var b = new CpuBrain(data, 1, p2, seed * 2 + 2);
            var result = new CpuMatchResult();
            int frames = 0;
            while (state.Round.Phase != RoundPhase.MatchOver && frames < maxFrames)
            {
                var i1 = a.Tick(state);
                var i2 = b.Tick(state);
                events.Clear();
                Simulation.Step(ref state, i1, i2, data, events);
                if (state.P2.ComboHits > result.P1MaxCombo) result.P1MaxCombo = state.P2.ComboHits;
                if (state.P1.ComboHits > result.P2MaxCombo) result.P2MaxCombo = state.P1.ComboHits;
                frames++;
            }
            result.Frames = frames;
            result.P1Wins = state.Round.P1Wins;
            result.P2Wins = state.Round.P2Wins;
            result.Winner = state.Round.Phase == RoundPhase.MatchOver ? state.Round.MatchWinner : 0;
            if (result.Winner == 3) result.Winner = 0;
            return result;
        }
    }
}
