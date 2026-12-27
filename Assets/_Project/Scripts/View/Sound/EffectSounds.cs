namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// The sounds of the area Effects that do not begin with an effect of the same name, and so are asked for where the thing happens:
    /// a ball that leaves the hands and the painted words.
    /// </summary>
    public static class EffectSounds
    {
        public const string KaitoKiThrow = "Kaito_KiThrow", RenFlameThrow = "Ren_FlameThrow";

        /// <summary>The name of a special or a Drive move, and that of a super.</summary>
        public const string Move = "Word_Move", Super = "Word_Super";
        public const string Counter = "Word_Counter", Punish = "Word_Punish";
        /// <summary>The HITS counter goes up; a damage number.</summary>
        public const string Hits = "Word_Hits", Number = "Word_Number";
        /// <summary>The paint wipe begins to cover the picture.</summary>
        public const string Wipe = "Word_Wipe";

        public static readonly string[] All = { KaitoKiThrow, RenFlameThrow, Move, Super, Counter, Punish, Hits, Number, Wipe };
    }
}
