using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// State hashes recorded before the kneeling landing was added. How a landing is drawn must never move them; a
    /// change to frame data or rules does, and then they are recorded again on purpose.
    /// </summary>
    public class GoldenHashTests
    {
        [TestCase("Kaito", "Ren", 7u, 2392818368u)]
        [TestCase("Ren", "Kaito", 8u, 2838700969u)]
        [TestCase("Kaito", "Ren", 9u, 1701480515u)]
        public void RandomFight_KeepsItsHash(string p1, string p2, uint seed, uint expected)
        {
            var h = new SimHarness(null, TestCharacters.ByName(p1), TestCharacters.ByName(p2));
            InputFrame a = default, b = default;
            uint all = 0;
            for (int i = 0; i < 4000; i++)
            {
                if (SimRng.Range(ref seed, 4) == 0) a = InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & 0x3FF));
                if (SimRng.Range(ref seed, 4) == 0) b = InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & 0x3FF));
                h.Step(a, b);
                all = all * 31 + GameState.Hash(ref h.State);
            }
            Assert.AreEqual(expected, all);
        }

        /// <summary>Forward jump, j.MP on the way down, then left alone or straight into 5MP; the defender stands or guards.</summary>
        [TestCase("Kaito", 190, false, false, 946722031u)]
        [TestCase("Kaito", 190, true, false, 595954595u)]
        [TestCase("Kaito", 190, false, true, 3633020469u)]
        [TestCase("Kaito", 120, true, false, 2514488966u)]
        [TestCase("Ren", 190, false, false, 213956811u)]
        [TestCase("Ren", 190, true, false, 2270981861u)]
        [TestCase("Ren", 190, false, true, 744057095u)]
        [TestCase("Ren", 120, true, false, 3711862836u)]
        public void JumpingMediumPunch_KeepsItsHash(string fighter, int cm, bool combo, bool guard, uint expected)
        {
            var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(fighter == "Ren" ? "Kaito" : "Ren"));
            h.Place(-Units.Cm(cm) / 2, Units.Cm(cm) / 2);
            uint all = 0;
            bool landed = false, touched = false;
            for (int i = 0; i < 160; i++)
            {
                var input = i < 6 ? h.P1Dir(9) : i == 27 ? h.P1Dir(5, InputBits.MP) : default;
                if (combo && landed && (i & 1) == 0) input = h.P1Dir(5, InputBits.MP);
                h.Step(input, guard && (h.P1.InMove || h.P2.ActionId.IsBlockstun()) ? h.P2Dir(4) : default);
                landed |= h.P1.ActionId == ActionId.Landing;
                touched |= h.P2.ActionId.IsReaction();
                all = all * 31 + GameState.Hash(ref h.State);
            }
            Assert.IsTrue(landed && touched);
            Assert.AreEqual(expected, all);
        }
    }
}
