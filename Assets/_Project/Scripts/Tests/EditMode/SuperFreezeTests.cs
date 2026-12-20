using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Starting a super stops the fight for its flash; nothing moves, but inputs are still recorded.</summary>
    public class SuperFreezeTests
    {
        [Test]
        public void Super_FreezesBothFightersForItsFlash()
        {
            var sim = SimHarness.With(TestCharacters.ByName("Kaito"));
            sim.Place(-Units.Cm(150), Units.Cm(150));
            var c = sim.Rules.Config;
            sim.P1.Super = c.SuperBar * c.SuperBars;

            foreach (var d in "23") sim.Step(sim.P1Dir(d - '0'));
            sim.Step(sim.P1Dir(6));
            foreach (var d in "23") sim.Step(sim.P1Dir(d - '0'));
            sim.Step(sim.P1Dir(6, InputBits.LP), sim.P2Dir(6));

            Assert.AreEqual(c.SuperFreezeFrames, sim.State.SuperFreeze, "no freeze after the super started");
            Assert.IsTrue(sim.P1.InMove);
            var p1 = sim.P1;
            int p2X = sim.P2.X;

            for (int i = 0; i < c.SuperFreezeFrames; i++) sim.Step(sim.P1Dir(5), sim.P2Dir(6));
            Assert.AreEqual(0, sim.State.SuperFreeze);
            Assert.AreEqual(p1.ActionFrame, sim.P1.ActionFrame, "the super advanced during its freeze");
            Assert.AreEqual(p2X, sim.P2.X, "the opponent moved during the freeze");

            sim.Step(sim.P1Dir(5), sim.P2Dir(6));
            Assert.AreEqual(p1.ActionFrame + 1, sim.P1.ActionFrame, "the super did not resume");
        }
    }
}
