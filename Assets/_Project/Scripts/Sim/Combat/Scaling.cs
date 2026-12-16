namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Combo damage scaling (tech design 6.9): a per-hit table, minus the scaling the combo has collected
    /// (starter from its first hit, immediate from moves like throws), never below 10%.
    /// </summary>
    public static class Scaling
    {
        static readonly int[] Table = { 100, 100, 80, 70, 60, 50, 40, 30, 20, 10 };
        public const int Minimum = 10;

        public static int Percent(int hitIndex, int collected)
        {
            int basePercent = hitIndex < Table.Length ? Table[hitIndex] : Minimum;
            int p = basePercent - collected;
            return p < Minimum ? Minimum : p;
        }

        public static int Apply(int damage, int percent) => damage * percent / 100;
    }
}
