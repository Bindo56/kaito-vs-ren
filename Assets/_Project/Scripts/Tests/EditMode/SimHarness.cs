using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Small helpers for driving the sim from tests.</summary>
    internal sealed class SimHarness
    {
        public readonly RulesTable Rules;
        public readonly SimEvents Events = new SimEvents();
        public GameState State;

        public SimHarness(RulesTable rules = null)
        {
            Rules = rules ?? RulesTable.CreateDefault();
            State = GameState.Create(Rules);
        }

        public ref FighterState P1 => ref State.P1;
        public ref FighterState P2 => ref State.P2;

        public void Step(InputFrame p1, InputFrame p2 = default)
        {
            Events.Clear();
            Simulation.Step(ref State, p1, p2, Rules, Events);
        }

        public void Step(int ticks, InputFrame p1 = default, InputFrame p2 = default)
        {
            for (int i = 0; i < ticks; i++) Step(p1, p2);
        }

        /// <summary>P1 input in numpad notation relative to P1's current facing.</summary>
        public InputFrame P1Dir(int numpad, InputBits buttons = InputBits.None) =>
            InputFrame.FromNumpad(numpad, State.P1.Facing, buttons);
    }

    internal static class HistoryBuilder
    {
        /// <summary>
        /// Builds a history from numpad notation, oldest first. Each digit is one frame; "x3" style repeats are
        /// written out by the caller. Facing right unless stated.
        /// </summary>
        public static InputHistory FromNumpad(string digits, int facing = 1)
        {
            var h = new InputHistory();
            foreach (char ch in digits)
            {
                if (ch < '1' || ch > '9') continue;
                h.Push(InputFrame.FromNumpad(ch - '0', facing));
            }
            return h;
        }

        /// <summary>Repeats each step: ("2", 3) -> "222".</summary>
        public static string Hold(char digit, int frames) => new string(digit, frames);
    }
}
