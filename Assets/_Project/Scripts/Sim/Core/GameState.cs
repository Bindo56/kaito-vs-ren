namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The whole match at one tick. Only <see cref="Simulation.Step"/> changes it. Copying the struct saves a
    /// frame for rollback; assigning it back loads that frame.
    /// </summary>
    public struct GameState
    {
        public int Frame;
        public RoundState Round;
        public FighterState P1;
        public FighterState P2;
        public ProjectileSet Projectiles;
        public uint Rng;
        /// <summary>Frames left of a super freeze: nothing moves, inputs are still recorded.</summary>
        public byte SuperFreeze;
        /// <summary>The slow motion after a special hit, a super or the last blow of a round.</summary>
        public SlowMotion Slow;

        /// <summary>A new match, starting in the Ready phase of round 1.</summary>
        public static GameState Create(RulesTable rules, uint seed = 1)
        {
            var s = new GameState { Rng = seed == 0 ? 1u : seed };
            RoundLogic.StartMatch(ref s, rules.Config);
            return s;
        }

        /// <summary>A state already in the Fight phase (tests and training mode).</summary>
        public static GameState CreateFighting(RulesTable rules, uint seed = 1)
        {
            var s = Create(rules, seed);
            s.Round.Phase = RoundPhase.Fight;
            s.Round.PhaseFrame = 0;
            return s;
        }

        public static ref FighterState Fighter(ref GameState s, int player)
        {
            if (player == 0) return ref s.P1;
            return ref s.P2;
        }

        /// <summary>Field-by-field hash of the full state. Equal states always give equal hashes.</summary>
        public static uint Hash(ref GameState s)
        {
            var h = StateHasher.Create();
            h.Add(s.Frame);
            h.Add(s.Rng);
            h.Add(s.SuperFreeze);
            s.Slow.Hash(ref h);
            s.Round.Hash(ref h);
            s.P1.Hash(ref h);
            s.P2.Hash(ref h);
            s.Projectiles.Hash(ref h);
            return h.Value;
        }

        /// <summary>Size in bytes; budget is 4 KB per saved frame.</summary>
        public static unsafe int SizeInBytes => sizeof(GameState);
    }
}
