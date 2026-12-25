namespace ConceptHaus.Fighting.Sim
{
    /// <summary>The hit that slows the fight down. The view picks its shot by it.</summary>
    public enum SlowKind : byte { None, Special, SpecialFar, DriveImpact, SuperFirst, SuperLast, CriticalLast, RoundEnd, Heavy }

    /// <summary>
    /// Slow motion after a hit, part of the state like everything else, so both machines slow down on the same ticks and a
    /// rollback replays it. While it runs, the fight goes one frame on only on some of the 60 ticks of a second; on the ticks
    /// between them only the players' inputs are taken in. A fight frame itself is the same as at full speed: damage, frame
    /// advantage, combos and the round timer do not notice. It waits for the hit pause to end first.
    /// </summary>
    public struct SlowMotion
    {
        const int Full = 100;

        public SlowKind Kind;
        /// <summary>Who hit (0 or 1), and with what: the row of the move, or -1 for a throw.</summary>
        public byte Player;
        public short Move;
        /// <summary>Ticks since the hit, the pause included.</summary>
        public short Since;
        /// <summary>Fight frames since the hit.</summary>
        public short Frames;
        /// <summary>Slow ticks left, and how many of them the speed takes to come back.</summary>
        public short Left;
        public byte Ease;
        /// <summary>Lowest speed, in percent.</summary>
        public byte Percent;
        /// <summary>How far the fight has come from the frame before to this one, in percent; 100 at full speed.</summary>
        public byte Part;
        /// <summary>The last tick did not move the fight on.</summary>
        public bool Held;

        public bool Active => Left > 0;

        /// <summary>Speed of the fight on this tick, in percent.</summary>
        public int Speed => Left <= 0 ? Full : Left >= Ease ? Percent : Full - (Full - Percent) * Left / Ease;

        /// <summary>How far the picture is from the frame before (0) to this one (1).</summary>
        public float Between => Active ? Part / (float)Full : 1f;

        public void Begin(SlowKind kind, int player, int move, int percent, int frames, int ease)
        {
            if (frames <= 0 || percent >= Full) return;
            this = new SlowMotion
            {
                Kind = kind, Player = (byte)player, Move = (short)move, Left = (short)frames, Percent = (byte)percent,
                Ease = (byte)Units.Min(ease, frames), Part = Full,
            };
        }

        /// <summary>One tick. False when the fight does not move on.</summary>
        internal bool Tick(bool paused)
        {
            Held = false;
            if (Kind == SlowKind.None) return true;
            Since++;
            if (paused) { Part = Full; Frames++; return true; }
            if (Left <= 0) { this = default; return true; }
            int part = Part + Speed;
            Left--;
            Held = part <= Full;
            Part = (byte)(Held ? part : part - Full);
            if (!Held) Frames++;
            return !Held;
        }

        internal void Hash(ref StateHasher h)
        {
            h.Add((byte)Kind); h.Add(Player); h.Add(Move); h.Add(Since); h.Add(Frames); h.Add(Left); h.Add(Ease); h.Add(Percent); h.Add(Part); h.Add(Held);
        }
    }
}
