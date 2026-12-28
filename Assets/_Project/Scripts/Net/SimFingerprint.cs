using System.Globalization;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// A short code for how the fight plays in this build. Two builds with other rules, move data or simulation code get
    /// another one, and must not fight each other: they would drift apart. It is found by playing a fixed script.
    /// </summary>
    public static class SimFingerprint
    {
        const int Frames = 1200;

        public static string Of(SimData data)
        {
            var state = GameState.Create(data.Rules);
            var events = new SimEvents();
            uint rng = 0x9E3779B9, hash = data.Checksum;
            InputFrame p1 = InputFrame.Neutral, p2 = InputFrame.Neutral;
            for (int f = 0; f < Frames; f++)
            {
                if (f % 5 == 0) p1 = Next(ref rng);
                if (f % 7 == 0) p2 = Next(ref rng);
                events.Clear();
                Simulation.Step(ref state, p1, p2, data, events);
                hash = hash * 16777619 ^ GameState.Hash(ref state);
            }
            return hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>A direction, and a button about half of the time.</summary>
        static InputFrame Next(ref uint rng)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            var bits = (rng & 3) == 0 ? InputBits.None : (rng & 3) == 1 ? InputBits.Left : InputBits.Right;
            uint height = rng >> 2 & 7;
            if (height == 0) bits |= InputBits.Up;
            else if (height < 3) bits |= InputBits.Down;
            switch (rng >> 5 & 15)
            {
                case 0: bits |= InputBits.LP; break;
                case 1: bits |= InputBits.MP; break;
                case 2: bits |= InputBits.HP; break;
                case 3: bits |= InputBits.LK; break;
                case 4: bits |= InputBits.MK; break;
                case 5: bits |= InputBits.HK; break;
                case 6: bits |= InputBits.LP | InputBits.LK; break;
                case 7: bits |= InputBits.HP | InputBits.HK; break;
                case 8: bits |= InputBits.MP | InputBits.MK; break;
            }
            return InputFrame.Clean(bits);
        }
    }
}
