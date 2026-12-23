namespace ConceptHaus.Fighting.Game
{
    public enum GameMode : byte
    {
        Versus,     // two people on one machine
        VsCpu,
        Training,
        Online,     // the other player is on another machine
    }

    /// <summary>Everything chosen before a match: mode, fighters and the CPU's level.</summary>
    public struct MatchSetup
    {
        public GameMode Mode;
        /// <summary>Roster indices.</summary>
        public int P1Character, P2Character;
        /// <summary>1 to 8 when P2 is the CPU.</summary>
        public int CpuLevel;

        public bool P2IsCpu => Mode == GameMode.VsCpu;
        public bool Mirror => P1Character == P2Character;
    }
}
