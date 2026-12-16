using System;

namespace ConceptHaus.Fighting.Sim
{
    [Flags]
    public enum FighterFlags : ushort
    {
        None = 0,
        Airborne = 1 << 0,
        KnockdownOnLanding = 1 << 1,
        AirActionUsed = 1 << 2,
        ThrowIsBack = 1 << 3,
    }

    /// <summary>What the current move has done so far (reset when a move starts).</summary>
    [Flags]
    public enum MoveFlags : byte
    {
        None = 0,
        Contact = 1 << 0,   // hit or blocked: cancel windows open
        Hit = 1 << 1,
        Blocked = 1 << 2,
        Whiffed = 1 << 3,
    }
}
