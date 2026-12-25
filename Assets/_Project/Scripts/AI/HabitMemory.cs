namespace ConceptHaus.Fighting.AI
{
    public enum Habit : byte
    {
        JumpsIn,        // answers our neutral game by jumping
        Shoots,         // throws projectiles from far away
        Throws,         // goes for the throw when close
        Guards,         // blocks what we do up close instead of getting hit
        WakesUpSwinging,// attacks off the floor
        Impacts,        // uses Drive Impact
        Count,
    }

    /// <summary>
    /// What the opponent has been doing lately, each habit 0 to 100. Starts undecided, moves a fifth of the way with
    /// every occasion it was or was not done, so it takes a few repeats to be noticed and a few to be forgiven.
    /// </summary>
    public sealed class HabitMemory
    {
        public const int Unknown = 30;
        readonly int[] _rate = new int[(int)Habit.Count];

        public HabitMemory() => Clear();

        public int this[Habit h] => _rate[(int)h];

        public void Saw(Habit h, bool did)
        {
            ref int r = ref _rate[(int)h];
            r += ((did ? 100 : 0) - r) / 5;
        }

        /// <summary>100 for an undecided habit, up to 250 for a strong one: how much to favour the answer to it.</summary>
        public int Lean(Habit h)
        {
            int over = _rate[(int)h] - Unknown;
            return over <= 0 ? 100 : 100 + over * 150 / (100 - Unknown);
        }

        public void Clear()
        {
            for (int i = 0; i < _rate.Length; i++) _rate[i] = Unknown;
        }
    }
}
