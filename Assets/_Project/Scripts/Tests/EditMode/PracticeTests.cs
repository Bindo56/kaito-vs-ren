using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The practice scene's combos all work on a standing dummy from where they start, the drill follows them
    /// to the end, and a combo that is cut short does not count.
    /// </summary>
    public class PracticeTests
    {
        static IEnumerable<TestCaseData> AllCombos(string kind)
        {
            foreach (var name in new[] { "Kaito", "Ren" })
                foreach (var route in PracticeCombos.For(TestCharacters.ByName(name), RulesTable.CreateDefault().Config))
                    yield return new TestCaseData(name, route.Name).SetName($"{kind}_{name}_{route.Name}");
        }

        /// <param name="stopAfter">Lets go of the controls after this many of the combo's steps.</param>
        static ComboDrill Play(string name, string routeName, int stopAfter = int.MaxValue)
        {
            var table = TestCharacters.ByName(name);
            var sim = new SimHarness(null, table, TestCharacters.ByName(name == "Ren" ? "Kaito" : "Ren"));
            var config = sim.Rules.Config;
            var route = PracticeCombos.For(table, config).First(r => r.Name == routeName);
            PracticeCombos.StartPositions(route, config, out int me, out int dummy);
            sim.Place(me, dummy);
            sim.P1.Super = config.SuperBar * config.SuperBars;

            var drill = new ComboDrill();
            drill.Set(route);
            var hands = new InputScript();
            hands.Begin(route.Steps, System.Math.Min(route.Steps.Length, stopAfter), 0);
            uint rng = 1;
            for (int t = 0; t < 600; t++)
            {
                sim.Step(hands.Active ? hands.Next(sim.P1, sim.P2, table, config, ref rng, 0) : InputFrame.Neutral);
                drill.Step(sim.State, sim.Events);
            }
            return drill;
        }

        [TestCaseSource(typeof(PracticeTests), nameof(AllCombos), new object[] { "Practice" })]
        public void Combo_LandsAndCounts(string name, string route)
        {
            var drill = Play(name, route);
            Assert.IsTrue(drill.Landed, $"stopped at step {drill.DroppedAt + 1} of {drill.Items.Count}");
            Assert.AreEqual(1, drill.TimesLanded);
        }

        /// <summary>
        /// "Show me" in the running game reads the controls on every tick, also on those between two frames of slow motion.
        /// </summary>
        [TestCaseSource(typeof(PracticeTests), nameof(AllCombos), new object[] { "Shown" })]
        public void Combo_LandsWhenShown_ThroughSlowMotion(string name, string routeName)
        {
            var rules = RulesTable.CreateDefault();
            var table = TestCharacters.ByName(name);
            var data = new SimData(rules, table, TestCharacters.ByName(name == "Ren" ? "Kaito" : "Ren"));
            var route = PracticeCombos.For(table, rules.Config).First(r => r.Name == routeName);
            PracticeCombos.StartPositions(route, rules.Config, out int me, out int dummy);
            var state = GameState.CreateFighting(rules);
            state.P1.X = me;
            state.P2.X = dummy;
            state.P1.Super = rules.Config.SuperBar * rules.Config.SuperBars;
            var events = new SimEvents();
            var drill = new ComboDrill();
            drill.Set(route);
            var hands = new InputScript();
            uint rng = 1;
            for (int t = 0; t < 1500 && !drill.Landed; t++)
            {
                if (t == 40) hands.Begin(route.Steps, route.Steps.Length, 0);
                var input = hands.Active ? hands.Next(state.P1, state.P2, table, rules.Config, ref rng, 0) : InputFrame.Neutral;
                events.Clear();
                Simulation.Step(ref state, input, InputFrame.Neutral, data, events);
                drill.Step(state, events);
            }
            Assert.IsTrue(drill.Landed, $"stopped at step {drill.DroppedAt + 1} of {drill.Items.Count}");
        }

        [Test]
        public void ComboCutShort_IsDropped()
        {
            var drill = Play("Ren", "Lights > Cyclone L", stopAfter: 4); // two lights and their hits
            Assert.IsFalse(drill.Landed);
            Assert.AreEqual(0, drill.TimesLanded);
            Assert.AreEqual(0, drill.Progress);
            Assert.AreEqual(2, drill.DroppedAt, "the Cyclone Kick never came");
        }

        [Test]
        public void Commands_AreDrawnForTheSideThePlayerIsOn()
        {
            var ren = TestCharacters.Ren;
            var cyclone = ren.Moves[ren.IndexOf("214LK")];
            Assert.AreEqual("↓↙← J", InputText.Command(cyclone, 1, false));
            Assert.AreEqual("↓↘→ J", InputText.Command(cyclone, -1, false));
            Assert.AreEqual("↓ A", InputText.Command(ren.Moves[ren.IndexOf("2LK")], 1, true));
        }
    }
}
