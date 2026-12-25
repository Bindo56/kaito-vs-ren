using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The game stops for a moment whenever something lands: every hit of every move of both fighters, clean and
    /// blocked, for the length the rules give it, with nobody moving meanwhile. It costs no frame advantage
    /// (<see cref="FrameDataTests"/>) and no damage.
    /// </summary>
    public class HitPauseTests
    {
        static readonly string[] Fighters = { "Kaito", "Ren" };

        static IEnumerable<TestCaseData> Moves()
        {
            foreach (var name in Fighters)
                foreach (var m in TestCharacters.ByName(name).Moves)
                    foreach (bool guard in new[] { false, true })
                        if (m.Kind != MoveKind.Throw) yield return new TestCaseData(name, m.Id, guard);
        }

        static IEnumerable<TestCaseData> Supers()
        {
            foreach (var name in Fighters)
                foreach (var m in TestCharacters.ByName(name).Moves)
                    if (m.Kind == MoveKind.Super)
                        foreach (int cm in m.Projectile != null ? new[] { 60, 120, 200, 300, 450 } : new[] { 60, 90, 120 })
                            foreach (bool crouch in new[] { false, true }) yield return new TestCaseData(name, m.Id, cm, crouch);
        }

        static SimHarness Start(string fighter, string id, int cm, out MoveDef move)
        {
            var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(fighter == "Ren" ? "Kaito" : "Ren"));
            h.Place(-Units.Cm(cm) / 2, Units.Cm(cm) / 2);
            var c = h.Rules.Config;
            int index = h.MoveIndex(0, id);
            move = h.Data.P1.Moves[index];
            h.P1.Super = c.SuperBar * c.SuperBars;
            if (move.Command.CriticalArt) h.P1.Health = c.CriticalArtHealth;
            if (move.Posture == Posture.Airborne)
            {
                h.P1.Y = Units.Cm(60);
                h.P1.Flags |= FighterFlags.Airborne | FighterFlags.AirActionUsed;
            }
            FighterLogic.StartMove(ref h.P1, index, 0, h.State.Frame, h.Data.P1, c, h.Events);
            return h;
        }

        static int Expected(MoveDef m, int hit, bool guard, in RulesConfig c)
        {
            var def = m.Projectile != null ? m.Projectile.HitWith(m.Projectile.Hits - hit) : m.Hits[hit];
            return guard ? HitPause.Blocked(def, c) : HitPause.Clean(def, c);
        }

        static bool Happened(SimHarness h, SimEventType type)
        {
            for (int i = 0; i < h.Events.Count; i++) if (h.Events[i].Type == type) return true;
            return false;
        }

        /// <summary>Everything about a fighter that a picture shows.</summary>
        static (int, int, short, short, short) Pose(in FighterState f) => (f.X, f.Y, f.Action, f.ActionFrame, f.Stun);

        [TestCaseSource(nameof(Moves))]
        public void EveryHit_StopsBothFighters_ForItsPause(string fighter, string id, bool guard)
        {
            var h = Start(fighter, id, 70, out var m);
            var c = h.Rules.Config;
            int hits = m.Projectile != null ? m.Projectile.Hits : m.Hits.Length, landed = 0;
            bool ball = m.Projectile != null;
            bool low = !ball && m.Hits[0].Height == HitHeight.Low;
            int victimLeft = 0;
            for (int i = 0; i < 400 && (landed < hits || h.P2.Hitstop > 0); i++)
            {
                var one = h.P1;
                var two = h.P2;
                bool holds = guard && (h.P2.ActionId.IsBlockstun() || h.P1.ActionFrame >= m.Startup - 1);
                h.Step(InputFrame.Neutral, holds ? h.P2Dir(low ? 1 : 4) : InputFrame.Neutral);
                bool touched = Happened(h, guard ? SimEventType.Block : SimEventType.Hit);
                if (touched)
                {
                    int pause = Expected(m, landed, guard, c);
                    Assert.Greater(pause, 0, $"{id} hit {landed + 1} has a pause");
                    Assert.AreEqual(pause, h.P2.Hitstop, $"{id} hit {landed + 1}, victim");
                    if (!ball) Assert.AreEqual(pause, h.P1.Hitstop, $"{id} hit {landed + 1}, attacker");
                    landed++;
                    victimLeft = pause;
                    continue;
                }
                if (victimLeft > 0)
                {
                    Assert.AreEqual(--victimLeft, h.P2.Hitstop, $"{id} the pause runs down frame by frame");
                    Assert.AreEqual(Pose(two), Pose(h.P2), $"{id} the victim moved with {victimLeft} frames of pause left");
                    if (!ball || one.Hitstop > 0) Assert.AreEqual(Pose(one), Pose(h.P1), $"{id} the attacker moved with {victimLeft} frames of pause left");
                }
            }
            Assert.AreEqual(hits, landed, $"{id}: every hit lands");
        }

        [TestCaseSource(nameof(Supers))]
        public void Super_DealsAllOfItsDamage(string fighter, string id, int cm, bool crouch)
        {
            var h = Start(fighter, id, cm, out var m);
            int full = m.Projectile != null ? m.Projectile.Hits * m.Projectile.Hit.Damage : 0;
            foreach (var hit in m.Hits) full += hit.Damage;
            int health = h.P2.Health;
            for (int i = 0; i < 300; i++) h.Step(InputFrame.Neutral, crouch ? h.P2Dir(2) : InputFrame.Neutral);
            Assert.AreEqual(full, health - h.P2.Health);
        }

        [TestCase("Throw")]
        [TestCase("BackThrow")]
        public void Throw_StopsBoth_AsTheBodyLands(string id)
        {
            foreach (var fighter in Fighters)
            {
                var h = Start(fighter, id, 70, out _);
                Assert.IsTrue(h.StepUntil(x => x.P2.ActionId == ActionId.Knockdown && x.P2.ActionFrame == Sim.Throws.SlamFrame, 80));
                Assert.AreEqual(h.Rules.Config.PauseThrow, h.P2.Hitstop);
                Assert.AreEqual(h.Rules.Config.PauseThrow, h.P1.Hitstop);
                var one = Pose(h.P1);
                var two = Pose(h.P2);
                while (h.P2.Hitstop > 0)
                {
                    h.Step(1);
                    Assert.AreEqual(one, Pose(h.P1));
                    Assert.AreEqual(two, Pose(h.P2));
                }
            }
        }

        [TestCase("Kaito", "5LP")]
        [TestCase("Kaito", "236LP")]
        [TestCase("Kaito", "SA1")]
        [TestCase("Ren", "SA3")]
        [TestCase("Ren", "Throw")]
        public void TheBlowThatEndsTheRound_StopsBothLongest_AndTheFallKeepsItsTime(string fighter, string id)
        {
            var h = Start(fighter, id, 70, out _);
            var c = h.Rules.Config;
            h.P2.Health = 100;
            Assert.IsTrue(h.StepUntil(x => x.State.Round.Phase == RoundPhase.KO, 120));
            int falling = 0;
            if (id == "Throw") // the round is over in the hands, the pause comes when the back hits the floor
                for (; h.P2.ActionFrame < Sim.Throws.SlamFrame; falling++) h.Step(1);
            Assert.AreEqual(c.PauseRoundEnd, h.P1.Hitstop);
            Assert.AreEqual(c.PauseRoundEnd, h.P2.Hitstop);
            h.Step(c.PauseRoundEnd);
            Assert.AreEqual(0, h.P2.Hitstop);
            Assert.LessOrEqual(h.State.Round.PhaseFrame, 1 + falling);
        }

        /// <summary>A hit with a length of its own, set in the Move Editor, uses that one.</summary>
        [Test]
        public void AHitsOwnLength_ReplacesTheOneOfTheRules()
        {
            var c = RulesConfig.Default;
            Assert.AreEqual(c.PauseHeavy, HitPause.Clean(new HitDef { Strength = HitStrength.Heavy }, c));
            Assert.Less(HitPause.Blocked(new HitDef { Strength = HitStrength.Heavy }, c), c.PauseHeavy);
            Assert.AreEqual(3, HitPause.Clean(new HitDef { Strength = HitStrength.Heavy, Hitstop = 3 }, c));
            Assert.AreEqual(3, HitPause.Blocked(new HitDef { Strength = HitStrength.Heavy, Hitstop = 3 }, c));
        }
    }
}
