namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Everything read-only a match needs: the rules and both characters. Never rolled back.</summary>
    public sealed class SimData
    {
        public readonly RulesTable Rules;
        public readonly CharacterTable P1;
        public readonly CharacterTable P2;
        public readonly uint Checksum;

        public SimData(RulesTable rules, CharacterTable p1, CharacterTable p2)
        {
            Rules = rules;
            P1 = p1 ?? CharacterTable.Empty;
            P2 = p2 ?? CharacterTable.Empty;
            var h = StateHasher.Create();
            h.Add(rules.Checksum);
            h.Add(P1.Checksum);
            h.Add(P2.Checksum);
            Checksum = h.Value;
        }

        /// <summary>Rules only, no character moves (movement tests).</summary>
        public SimData(RulesTable rules) : this(rules, CharacterTable.Empty, CharacterTable.Empty) { }

        public static SimData CreateDefault() => new SimData(RulesTable.CreateDefault());

        public CharacterTable Character(int player) => player == 0 ? P1 : P2;
    }
}
