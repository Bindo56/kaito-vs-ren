namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// A recognised player intent waiting in the input buffer until the fighter can act on it.
    /// Attack commands carry the move row in FighterState.BufferedMove.
    /// </summary>
    public enum Command : byte
    {
        None = 0,
        DashForward,
        DashBack,
        /// <summary>A move from the character's table; the row is in FighterState.BufferedMove.</summary>
        Move,
        /// <summary>Drive Parry (MP+MK).</summary>
        Parry,
    }
}
