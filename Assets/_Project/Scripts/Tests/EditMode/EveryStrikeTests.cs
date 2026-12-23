using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEditor;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The whole move list on the real models, through the strike sweep: point-blank, normal and furthest range, on hit
    /// and on block. Every attack connects, and its limb is drawn touching what it hits.
    /// </summary>
    public class EveryStrikeTests
    {
        /// <summary>Largest gap in cm left between limb and target during the freeze.</summary>
        const float MaxGap = 3f;
        /// <summary>How deep in cm a limb may sink into a body.</summary>
        const float MaxDepth = 18.5f;
        /// <summary>The rising supers fold the head down onto the fist, which measures deeper than it looks.</summary>
        const float MaxDepthRisingSuper = 25f;

        [TestCase("Kaito", "^[25]|^DI$", "")]
        [TestCase("Ren", "^[25]|^DI$", "")]
        [TestCase("Kaito", "^j|^6|^S|^C", "")]
        [TestCase("Ren", "^j|^6|^S|^C", "")]
        [TestCase("Kaito", "^[25][LMH][PK]$", "rush=1")]
        [TestCase("Ren", "^[25][LMH][PK]$", "rush=1")]
        public void EveryAttack_ConnectsAndTouches(string fighter, string moves, string options)
        {
            string dir = $"Temp/EveryStrike_{fighter}";
            StrikeSweep.Run($"out={dir} fighters={fighter} only={moves} {options}");
            var bad = new List<string>();
            int rows = 0;
            foreach (var line in File.ReadAllLines(Path.Combine(dir, "sweep.csv")).Skip(1))
            {
                var c = line.Split(',');
                string name = c[0], move = name.Split('_')[1];
                rows++;
                if (c[2] == "WHIFF") { bad.Add($"{name}: does not connect at {c[1]} cm"); continue; }
                if (c[7] == "") continue; // a projectile hit has no limb to measure
                float deepest = float.Parse(c[7], CultureInfo.InvariantCulture);
                if (deepest < -MaxGap) bad.Add($"{name}: {-deepest} cm short");
                bool rising = move == "SA3" || move == "CA";
                if (name.Contains("_hit") && deepest > (rising ? MaxDepthRisingSuper : MaxDepth)) bad.Add($"{name}: {deepest} cm deep");
            }
            Assert.Greater(rows, 0);
            CollectionAssert.IsEmpty(bad);
        }

        /// <summary>Every 8 cm from point-blank to the furthest range, both sides, hit and block.</summary>
        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void StandingKicks_MeetACrouchingOpponent_AtEveryRange(string fighter)
        {
            string dir = $"Temp/CrouchKicks_{fighter}";
            StrikeSweep.Run($"out={dir} fighters={fighter} only=^5[LMH]K$ crouch=1 sides=2 step=8");
            var bad = new List<string>();
            int rows = 0;
            foreach (var line in File.ReadAllLines(Path.Combine(dir, "sweep.csv")).Skip(1))
            {
                var c = line.Split(',');
                rows++;
                if (c[2] == "WHIFF") { bad.Add($"{c[0]}: does not connect"); continue; }
                float deepest = System.Math.Max(float.Parse(c[6], CultureInfo.InvariantCulture), float.Parse(c[7], CultureInfo.InvariantCulture));
                float held = float.Parse(c[7], CultureInfo.InvariantCulture);
                if (deepest > 15f) bad.Add($"{c[0]}: {deepest} cm deep");
                if (held < -MaxGap) bad.Add($"{c[0]}: {-held} cm short");
            }
            Assert.Greater(rows, 60);
            CollectionAssert.IsEmpty(bad);
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void Throws_HaveAMatchingClipForEachFighter(string fighter)
        {
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
            foreach (var key in new[] { "ThrowHold", "ThrowVictim", "BackThrowHold", "BackThrowVictim" })
                Assert.IsTrue(set.TryGet(key, out var e) && e.clip != null, $"{fighter} {key}");
        }

        [Test]
        public void BackThrow_LeavesTheVictimClearOfTheThrower()
        {
            var h = new SimHarness(null, TestCharacters.ByName("Kaito"), TestCharacters.ByName("Ren"));
            h.Step(8, new InputFrame(InputBits.Left), default);
            h.Place(-Units.Cm(40), Units.Cm(40));
            h.Step(new InputFrame(InputBits.LP | InputBits.LK | InputBits.Left), default);
            Assert.IsTrue(h.StepUntil(x => x.P2.ActionId == ActionId.Thrown, 15));
            Assert.IsTrue(h.StepUntil(x => x.P2.ActionId == ActionId.Knockdown, 60));
            h.Step(20);
            Assert.AreEqual(155, (h.P1.X - h.P2.X) / (double)Units.Cm(1), 1.0, "behind the thrower, past the back foot");
        }
    }
}
