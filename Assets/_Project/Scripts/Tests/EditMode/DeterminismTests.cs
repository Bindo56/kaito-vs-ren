using ConceptHaus.Fighting.Sim;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ConceptHaus.Fighting.Tests
{
    public class DeterminismTests
    {
        const ushort AllInputBits = 0x3FF; // directions and the six attack buttons

        static InputFrame RandomInput(ref uint seed)
        {
            return InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & AllInputBits));
        }

        [Test]
        public void SyncTest_10000RandomFrames_8FrameRollback_NoMismatch()
        {
            var rules = RulesTable.CreateDefault();
            var tester = new SyncTester(GameState.Create(rules), new SimData(rules, TestCharacters.Kaito, TestCharacters.Kaito), depth: 8);
            uint seed = 0xC0FFEE;
            InputFrame p1 = default, p2 = default;

            for (int i = 0; i < 10_000; i++)
            {
                // Change each player's input every 1-8 frames.
                if (SimRng.Range(ref seed, 4) == 0) p1 = RandomInput(ref seed);
                if (SimRng.Range(ref seed, 4) == 0) p2 = RandomInput(ref seed);
                tester.Advance(p1, p2);
            }

            Assert.AreEqual(0, tester.Mismatches, $"first mismatch at frame {tester.FirstMismatchFrame}");
            Assert.AreEqual(10_000, tester.State.Frame);
        }

        [Test]
        public void Replay_SameInputs_GiveSameFinalHash()
        {
            Assert.AreEqual(RunReplay(42), RunReplay(42));
            Assert.AreNotEqual(RunReplay(42), RunReplay(43), "different inputs should diverge");
        }

        static uint RunReplay(uint inputSeed)
        {
            var rules = RulesTable.CreateDefault();
            var data = new SimData(rules, TestCharacters.Kaito, TestCharacters.Kaito);
            var state = GameState.Create(rules);
            var events = new SimEvents();
            uint seed = inputSeed;
            for (int i = 0; i < 3_000; i++)
            {
                var p1 = RandomInput(ref seed);
                var p2 = RandomInput(ref seed);
                events.Clear();
                Simulation.Step(ref state, p1, p2, data, events);
            }
            return GameState.Hash(ref state);
        }

        [Test]
        public void SavedStateCopy_ResimulatesIdentically()
        {
            var sim = new SimHarness();
            sim.Step(20, InputFrame.FromNumpad(6, 1));
            var saved = sim.State;
            sim.Step(30, InputFrame.FromNumpad(9, 1), InputFrame.FromNumpad(3, -1));
            uint expected = GameState.Hash(ref sim.State);

            sim.State = saved;
            sim.Step(30, InputFrame.FromNumpad(9, 1), InputFrame.FromNumpad(3, -1));
            Assert.AreEqual(expected, GameState.Hash(ref sim.State));
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            var rules = RulesTable.CreateDefault();
            var data = new SimData(rules, TestCharacters.Kaito, TestCharacters.Kaito);
            var state = GameState.Create(rules);
            var events = new SimEvents();
            var walk = InputFrame.FromNumpad(6, 1);
            var jump = InputFrame.FromNumpad(9, -1);
            Simulation.Step(ref state, walk, jump, data, events); // warm up

            Assert.That(() =>
            {
                for (int i = 0; i < 1_000; i++)
                {
                    events.Clear();
                    Simulation.Step(ref state, (i & 16) == 0 ? walk : jump, jump, data, events);
                }
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void GameState_FitsTheSaveBudget()
        {
            Assert.LessOrEqual(GameState.SizeInBytes, 4096);
        }
    }
}
