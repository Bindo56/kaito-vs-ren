using System;

namespace ConceptHaus.Fighting.Sim
{
    /// <summary>One bit per direction and button. Directions are absolute (screen left / right).</summary>
    [Flags]
    public enum InputBits : ushort
    {
        None = 0,
        Up = 1 << 0,
        Down = 1 << 1,
        Left = 1 << 2,
        Right = 1 << 3,
        LP = 1 << 4,
        MP = 1 << 5,
        HP = 1 << 6,
        LK = 1 << 7,
        MK = 1 << 8,
        HK = 1 << 9,
        Start = 1 << 10,

        Directions = Up | Down | Left | Right,
        Punches = LP | MP | HP,
        Kicks = LK | MK | HK,
        Attacks = Punches | Kicks,
    }

    /// <summary>
    /// Everything one player pressed on one tick, packed into 16 bits. This is the only thing the
    /// sim reads from the outside world, the only thing sent online and the only thing a replay stores.
    /// </summary>
    public readonly struct InputFrame : IEquatable<InputFrame>
    {
        public readonly ushort Bits;

        public InputFrame(ushort bits) { Bits = bits; }
        public InputFrame(InputBits bits) { Bits = (ushort)bits; }

        public static readonly InputFrame Neutral = default;

        public bool Has(InputBits bits) => (Bits & (ushort)bits) == (ushort)bits;
        public bool Any(InputBits bits) => (Bits & (ushort)bits) != 0;
        public InputBits Buttons => (InputBits)Bits & InputBits.Attacks;

        /// <summary>
        /// Numpad notation relative to facing: 6 = toward the opponent, 4 = away, 2 = down, 8 = up, 5 = neutral.
        /// </summary>
        public int Numpad(int facing)
        {
            int h = (Has(InputBits.Right) ? 1 : 0) - (Has(InputBits.Left) ? 1 : 0);
            int v = (Has(InputBits.Up) ? 1 : 0) - (Has(InputBits.Down) ? 1 : 0);
            if (facing < 0) h = -h;
            return 5 + h + 3 * v;
        }

        /// <summary>
        /// SOCD cleaning, applied when a device is sampled: left + right = neutral, up + down = up.
        /// </summary>
        public static InputFrame Clean(InputBits raw)
        {
            if ((raw & (InputBits.Left | InputBits.Right)) == (InputBits.Left | InputBits.Right))
                raw &= ~(InputBits.Left | InputBits.Right);
            if ((raw & (InputBits.Up | InputBits.Down)) == (InputBits.Up | InputBits.Down))
                raw &= ~InputBits.Down;
            return new InputFrame(raw);
        }

        /// <summary>Builds a frame from numpad notation (used by the CPU, scripted inputs and tests).</summary>
        public static InputFrame FromNumpad(int numpad, int facing, InputBits buttons = InputBits.None)
        {
            int n = numpad - 1;
            int h = n % 3 - 1;
            int v = n / 3 - 1;
            if (facing < 0) h = -h;
            InputBits bits = buttons;
            if (h > 0) bits |= InputBits.Right;
            if (h < 0) bits |= InputBits.Left;
            if (v > 0) bits |= InputBits.Up;
            if (v < 0) bits |= InputBits.Down;
            return new InputFrame(bits);
        }

        public bool Equals(InputFrame other) => Bits == other.Bits;
        public override bool Equals(object obj) => obj is InputFrame f && f.Bits == Bits;
        public override int GetHashCode() => Bits;
        public override string ToString() => ((InputBits)Bits).ToString();
    }
}
