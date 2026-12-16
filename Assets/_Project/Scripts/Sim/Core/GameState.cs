namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The whole match at one tick. Only <see cref="Simulation.Step"/> changes it. Copying the struct saves a
    /// frame for rollback; assigning it back loads that frame.
    /// </summary>
    public struct GameState
    {
        public int Frame;
        public FighterState P1;
        public FighterState P2;
        public uint Rng;

        public static GameState Create(RulesTable rules, uint seed = 1)
        {
            var c = rules.Config;
            int half = c.StartDistance / 2;
            return new GameState
            {
                Frame = 0,
                P1 = FighterState.Create(-half, +1, c),
                P2 = FighterState.Create(+half, -1, c),
                Rng = seed == 0 ? 1u : seed,
            };
        }

        /// <summary>Field-by-field hash of the full state. Equal states always give equal hashes.</summary>
        public static uint Hash(ref GameState s)
        {
            var h = StateHasher.Create();
            h.Add(s.Frame);
            h.Add(s.Rng);
            s.P1.Hash(ref h);
            s.P2.Hash(ref h);
            return h.Value;
        }

        /// <summary>Size in bytes; budget is 4 KB per saved frame.</summary>
        public static unsafe int SizeInBytes => sizeof(GameState);
    }
}
