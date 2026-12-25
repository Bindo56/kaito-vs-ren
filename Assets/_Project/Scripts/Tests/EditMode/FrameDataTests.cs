using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Measures every grounded attack of both fighters in the sim and checks it against its authored frame data:
    /// startup (press to first contact), and frame advantage on hit and on block (the tick the victim can
    /// act minus the tick the attacker can act). Hitstun is derived from this data, so a regression in
    /// stun, hitstop or state timing shows up here.
    /// </summary>
    public class FrameDataTests
    {
        static readonly string[] Fighters = { "Kaito", "Ren" };

        static IEnumerable<TestCaseData> GroundAttacks()
        {
            foreach (var name in Fighters)
                foreach (var m in TestCharacters.ByName(name).Moves)
                    if (m.Posture != Posture.Airborne && m.Kind != MoveKind.Throw) yield return new TestCaseData(name, m.Id);
        }

        static IEnumerable<TestCaseData> StunAttacks()
        {
            foreach (var name in Fighters)
                foreach (var m in TestCharacters.ByName(name).Moves)
                {
                    if (m.Posture == Posture.Airborne || m.Kind == MoveKind.Throw) continue;
                    // Every hit must leave the victim standing, or the advantage is a knockdown's.
                    bool stun = m.Projectile != null ? m.Projectile.HitWith(1).Reaction == HitReaction.Stun : m.Hits.Length > 0;
                    foreach (var h in m.Hits) stun &= h.Reaction == HitReaction.Stun;
                    if (stun) yield return new TestCaseData(name, m.Id);
                }
        }

        struct Result
        {
            public int Startup;
            public int Advantage;
            public bool Contact;
        }

        static Result Measure(string fighter, string id, bool block)
        {
            var sim = SimHarness.With(TestCharacters.ByName(fighter));
            sim.Place(-Units.Cm(30), Units.Cm(30));
            var c = sim.Rules.Config;
            sim.P1.Super = c.SuperBar * c.SuperBars;
            if (id == "CA") sim.P1.Health = c.CriticalArtHealth;
            var move = sim.Data.P1.Moves[sim.MoveIndex(0, id)];
            int dir = move.Command.Posture == Posture.Crouching ? 2 : 5;
            var buttons = move.Command.Buttons;
            if (move.Command.ButtonCount == 1) buttons = LowestBit(buttons);
            else buttons = TwoLowestBits(buttons);

            // Motion inputs end on the press frame.
            string motion = MotionDigits(move.Command.Motion);
            for (int i = 0; i < motion.Length - 1; i++) sim.Step(sim.P1Dir(motion[i] - '0'));
            int pressDir = motion.Length > 0 ? motion[motion.Length - 1] - '0' : dir;

            var height = move.Projectile != null ? move.Projectile.Hit.Height : move.Hits[0].Height;
            int blockDir = height == HitHeight.Low ? 1 : 4;
            int pressTick = sim.State.Frame + 1;
            var r = new Result();
            int attackerFree = -1, victimFree = -1, contactTick = -1, frozen = 0;
            for (int i = 0; i < 300 && (attackerFree < 0 || victimFree < 0); i++)
            {
                var p1 = i == 0 ? sim.P1Dir(pressDir, buttons) : sim.P1Dir(5);
                // The defender holds back only from the contact frame on, so they don't walk out of range.
                bool holdBack = block && sim.State.Frame + 1 - frozen >= pressTick + move.Startup - 1;
                // Super freeze ticks are not part of startup, as in published frame data.
                if (sim.State.SuperFreeze > 0 && contactTick < 0) frozen++;
                sim.Step(p1, sim.P2Dir(holdBack ? blockDir : 5));

                if (contactTick < 0 && (sim.P2.ComboHits > 0 || sim.P2.ActionId.IsBlockstun()))
                    contactTick = sim.State.Frame;
                if (contactTick >= 0 && attackerFree < 0 && !sim.P1.InMove) attackerFree = sim.State.Frame;
                if (contactTick >= 0 && victimFree < 0 && sim.P2.ActionId.IsNeutral()) victimFree = sim.State.Frame;
            }
            r.Contact = contactTick >= 0;
            r.Startup = contactTick - pressTick + 1 - frozen;
            r.Advantage = victimFree - attackerFree;
            return r;
        }

        static InputBits LowestBit(InputBits bits) => (InputBits)((ushort)bits & -(ushort)bits);

        static InputBits TwoLowestBits(InputBits bits)
        {
            var first = LowestBit(bits);
            return first | LowestBit(bits & ~first);
        }

        static string MotionDigits(Motion m)
        {
            switch (m)
            {
                case Motion.QuarterCircleForward: return "236";
                case Motion.QuarterCircleBack: return "214";
                case Motion.DragonPunch: return "623";
                case Motion.DoubleQuarterForward: return "236236";
                case Motion.DoubleQuarterBack: return "214214";
                default: return "";
            }
        }

        [TestCaseSource(nameof(GroundAttacks))]
        public void Startup_MatchesData(string fighter, string id)
        {
            var table = TestCharacters.ByName(fighter);
            var move = table.Moves[table.IndexOf(id)];
            var r = Measure(fighter, id, block: true);
            Assert.IsTrue(r.Contact, $"{id} never touched the defender");
            Assert.AreEqual(move.Startup, r.Startup, $"{id} startup");
        }

        [TestCaseSource(nameof(GroundAttacks))]
        public void OnBlock_MatchesData(string fighter, string id)
        {
            var table = TestCharacters.ByName(fighter);
            var move = table.Moves[table.IndexOf(id)];
            var r = Measure(fighter, id, block: true);
            Assert.IsTrue(r.Contact, $"{id} never touched the defender");
            Assert.AreEqual(move.OnBlock, r.Advantage, $"{id} on block");
        }

        [TestCaseSource(nameof(StunAttacks))]
        public void OnHit_MatchesData(string fighter, string id)
        {
            var table = TestCharacters.ByName(fighter);
            var move = table.Moves[table.IndexOf(id)];
            var r = Measure(fighter, id, block: false);
            Assert.IsTrue(r.Contact, $"{id} never touched the defender");
            Assert.AreEqual(move.OnHit, r.Advantage, $"{id} on hit");
        }

        [Test]
        public void EveryMove_PassesValidation()
        {
            foreach (var name in Fighters)
                foreach (var m in TestCharacters.ByName(name).Moves)
                    CollectionAssert.IsEmpty(FrameData.Validate(m), $"{name} {m.Id}");
        }
    }
}
