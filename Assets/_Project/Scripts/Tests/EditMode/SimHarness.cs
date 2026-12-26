using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Small helpers for driving the sim from tests.</summary>
    internal sealed class SimHarness
    {
        public readonly SimData Data;
        public readonly SimEvents Events = new SimEvents();
        public GameState State;

        public RulesTable Rules => Data.Rules;

        /// <summary>A match already in the Fight phase. Rules only (no moves) unless characters are given.</summary>
        public SimHarness(RulesTable rules = null, CharacterTable p1 = null, CharacterTable p2 = null)
        {
            Data = new SimData(rules ?? RulesTable.CreateDefault(), p1, p2);
            State = GameState.CreateFighting(Data.Rules);
        }

        /// <summary>Both players use the same character.</summary>
        public static SimHarness With(CharacterTable character) => new SimHarness(null, character, character);

        public ref FighterState P1 => ref State.P1;
        public ref FighterState P2 => ref State.P2;

        public void Step(InputFrame p1, InputFrame p2 = default)
        {
            // One frame of the fight: in slow motion that takes several ticks.
            do
            {
                Events.Clear();
                Simulation.Step(ref State, p1, p2, Data, Events);
            } while (State.Slow.Held);
        }

        public void Step(int ticks, InputFrame p1 = default, InputFrame p2 = default)
        {
            for (int i = 0; i < ticks; i++) Step(p1, p2);
        }

        /// <summary>P1 input in numpad notation relative to P1's current facing.</summary>
        public InputFrame P1Dir(int numpad, InputBits buttons = InputBits.None) =>
            InputFrame.FromNumpad(numpad, State.P1.Facing, buttons);

        public InputFrame P2Dir(int numpad, InputBits buttons = InputBits.None) =>
            InputFrame.FromNumpad(numpad, State.P2.Facing, buttons);

        /// <summary>Places both fighters on the ground, facing each other, P1 on the left.</summary>
        public void Place(int p1X, int p2X)
        {
            P1.X = p1X;
            P2.X = p2X;
            P1.Facing = (sbyte)(p2X >= p1X ? 1 : -1);
            P2.Facing = (sbyte)-P1.Facing;
        }

        /// <summary>Steps until the condition holds; false if it never did within the limit.</summary>
        public bool StepUntil(System.Func<SimHarness, bool> done, int maxTicks, InputFrame p1 = default, InputFrame p2 = default)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                if (done(this)) return true;
                Step(p1, p2);
            }
            return done(this);
        }

        public int MoveIndex(int player, string id) => Data.Character(player).IndexOf(id);

        public bool P1InMove(string id) => P1.InMove && P1.MoveIndex == MoveIndex(0, id);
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
