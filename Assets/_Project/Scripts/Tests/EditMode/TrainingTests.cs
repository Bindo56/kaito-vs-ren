using System.Collections.Generic;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Training mode tools: the dummy blocks every grounded attack at the right height when set to guard,
    /// and the frame meter reads the same startup and advantage as the authored frame data.
    /// </summary>
    public class TrainingTests
    {
        static readonly string[] Fighters = { "Kaito", "Ren" };

        static IEnumerable<TestCaseData> Normals()
        {
            foreach (var name in Fighters)
                foreach (var m in TestCharacters.ByName(name).Moves)
                    if (m.Kind == MoveKind.Normal && m.Posture != Posture.Airborne && m.Command.Motion == Motion.None
                        && m.Command.ButtonCount == 1 && m.Hits.Length > 0)
                        yield return new TestCaseData(name, m.Id).SetName($"Meter_{name}_{m.Id}");
        }

        struct Run
        {
            public FrameMeter Meter;
            public bool Hit, Blocked;
        }

        static Run Attack(string fighter, string id, DummyGuard guard, DummyStance stance = DummyStance.Stand)
        {
            var table = TestCharacters.ByName(fighter);
            var sim = SimHarness.With(table);
            sim.Place(-Units.Cm(30), Units.Cm(30));
            var move = table.Moves[table.IndexOf(id)];
            var dummy = new TrainingDummy(sim.Data, 1, new DummySettings { Guard = guard, Stance = stance });
            var meter = new FrameMeter();
            int dir = move.Command.Posture == Posture.Crouching ? 2 : 5;
            var run = new Run { Meter = meter };

            // Let a crouching stance settle first.
            for (int i = 0; i < 4; i++) { sim.Step(sim.P1Dir(5), dummy.Tick(sim.State)); meter.Step(sim.State, sim.Events); }

            for (int i = 0; i < 240; i++)
            {
                var p1 = i == 0 ? sim.P1Dir(dir, move.Command.Buttons) : sim.P1Dir(5);
                sim.Step(p1, dummy.Tick(sim.State));
                meter.Step(sim.State, sim.Events);
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    if (sim.Events[e].Type == SimEventType.Hit) run.Hit = true;
                    if (sim.Events[e].Type == SimEventType.Block) run.Blocked = true;
                }
                if (meter.HasAdvantage && !meter.Measuring) break;
            }
            return run;
        }

        [TestCaseSource(nameof(Normals))]
        public void GuardingDummy_BlocksAndMeterMatchesData(string fighter, string id)
        {
            var move = TestCharacters.ByName(fighter).Moves[TestCharacters.ByName(fighter).IndexOf(id)];
            var r = Attack(fighter, id, DummyGuard.All);
            Assert.IsTrue(r.Blocked, $"{id} was not blocked");
            Assert.IsFalse(r.Hit, $"{id} hit a guarding dummy");
            Assert.IsTrue(r.Meter.HasAdvantage, "no advantage measured");
            Assert.IsTrue(r.Meter.OnBlock);
            Assert.AreEqual(move.Startup, r.Meter.Startup, "startup");
            Assert.AreEqual(move.OnBlock, r.Meter.Advantage, "on block");
        }

        [TestCaseSource(nameof(Normals))]
        public void IdleDummy_IsHit(string fighter, string id)
        {
            var move = TestCharacters.ByName(fighter).Moves[TestCharacters.ByName(fighter).IndexOf(id)];
            var r = Attack(fighter, id, DummyGuard.None);
            Assert.IsTrue(r.Hit, $"{id} did not hit");
            Assert.AreEqual(move.Startup, r.Meter.Startup, "startup");
            Assert.Greater(r.Meter.LastDamage, 0);
            bool stun = true;
            foreach (var h in move.Hits) stun &= h.Reaction == HitReaction.Stun;
            if (stun) Assert.AreEqual(move.OnHit, r.Meter.Advantage, "on hit");
        }

        [Test]
        public void AfterFirstHit_BlocksTheSecondAttack()
        {
            var table = TestCharacters.ByName("Kaito");
            var sim = SimHarness.With(table);
            sim.Place(-Units.Cm(30), Units.Cm(30));
            var dummy = new TrainingDummy(sim.Data, 1, new DummySettings { Guard = DummyGuard.AfterFirstHit });
            int hits = 0, blocks = 0;
            for (int attack = 0; attack < 2; attack++)
            {
                for (int i = 0; i < 40; i++)
                {
                    var p1 = i == 0 ? sim.P1Dir(5, InputBits.MP) : sim.P1Dir(5);
                    sim.Step(p1, dummy.Tick(sim.State));
                    for (int e = 0; e < sim.Events.Count; e++)
                    {
                        if (sim.Events[e].Type == SimEventType.Hit) hits++;
                        if (sim.Events[e].Type == SimEventType.Block) blocks++;
                    }
                }
                sim.Place(-Units.Cm(30), Units.Cm(30));
            }
            Assert.AreEqual(1, hits, "first attack should hit");
            Assert.AreEqual(1, blocks, "second attack should be blocked");
        }
    }
}
