namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The last 32 input frames of one fighter, stored in a fixed buffer inside <see cref="FighterState"/>.
    /// Because it is part of the state, press edges and motions are computed from the same data after a
    /// rollback as before it.
    /// </summary>
    public unsafe struct InputHistory
    {
        public const int Capacity = 32;
        const int Mask = Capacity - 1;

        fixed ushort _frames[Capacity];
        byte _head;
        byte _count;

        public int Count => _count;

        public void Push(InputFrame frame)
        {
            _head = (byte)((_head + 1) & Mask);
            _frames[_head] = frame.Bits;
            if (_count < Capacity) _count++;
        }

        /// <summary>Input from <paramref name="ago"/> ticks back; 0 is the current tick. Older than the history reads as neutral.</summary>
        public InputFrame Get(int ago)
        {
            if (ago < 0 || ago >= _count) return InputFrame.Neutral;
            return new InputFrame(_frames[(_head - ago) & Mask]);
        }

        public int Numpad(int ago, int facing) => Get(ago).Numpad(facing);

        public bool Held(InputBits bits, int ago = 0) => Get(ago).Has(bits);

        /// <summary>True when any of <paramref name="bits"/> went down on that tick.</summary>
        public bool Pressed(InputBits bits, int ago = 0)
        {
            ushort now = Get(ago).Bits;
            ushort before = Get(ago + 1).Bits;
            return (now & ~before & (ushort)bits) != 0;
        }

        internal void Hash(ref StateHasher h)
        {
            h.Add(_head);
            h.Add(_count);
            for (int i = 0; i < Capacity; i++) h.Add(_frames[i]);
        }
    }
}
