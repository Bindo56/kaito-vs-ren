namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Chance for what is only seen and heard: which take of a clip, where paint falls, when the tram comes. It is worked out
    /// from the match's seed and from what it is for, never from how often it was asked, so that both sides of an online match
    /// get the same. The simulation has its own and never reads this.
    /// </summary>
    public static class MatchChance
    {
        /// <summary>Set when a match begins; online both machines share it.</summary>
        public static uint Seed { get; set; } = 1;

        /// <summary>0 up to, but not including, 1.</summary>
        public static float Value(int what, int which, int part = 0) => (Mix(what, which, part) >> 8) / 16777216f;
        public static float Range(float from, float to, int what, int which, int part = 0) => from + (to - from) * Value(what, which, part);
        /// <summary>A whole number from 0 up to, but not including, <paramref name="count"/>.</summary>
        public static int Pick(int count, int what, int which, int part = 0) => (int)(Mix(what, which, part) % (uint)count);

        /// <summary>A number for a name, the same on every machine.</summary>
        public static int Of(string name)
        {
            uint h = 2166136261;
            foreach (char c in name) h = (h ^ c) * 16777619;
            return (int)h;
        }

        static uint Mix(int a, int b, int c)
        {
            uint h = Seed;
            h = Turn(h ^ (uint)a);
            h = Turn(h + 0x9E3779B9 ^ (uint)b);
            return Turn(h + 0x9E3779B9 ^ (uint)c);
        }

        static uint Turn(uint h)
        {
            h ^= h >> 16;
            h *= 0x85EBCA6B;
            h ^= h >> 13;
            h *= 0xC2B2AE35;
            return h ^ h >> 16;
        }
    }
}
