using System;

namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The deterministic 60 Hz fight simulation. <see cref="Step"/> is the only code that changes a
    /// <see cref="GameState"/>; given the same state, inputs and data it always produces the same result.
    /// </summary>
    public static class Simulation
    {
        public const int TicksPerSecond = Units.TicksPerSecond;

        /// <summary>
        /// Advances the match by one tick. Order of operations is fixed (tech design section 3.2):
        /// round gate, record input, state machines, throws, movement, projectiles, pushboxes and walls,
        /// gather and resolve contacts, facing, round flow.
        /// </summary>
        public static void Step(ref GameState s, InputFrame p1, InputFrame p2, SimData data, SimEvents events)
        {
            var rules = data.Rules;
            s.Frame++;
            if (s.SuperFreeze > 0)
            {
                // The flash: time stops, but presses still go into the history so a reversal can be buffered.
                s.SuperFreeze--;
                s.P1.Input.Push(p1);
                s.P2.Input.Push(p2);
                return;
            }
            if (s.P1.ActionId == ActionId.Thrown || s.P2.ActionId == ActionId.Thrown) s.Slow = default; // an escape needs every tick
            bool advances = s.Slow.Tick(s.P1.Hitstop > 0 || s.P2.Hitstop > 0);
            RoundLogic.PreTick(ref s, ref p1, ref p2, rules.Config);
            s.P1.Input.Push(p1);
            s.P2.Input.Push(p2);
            if (!advances)
            {
                // Between two frames of slow motion: what is pressed now comes out on the next one.
                CommandBuffer.Update(ref s.P1, data.P1, rules, true);
                CommandBuffer.Update(ref s.P2, data.P2, rules, true);
                return;
            }

            bool frozen1 = s.P1.Hitstop > 0;
            bool frozen2 = s.P2.Hitstop > 0;
            int prevX1 = s.P1.X;
            int prevX2 = s.P2.X;

            FighterLogic.Tick(ref s.P1, 0, s.Frame, data, events);
            FighterLogic.Tick(ref s.P2, 1, s.Frame, data, events);
            StartSuperFreeze(ref s, data);
            Throws.Update(ref s.P1, ref s.P2, 0, s.Frame, rules, events);
            Throws.Update(ref s.P2, ref s.P1, 1, s.Frame, rules, events);
            Throws.Slam(ref s.P1, ref s.P2, frozen1, rules.Config, ref s.Slow, 1);
            Throws.Slam(ref s.P2, ref s.P1, frozen2, rules.Config, ref s.Slow, 0);

            if (!frozen1) Movement.Apply(ref s.P1, 0, s.Frame, data, events);
            if (!frozen2) Movement.Apply(ref s.P2, 1, s.Frame, data, events);

            Projectiles.Spawn(ref s, 0, frozen1, data, events);
            Projectiles.Spawn(ref s, 1, frozen2, data, events);
            Projectiles.Update(ref s, data);

            Positioning.Resolve(ref s.P1, ref s.P2, prevX1, prevX2, frozen1, frozen2, rules);
            MarkLanding(ref s.P1, s.P2);
            MarkLanding(ref s.P2, s.P1);
            HitResolver.Run(ref s, data, events);
            Positioning.UpdateFacing(ref s.P1, ref s.P2);
            RoundLogic.PostTick(ref s, rules.Config, events);
        }

        /// <summary>Notes how close a fighter came down out of a jump attack or a hit in the air, for drawing its landing. Nothing in the sim reads it.</summary>
        static void MarkLanding(ref FighterState f, in FighterState other)
        {
            if (f.ActionId == ActionId.Landing && f.ActionFrame == 1 && f.AirMove != 0) f.LandGap = Units.Abs(other.X - f.X);
        }

        /// <summary>A super that started this tick stops the fight for its flash.</summary>
        static void StartSuperFreeze(ref GameState s, SimData data)
        {
            int frames = Math.Max(SuperFreezeOf(in s.P1, data.P1, data.Rules.Config), SuperFreezeOf(in s.P2, data.P2, data.Rules.Config));
            if (frames == 0) return;
            s.Slow = default;
            if (frames > s.SuperFreeze) s.SuperFreeze = (byte)frames;
        }

        static int SuperFreezeOf(in FighterState f, CharacterTable table, in RulesConfig c)
        {
            if (!f.InMove || f.ActionFrame != 1 || f.MoveIndex >= table.Moves.Length) return 0;
            var cmd = table.Moves[f.MoveIndex].Command;
            if (cmd.SuperCost == 0) return 0;
            return cmd.CriticalArt ? c.CriticalArtFreezeFrames : c.SuperFreezeFrames;
        }
    }
}
