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
        /// <summary>Drive gauge emptied: no Drive actions until it refills completely.</summary>
        Burnout = 1 << 4,
        /// <summary>The next normal comes out of a Drive Rush and gets extra stun.</summary>
        DriveRushBonus = 1 << 5,
        /// <summary>A Drive Rush was used mid-combo: the next hit applies the Drive Rush multiplier.</summary>
        DriveRushScaling = 1 << 6,
        /// <summary>The current Drive Parry has parried at least one attack.</summary>
        Parried = 1 << 7,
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
