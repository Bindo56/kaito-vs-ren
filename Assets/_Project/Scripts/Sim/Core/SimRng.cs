namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// xorshift32 random numbers. The seed lives in <see cref="GameState"/>, so a rollback restores it
    /// and both online peers draw the same sequence.
    /// </summary>
    public static class SimRng
    {
        public static uint Next(ref uint state)
        {
            uint x = state == 0 ? 0x9E3779B9u : state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Uniform value in [0, maxExclusive).</summary>
        public static int Range(ref uint state, int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)(Next(ref state) % (uint)maxExclusive);
        }
    }
}
