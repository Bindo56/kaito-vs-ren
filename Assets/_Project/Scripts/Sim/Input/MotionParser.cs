namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Reads motions out of an <see cref="InputHistory"/>. Each motion is data: a list of direction steps
    /// (each step accepts a set of numpad directions) and a frame window from first to last step.
    /// The scan runs backwards from the newest input, taking the nearest match for each step.
    /// </summary>
    public static class MotionParser
    {
        // Numpad direction sets as bit masks (bit n = numpad n).
        const ushort N1 = 1 << 1, N2 = 1 << 2, N3 = 1 << 3, N4 = 1 << 4, N5 = 1 << 5;
        const ushort N6 = 1 << 6, N7 = 1 << 7, N8 = 1 << 8, N9 = 1 << 9;
        const ushort NotDown = N4 | N5 | N6 | N7 | N8 | N9;

        static readonly ushort[] Qcf = { N2, N3, N6 };
        static readonly ushort[] Qcb = { N2, N1, N4 };
        static readonly ushort[] Dp = { N6, N2, N3 };
        static readonly ushort[] DpShortcut = { N3, N2, N3 };
        static readonly ushort[] DownDownSteps = { N2, NotDown, N2 };
        static readonly ushort[] DoubleQcf = { N2, N3, N6, N2, N3, N6 };
        static readonly ushort[] DoubleQcb = { N2, N1, N4, N2, N1, N4 };
        static readonly ushort[] DownForward = { N2, N6 };
        static readonly ushort[] Forward = { N6, N5, N6 };
        static readonly ushort[] Back = { N4, N5, N4 };

        /// <summary>Default windows (frames). The baked rules can override them.</summary>
        public const int DefaultMotionWindow = 12;
        public const int DefaultSuperWindow = 20;
        public const int DefaultButtonWindow = 8;
        public const int DefaultDashWindow = 10;

        /// <summary>
        /// Finds the highest-priority special motion whose last direction came at most
        /// <paramref name="buttonWindow"/> frames before the newest input. Priority: supers, 623, 236 / 214, 22.
        /// </summary>
        public static Motion DetectSpecial(ref InputHistory h, int facing,
            int motionWindow = DefaultMotionWindow, int superWindow = DefaultSuperWindow, int buttonWindow = DefaultButtonWindow)
        {
            if (Match(ref h, facing, DoubleQcf, superWindow, buttonWindow)) return Motion.DoubleQuarterForward;
            if (Match(ref h, facing, DoubleQcb, superWindow, buttonWindow)) return Motion.DoubleQuarterBack;
            if (Match(ref h, facing, Dp, motionWindow, buttonWindow) ||
                Match(ref h, facing, DpShortcut, motionWindow, buttonWindow)) return Motion.DragonPunch;
            if (Match(ref h, facing, Qcf, motionWindow, buttonWindow)) return Motion.QuarterCircleForward;
            if (Match(ref h, facing, Qcb, motionWindow, buttonWindow)) return Motion.QuarterCircleBack;
            if (Match(ref h, facing, DownDownSteps, motionWindow, buttonWindow)) return Motion.DownDown;
            return Motion.None;
        }

        /// <summary>True if this exact motion is present (same windows as <see cref="DetectSpecial"/>).</summary>
        public static bool Has(ref InputHistory h, int facing, Motion motion,
            int motionWindow = DefaultMotionWindow, int superWindow = DefaultSuperWindow, int buttonWindow = DefaultButtonWindow)
        {
            switch (motion)
            {
                case Motion.QuarterCircleForward: return Match(ref h, facing, Qcf, motionWindow, buttonWindow);
                case Motion.QuarterCircleBack: return Match(ref h, facing, Qcb, motionWindow, buttonWindow);
                case Motion.DragonPunch:
                    return Match(ref h, facing, Dp, motionWindow, buttonWindow) ||
                           Match(ref h, facing, DpShortcut, motionWindow, buttonWindow);
                case Motion.DownDown: return Match(ref h, facing, DownDownSteps, motionWindow, buttonWindow);
                case Motion.DoubleQuarterForward: return Match(ref h, facing, DoubleQcf, superWindow, buttonWindow);
                case Motion.DoubleQuarterBack: return Match(ref h, facing, DoubleQcb, superWindow, buttonWindow);
                case Motion.DashForward: return DetectDash(ref h, facing) == Motion.DashForward;
                case Motion.DashBack: return DetectDash(ref h, facing) == Motion.DashBack;
                default: return false;
            }
        }

        /// <summary>
        /// The same motion for a moment without hurry: down, down with the stick let go in between, or down and then forward,
        /// with or without the diagonal. Every other motion as in <see cref="Has"/>.
        /// </summary>
        public static bool Taps(ref InputHistory h, int facing, Motion motion, int window, int buttonWindow) =>
            motion == Motion.QuarterCircleForward ? Match(ref h, facing, DownForward, window, buttonWindow)
                : Has(ref h, facing, motion, window, window, buttonWindow);

        /// <summary>
        /// Dash taps (66 / 44): the second tap must land on the newest frame, so a held direction
        /// produces one dash, not one per frame.
        /// </summary>
        public static Motion DetectDash(ref InputHistory h, int facing, int window = DefaultDashWindow)
        {
            int now = h.Numpad(0, facing);
            if (now == h.Numpad(1, facing)) return Motion.None;
            if (now == 6 && Match(ref h, facing, Forward, window, 0)) return Motion.DashForward;
            if (now == 4 && Match(ref h, facing, Back, window, 0)) return Motion.DashBack;
            return Motion.None;
        }

        /// <summary>
        /// Core matcher. The last step must appear within <paramref name="lastStepWithin"/> frames of the newest
        /// input; every earlier step must appear strictly earlier, and the whole motion must fit in
        /// <paramref name="window"/> frames.
        /// </summary>
        static bool Match(ref InputHistory h, int facing, ushort[] steps, int window, int lastStepWithin)
        {
            int count = h.Count;
            int ago = 0;
            int last = steps.Length - 1;

            while (ago <= lastStepWithin && ago < count && !Accepts(steps[last], h.Numpad(ago, facing))) ago++;
            if (ago > lastStepWithin || ago >= count) return false;

            int lastAgo = ago;
            for (int k = last - 1; k >= 0; k--)
            {
                ago++;
                while (ago < count && ago - lastAgo <= window && !Accepts(steps[k], h.Numpad(ago, facing))) ago++;
                if (ago >= count || ago - lastAgo > window) return false;
            }
            return true;
        }

        static bool Accepts(ushort set, int numpad) => (set & (1 << numpad)) != 0;
    }
}
