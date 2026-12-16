namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Fixed-point world units used by the simulation. Positions and velocities are integers so the
    /// sim gives bit-identical results on every machine. 1 metre = 100,000 units, 1 cm = 1,000 units.
    /// </summary>
    public static class Units
    {
        public const int PerMeter = 100_000;
        public const int PerCentimeter = 1_000;
        public const int TicksPerSecond = 60;

        public static int Cm(int centimetres) => centimetres * PerCentimeter;

        public static int Sign(int v) => v > 0 ? 1 : v < 0 ? -1 : 0;
        public static int Abs(int v) => v < 0 ? -v : v;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        /// <summary>Integer division rounded to nearest (half away from zero). Used by the rules baker.</summary>
        public static int DivRound(int numerator, int denominator)
        {
            int half = denominator / 2;
            return numerator >= 0 ? (numerator + half) / denominator : (numerator - half) / denominator;
        }
    }
}
