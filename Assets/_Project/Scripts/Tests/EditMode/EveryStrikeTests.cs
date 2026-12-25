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
        // Measured with the body where it is without the shake; that shake alone is 4 cm either way.
        const float MaxGap = 4f;
        /// <summary>The same for a super at the end of its reach on a low guard.</summary>
        const float MaxLowGuardGap = 6f;
        /// <summary>How deep in cm a limb may sink into a body.</summary>
        const float MaxDepth = 18f;
        /// <summary>The same for a special on a crouching body, whose head and hair come down over the big fist.</summary>
        const float MaxCrouchDepth = 18f;
        /// <summary>The rising supers fold the head down onto the fist, which measures deeper than it looks.</summary>
        const float MaxDepthRisingSuper = 18f;
        /// <summary>How deep in cm a limb may be in the six frames after the freeze, while the body folds and the limb draws back.</summary>
        const float MaxAfter = 18f;
        /// <summary>Tightest an elbow may fold behind a guard, in degrees, and furthest from a head or body on the very first frame, in cm.</summary>
        const float MinElbow = 38f, MaxFirstGap = 12f;
        /// <summary>Sharpest an attacker's wrist may bend when the arm is stopped by a body, in degrees.</summary>
        const float MaxWrist = 20f;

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
                bool palms = move.StartsWith("236") && move.EndsWith("P") || move == "SA1"; // open hands
                float wrist = float.Parse(c[14], CultureInfo.InvariantCulture);
                if (!palms && wrist > MaxWrist) bad.Add($"{name}: wrist bent {wrist} degrees");
                float after = float.Parse(c[9], CultureInfo.InvariantCulture), elbow = float.Parse(c[10], CultureInfo.InvariantCulture);
                if (after > MaxAfter) bad.Add($"{name}: {after} cm deep after the freeze");
                if (!move.EndsWith("K") && elbow < MinElbow) bad.Add($"{name}: elbow folded to {elbow} degrees");
                if (name.Contains("_hit") && c[6] != "" && float.Parse(c[6], CultureInfo.InvariantCulture) < -MaxFirstGap) bad.Add($"{name}: {c[6]} cm, away from the body on the first frame");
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

        /// <summary>
        /// Rising Fist and Drive Impact every 12 cm on both sides, the other specials, supers and jump attacks at
        /// point-blank, normal and furthest range: none sinks far into a crouching opponent, on hit or on block.
        /// </summary>
        [TestCase("Kaito", "^623|^DI$", "sides=2 step=12")]
        [TestCase("Ren", "^623|^DI$", "sides=2 step=12")]
        [TestCase("Kaito", "^214|^236|^S|^C|^j", "")]
        [TestCase("Ren", "^214|^236|^S|^C|^j", "")]
        public void Specials_StopAtACrouchingOpponent(string fighter, string moves, string options)
        {
            string dir = $"Temp/CrouchSpecials_{fighter}";
            StrikeSweep.Run($"out={dir} fighters={fighter} only={moves} crouch=1 {options}");
            var bad = new List<string>();
            int measured = 0;
            foreach (var line in File.ReadAllLines(Path.Combine(dir, "sweep.csv")).Skip(1))
            {
                var c = line.Split(',');
                string name = c[0], move = name.Split('_')[1];
                if (c[2] == "WHIFF")
                {
                    if (!move.StartsWith("j.")) bad.Add($"{name}: does not connect"); // high jump punches pass over a crouch
                    continue;
                }
                if (c[7] == "") continue; // a projectile hit has no limb to measure
                measured++;
                float first = c[6] == "" ? float.MinValue : float.Parse(c[6], CultureInfo.InvariantCulture);
                float deepest = System.Math.Max(first, float.Parse(c[7], CultureInfo.InvariantCulture));
                if (deepest > MaxCrouchDepth) bad.Add($"{name}: {deepest} cm deep");
                bool single = move.StartsWith("623") || move == "DI";
                if (single && name.Contains("_hit") && float.Parse(c[8], CultureInfo.InvariantCulture) < -MaxGap) bad.Add($"{name}: {c[8]} cm, short of the body");
            }
            Assert.Greater(measured, 20);
            CollectionAssert.IsEmpty(bad);
        }

        /// <summary>The rising supers at the very end of their reach go in after an opponent who blocks low.</summary>
        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void Supers_ReachALowGuard_AtFullRange(string fighter)
        {
            string dir = $"Temp/LowSupers_{fighter}";
            StrikeSweep.Run($"out={dir} fighters={fighter} only=^SA3$|^CA$ crouch=1");
            var rows = File.ReadAllLines(Path.Combine(dir, "sweep.csv")).Skip(1).Select(l => l.Split(',')).Where(c => c[0].Contains("_block")).ToList();
            Assert.Greater(rows.Count, 0);
            CollectionAssert.IsEmpty(rows.Where(c => c[2] == "WHIFF" || float.Parse(c[7], CultureInfo.InvariantCulture) < -MaxLowGuardGap).Select(c => $"{c[0]}: {c[7]} cm"));
            CollectionAssert.IsEmpty(rows.Where(c => c[6] != "" && float.Parse(c[6], CultureInfo.InvariantCulture) < -MaxFirstGap).Select(c => $"{c[0]}: {c[6]} cm on the first frame"));
        }

        /// <summary>A blocked rising or jumping strike stops at the raised forearms of a standing guard as well.</summary>
        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void HighStrikes_StopAtAStandingGuard(string fighter)
        {
            string dir = $"Temp/HighBlocks_{fighter}";
            StrikeSweep.Run($"out={dir} fighters={fighter} only=^623|^j");
            var bad = new List<string>();
            int measured = 0;
            foreach (var line in File.ReadAllLines(Path.Combine(dir, "sweep.csv")).Skip(1))
            {
                var c = line.Split(',');
                if (!c[0].Contains("_block") || c[7] == "") continue;
                measured++;
                float deepest = float.Parse(c[7], CultureInfo.InvariantCulture);
                if (deepest > 15f) bad.Add($"{c[0]}: {deepest} cm deep");
            }
            Assert.Greater(measured, 20);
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

        /// <summary>
        /// Both throws and the tech, from both sides, at point-blank and at full range, in centimetres: the hands stay on the
        /// victim from the grab to the release, no arm goes through a head or a trunk, the heads stay apart and the
        /// thrower's feet stay on top of the floor.
        /// </summary>
        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void Throws_HoldTheVictimWithoutPassingThrough(string fighter)
        {
            string dir = $"Temp/Throws_{fighter}";
            StrikeSweep.RunThrows(dir, 2, false, fighter);
            var lines = File.ReadAllLines(Path.Combine(dir, "throws.csv"));
            var names = lines[0].Split(',');
            var bad = new List<string>();
            int held = 0;
            foreach (var line in lines.Skip(1))
            {
                var c = line.Split(',');
                float At(string name) => c[System.Array.IndexOf(names, name)] is string v && v != "" ? float.Parse(v, CultureInfo.InvariantCulture) : 0f;
                void Limit(string name, float value, float most) { if (value > most) bad.Add($"{c[0]} frame {c[1]}: {name} {value} cm"); }
                if (At("held") >= 1f && At("frame") >= 3f)
                {
                    held++;
                    Limit("left hand off the body", At("gripL"), 5f);
                    Limit("right hand off the body", At("gripR"), 5f);
                }
                Limit("thrower's arm in the head", At("armHead"), 3f);
                Limit("thrower's arm in the body", At("armBody"), 5f);
                Limit("victim's arm in the head", At("hisHead"), 3f);
                Limit("victim's arm in the body", At("hisBody"), 5f);
                Limit("heads together", At("heads"), 3f);
                Limit("victim's feet in the thrower", At("feet"), 1f);
                Limit("sudden change of speed of " + c[System.Array.IndexOf(names, "jumpAt")], At("jump"), 50f);
                if (c[0].Contains("Tech")) Limit("in one frame of an escape, " + c[System.Array.IndexOf(names, "moveAt")], At("move"), 30f);
                Limit("thrower's feet under the floor", -At("sole"), 1.5f);
            }
            Assert.Greater(held, 100);
            CollectionAssert.IsEmpty(bad);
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
            h.Step(40);
            Assert.AreEqual(175, (h.P1.X - h.P2.X) / (double)Units.Cm(1), 1.0, "behind the thrower, the head past the back foot");
        }
    }
}
