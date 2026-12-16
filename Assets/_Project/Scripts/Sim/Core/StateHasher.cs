namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// FNV-1a hash fed field by field (never raw struct bytes, which can include padding).
    /// Used for SyncTest, replay checks, desync detection and the rules checksum.
    /// </summary>
    public struct StateHasher
    {
        const uint OffsetBasis = 2166136261u;
        const uint Prime = 16777619u;

        public uint Value;

        public static StateHasher Create() => new StateHasher { Value = OffsetBasis };

        public void Add(byte v)
        {
            Value = (Value ^ v) * Prime;
        }

        public void Add(ushort v)
        {
            Add((byte)v);
            Add((byte)(v >> 8));
        }

        public void Add(uint v)
        {
            Add((byte)v);
            Add((byte)(v >> 8));
            Add((byte)(v >> 16));
            Add((byte)(v >> 24));
        }

        public void Add(int v) => Add(unchecked((uint)v));
        public void Add(short v) => Add(unchecked((ushort)v));
        public void Add(sbyte v) => Add(unchecked((byte)v));
        public void Add(bool v) => Add(v ? (byte)1 : (byte)0);
    }
}
