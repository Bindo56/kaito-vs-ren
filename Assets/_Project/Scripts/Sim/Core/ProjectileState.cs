namespace ConceptHaus.Fighting.Sim
{
    public struct ProjectileState
    {
        public bool Active;
        public byte Owner;
        public sbyte Facing;
        public byte HitsLeft;
        public byte Cooldown;
        public short Move;      // owner's move row that spawned it (its ProjectileDef)
        public short Life;
        public int X, Y;

        internal void Hash(ref StateHasher h)
        {
            h.Add(Active); h.Add(Owner); h.Add(Facing); h.Add(HitsLeft); h.Add(Cooldown);
            h.Add(Move); h.Add(Life); h.Add(X); h.Add(Y);
        }
    }

    /// <summary>Fixed capacity of four projectiles, stored inline so the game state stays a flat value.</summary>
    public struct ProjectileSet
    {
        public const int Capacity = 4;
        public ProjectileState A, B, C, D;

        public static ref ProjectileState At(ref ProjectileSet set, int i)
        {
            switch (i)
            {
                case 0: return ref set.A;
                case 1: return ref set.B;
                case 2: return ref set.C;
                default: return ref set.D;
            }
        }

        internal void Hash(ref StateHasher h)
        {
            A.Hash(ref h); B.Hash(ref h); C.Hash(ref h); D.Hash(ref h);
        }
    }
}
