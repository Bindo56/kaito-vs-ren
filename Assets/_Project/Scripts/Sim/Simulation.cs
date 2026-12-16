namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The deterministic 60 Hz fight simulation. <see cref="Step"/> is the only code that changes a
    /// <see cref="GameState"/>; given the same state, inputs and rules it always produces the same result.
    /// </summary>
    public static class Simulation
    {
        public const int TicksPerSecond = Units.TicksPerSecond;

        /// <summary>
        /// Advances the match by one tick. Order of operations is fixed (tech design section 3.2):
        /// record input, state machine, movement, pushboxes and walls, facing.
        /// </summary>
        public static void Step(ref GameState s, InputFrame p1, InputFrame p2, RulesTable rules, SimEvents events)
        {
            s.Frame++;
            s.P1.Input.Push(p1);
            s.P2.Input.Push(p2);

            int prevX1 = s.P1.X;
            int prevX2 = s.P2.X;

            FighterLogic.Tick(ref s.P1, 0, s.Frame, rules, events);
            FighterLogic.Tick(ref s.P2, 1, s.Frame, rules, events);

            Movement.Apply(ref s.P1, 0, s.Frame, rules, events);
            Movement.Apply(ref s.P2, 1, s.Frame, rules, events);

            Positioning.Resolve(ref s.P1, ref s.P2, prevX1, prevX2, rules);
            Positioning.UpdateFacing(ref s.P1, ref s.P2);
        }
    }
}
