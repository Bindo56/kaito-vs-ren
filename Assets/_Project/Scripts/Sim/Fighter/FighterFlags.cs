using System;

namespace ConceptHaus.Fighting.Sim
{
    [Flags]
    public enum FighterFlags : ushort
    {
        None = 0,
        Airborne = 1 << 0,
    }
}
