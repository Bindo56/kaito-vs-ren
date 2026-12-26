using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Slow motion makes a fight frame last longer and changes nothing else.</summary>
    public class SlowMotionTests
    {
        static readonly string[] Fighters = { "Kaito", "Ren" };

        static RulesTable Slow(bool on)
        {
            var c = RulesConfig.Default;
            if (!on)
                c.SlowHeavyFrames = c.SlowSpecialFrames = c.SlowSpecialFarFrames = c.SlowDriveImpactFrames = c.SlowSuperFirstFrames =
                    c.SlowSuperLastFrames = c.SlowCriticalLastFrames = c.SlowRoundEndFrames = 0;
            return new RulesTable(c);
        }

        static SimHarness Fight(string fighter, bool slow, int cm)
        {
            var h = new SimHarness(Slow(slow), TestCharacters.ByName(fighter), TestCharacters.ByName(fighter == "Ren" ? "Kaito" : "Ren"));
            h.Place(-Units.Cm(cm) / 2, Units.Cm(cm) / 2);
            h.P1.Super = 30_000;
            return h;
        }

        static IEnumerable<TestCaseData> Moves()
        {
            foreach (string who in Fighters)
                foreach (var m in TestCharacters.ByName(who).Moves)
                    if ((m.Kind == MoveKind.Special || m.Kind == MoveKind.Super) && m.Command.Motion != Motion.None)
                        yield return new TestCaseData(who, m.Id).SetName($"{who}_{m.Id}");
        }

        static void Start(SimHarness h, string id, int ticks, System.Action<int> each)
        {
            var m = h.Data.P1.Moves[h.MoveIndex(0, id)];
            if (m.Command.CriticalArt) h.P1.Health = h.Rules.Config.CriticalArtHealth;
            string digits = ConceptHaus.Fighting.AI.InputScript.MotionDigits(m.Command.Motion);
            for (int i = 0; i < ticks; i++)
            {
                var pad = i < digits.Length ? h.P1Dir(digits[i] - '0', i == digits.Length - 1 ? ConceptHaus.Fighting.AI.InputScript.ButtonsOf(m.Command) : InputBits.None) : default;
                h.Step(pad);
                each(i);
            }
        }

        static string Look(in FighterState f) =>
            $"{f.X} {f.Y} {f.VelX} {f.VelY} {f.Action} {f.ActionFrame} {f.Stun} {f.Hitstop} {f.Health} {f.Drive} {f.Super} {f.ComboHits} {f.ComboDamage} {f.Pushback} {f.Juggle}";

        [TestCaseSource(nameof(Moves))]
        public void EveryFightFrame_IsTheSameAsAtFullSpeed(string fighter, string id)
        {
            var plain = new List<string>();
            foreach (bool slow in new[] { false, true })
            {
                var h = Fight(fighter, slow, 90);
                int hits = 0;
                Start(h, id, 260, i =>
                {
                    hits = System.Math.Max(hits, h.P2.ComboHits);
                    string now = $"{Look(h.P1)} | {Look(h.P2)} | {h.State.Round.Timer} {ProjectileSet.At(ref h.State.Projectiles, 0).X}";
                    if (!slow) plain.Add(now);
                    else Assert.AreEqual(plain[i], now, $"fight frame {i}");
                });
                Assert.Greater(hits, 0);
                if (slow) Assert.Greater(h.State.Frame, 260 + 5, "ticks");
                else Assert.AreEqual(260, h.State.Frame);
            }
        }

        /// <summary>The picture moves on evenly: by the speed on every tick, never back and never further than one frame.</summary>
        [Test]
        public void ThePictureNeverJumps()
        {
            var h = Fight("Kaito", true, 90);
            var m = h.Data.P1.Moves[h.MoveIndex(0, "623HP")];
            string digits = "623";
            float before = 0f;
            int frame = 0, slowed = 0;
            for (int i = 0; i < 200; i++)
            {
                var pad = i < 3 ? h.P1Dir(digits[i] - '0', i == 2 ? InputBits.HP : InputBits.None) : default;
                Simulation.Step(ref h.State, pad, default, h.Data, h.Events);
                if (!h.State.Slow.Held) frame++;
                float at = frame - 1 + h.State.Slow.Between, moved = at - before;
                if (h.State.Slow.Active)
                {
                    slowed++;
                    Assert.That(moved, Is.InRange(0f, 1.001f), $"tick {i}");
                }
                Assert.That(moved, Is.InRange(0f, 1.999f), $"tick {i}");
                before = at;
            }
            Assert.AreEqual(h.Rules.Config.SlowSpecialFrames + h.Rules.Config.PauseSpecialHeavy, slowed, 1);
            Assert.AreEqual(SlowKind.None, h.State.Slow.Kind);
            Assert.AreEqual(m.Id, "623HP");
        }

        [Test]
        public void APressBetweenTwoFrames_StillComesOut()
        {
            var h = Fight("Kaito", true, 90);
            for (int i = 0; i < 3; i++) h.Step(h.P1Dir("214"[i] - '0', i == 2 ? InputBits.LK : InputBits.None));
            Assert.IsTrue(h.StepUntil(s => s.State.Slow.Active && s.P1.Hitstop == 0 && s.P2.Hitstop == 0, 60));
            int presses = 0;
            for (int i = 0; i < 40 && presses == 0; i++)
            {
                h.Events.Clear();
                var saved = h.State;
                Simulation.Step(ref h.State, h.P1Dir(5, InputBits.LP), default, h.Data, h.Events);
                if (!h.State.Slow.Held) { h.State = saved; Simulation.Step(ref h.State, default, default, h.Data, h.Events); continue; }
                presses++;
                Assert.AreEqual(Command.Move, h.P1.Buffered);
                byte age = h.P1.BufferAge;
                while (h.State.Slow.Held) Simulation.Step(ref h.State, default, default, h.Data, h.Events);
                Assert.LessOrEqual(h.P1.BufferAge, age + 1);
            }
            Assert.AreEqual(1, presses);
        }

        [Test]
        public void NothingSlowsDown_OnABlockAWhiffOrALighterNormal([Values("623HP", "214MK", "5HP", "5MP", "5LP")] string id, [Values(false, true)] bool whiff)
        {
            var h = Fight("Kaito", true, whiff ? 400 : 90);
            var m = h.Data.P1.Moves[h.MoveIndex(0, id)];
            bool guard = id != "5MP" && id != "5LP";
            string digits = ConceptHaus.Fighting.AI.InputScript.MotionDigits(m.Command.Motion);
            if (digits == "") digits = "5";
            bool touched = false;
            for (int i = 0; i < 120; i++)
            {
                h.Step(i < digits.Length ? h.P1Dir(digits[i] - '0', i == digits.Length - 1 ? ConceptHaus.Fighting.AI.InputScript.ButtonsOf(m.Command) : InputBits.None) : default, guard ? h.P2Dir(4) : default);
                touched |= h.P2.ActionId.IsReaction();
                Assert.AreEqual(SlowKind.None, h.State.Slow.Kind);
            }
            Assert.AreEqual(!whiff, touched);
        }

        [Test]
        public void AHeavy_SlowsOnlyWhenItBeginsTheCombo()
        {
            var h = Fight("Kaito", true, 90);
            h.Step(h.P1Dir(5, InputBits.HP));
            Assert.IsTrue(h.StepUntil(s => s.P2.ComboHits > 0, 40));
            Assert.AreEqual(SlowKind.Heavy, h.State.Slow.Kind);

            h = Fight("Kaito", true, 90);
            h.P2.Start(ActionId.Hitstun);
            h.P2.Stun = 60;
            h.P2.ComboHits = 2;
            h.Step(h.P1Dir(5, InputBits.HP));
            Assert.IsTrue(h.StepUntil(s => s.P2.ComboHits > 2, 40));
            Assert.AreEqual(SlowKind.None, h.State.Slow.Kind);
        }

        [Test]
        public void ASuper_SlowsForItsFirstAndItsLastHit([Values("Kaito", "Ren")] string fighter, [Values("SA3", "CA")] string id)
        {
            var h = Fight(fighter, true, 90);
            var seen = new List<SlowKind>();
            Start(h, id, 260, i =>
            {
                var k = h.State.Slow.Kind;
                if (k != SlowKind.None && (seen.Count == 0 || seen[seen.Count - 1] != k)) seen.Add(k);
            });
            CollectionAssert.AreEqual(new[] { SlowKind.SuperFirst, id == "CA" ? SlowKind.CriticalLast : SlowKind.SuperLast }, seen);
        }

        [Test]
        public void TheLastBlowOfARound_SlowsOnce([Values("623HP", "SA3")] string id)
        {
            var h = Fight("Kaito", true, 90);
            h.P2.Health = 1;
            int begun = 0, longest = 0;
            short before = 0;
            Start(h, id, 200, i =>
            {
                var s = h.State.Slow;
                if (s.Kind == SlowKind.RoundEnd && (begun == 0 || s.Since < before)) begun++;
                before = s.Since;
                longest = System.Math.Max(longest, s.Since);
            });
            Assert.AreEqual(1, begun);
            Assert.That(longest, Is.InRange(h.Rules.Config.SlowRoundEndFrames, h.Rules.Config.SlowRoundEndFrames + h.Rules.Config.PauseRoundEnd + 2));
        }

        /// <summary>Random fights full of specials: replaying any eight ticks gives the same state, in slow motion as well.</summary>
        [Test]
        public void Rollback_ThroughSlowMotion_NeverDiffers([Values(3u, 11u, 29u)] uint seed)
        {
            var c = RulesConfig.Default;
            c.SuperGainOnHitPercent = c.SuperGainOnBlockPercent = c.SuperGainWhenHitPercent = 1500; // supers all the time
            var rules = new RulesTable(c);
            var tester = new SyncTester(GameState.CreateFighting(rules), new SimData(rules, TestCharacters.Kaito, TestCharacters.Ren), 8);
            tester.State.P1.X = -Units.Cm(50);
            tester.State.P2.X = Units.Cm(50);
            string[] motions = { "623", "236", "214", "236236" };
            var buttons = new[] { InputBits.HP, InputBits.HK, InputBits.LP, InputBits.LK };
            string m1 = "", m2 = "";
            int slowed = 0, i1 = 0, i2 = 0;
            for (int i = 0; i < 6000; i++)
            {
                InputFrame One(ref string m, ref int at, int facing, ref uint r)
                {
                    if (at >= m.Length + 3) { m = motions[SimRng.Range(ref r, 4)]; at = 0; }
                    int k = at++;
                    return k < m.Length ? InputFrame.FromNumpad(m[k] - '0', facing, k == m.Length - 1 ? buttons[SimRng.Range(ref r, 4)] : InputBits.None) : InputFrame.FromNumpad(6, facing);
                }
                tester.Advance(One(ref m1, ref i1, tester.State.P1.Facing, ref seed), One(ref m2, ref i2, tester.State.P2.Facing, ref seed));
                if (tester.State.Slow.Held) slowed++;
            }
            Assert.AreEqual(0, tester.Mismatches);
            Assert.Greater(slowed, 100);
        }
    }
}
