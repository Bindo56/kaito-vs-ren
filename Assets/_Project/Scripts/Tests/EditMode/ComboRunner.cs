using System;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Plays P1 inputs against a standing, non-blocking P2 and records the combo. Inputs are numpad
    /// directions relative to P1's facing. Waits are driven by state (hit landed, move ending), the way a
    /// player reacts, so the scripts stay readable and don't depend on exact frame counts.
    /// </summary>
    internal sealed class ComboRunner
    {
        public readonly SimHarness Sim;
        public int MaxComboHits { get; private set; }
        public int ComboDamage { get; private set; }
        public bool Dropped { get; private set; }
        /// <summary>The victim's multiplier scaling at the combo's last hit (it resets once they recover).</summary>
        public int LastMultiplier { get; private set; }
        public InputFrame P2Input;
        int _lastHits;

        public ComboRunner(SimHarness sim) { Sim = sim; }

        public ref FighterState P1 => ref Sim.P1;
        public ref FighterState P2 => ref Sim.P2;

        void Step(InputFrame p1)
        {
            Sim.Step(p1, P2Input);
            int hits = Sim.P2.ComboHits;
            if (hits > 0 && _lastHits == 0 && MaxComboHits > 0) Dropped = true; // a second combo started
            _lastHits = hits;
            if (hits > 0) LastMultiplier = Sim.P2.ComboMultiplier;
            if (hits > MaxComboHits)
            {
                MaxComboHits = hits;
                ComboDamage = Sim.P2.ComboDamage;
            }
        }

        public ComboRunner Tap(int numpad, InputBits buttons = InputBits.None)
        {
            Step(Sim.P1Dir(numpad, buttons));
            return this;
        }

        /// <summary>One frame per digit; buttons go on the last one ("236" + LP = quarter circle punch).</summary>
        public ComboRunner Motion(string digits, InputBits buttons)
        {
            for (int i = 0; i < digits.Length; i++)
                Tap(digits[i] - '0', i == digits.Length - 1 ? buttons : InputBits.None);
            return this;
        }

        public ComboRunner Hold(int numpad, int frames)
        {
            for (int i = 0; i < frames; i++) Tap(numpad);
            return this;
        }

        public ComboRunner WaitUntil(Func<SimHarness, bool> condition, int holdNumpad = 5, int maxTicks = 180)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                if (condition(Sim)) return this;
                Tap(holdNumpad);
            }
            throw new InvalidOperationException($"Timed out at frame {Sim.State.Frame}: P1 {Sim.P1.ActionId} f{Sim.P1.ActionFrame}, " +
                                                $"P2 {Sim.P2.ActionId} hits {Sim.P2.ComboHits}");
        }

        /// <summary>Waits for the combo counter to reach <paramref name="hits"/>.</summary>
        public ComboRunner WaitForHit(int hits, int holdNumpad = 5) =>
            WaitUntil(s => s.P2.ComboHits >= hits, holdNumpad, 120);

        /// <summary>Waits until P1's current move has at most <paramref name="framesLeft"/> frames left.</summary>
        public ComboRunner WaitForRecovery(int framesLeft, int holdNumpad = 5) =>
            WaitUntil(s => s.P1.InMove && s.Data.P1.MoveFor(s.P1.Action).Total - s.P1.ActionFrame <= framesLeft, holdNumpad);

        public ComboRunner WaitForLanding(int holdNumpad = 5) =>
            WaitUntil(s => s.P1.ActionId == ActionId.Landing, holdNumpad);

        public ComboRunner Settle(int maxTicks = 300)
        {
            for (int i = 0; i < maxTicks && !(Sim.P1.ActionId.IsNeutral() && Sim.P2.ActionId.IsNeutral()); i++) Tap(5);
            return this;
        }
    }
}
