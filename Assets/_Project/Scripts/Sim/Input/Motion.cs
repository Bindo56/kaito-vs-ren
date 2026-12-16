namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Directional motions, in numpad notation for a fighter facing right.</summary>
    public enum Motion : byte
    {
        None = 0,
        QuarterCircleForward,   // 236
        QuarterCircleBack,      // 214
        DragonPunch,            // 623 (also 3-2-3, and 6-3-2-3 through the same pattern)
        DownDown,               // 22
        DoubleQuarterForward,   // 236236
        DoubleQuarterBack,      // 214214
        DashForward,            // 66
        DashBack,               // 44
    }
}
