using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Getting up from the knee after a jumping punch, or after being hit out of the air: a held direction alone waits for
    /// it, and nothing that is pressed or blocked comes out a frame later than it would without the wait.
    /// </summary>
    public class KneelTimingTests
    {
        static readonly string[] Fighters = { "Kaito", "Ren" };
        static readonly InputBits[] Punches = { InputBits.LP, InputBits.MP, InputBits.HP };

        static string Other(string fighter) => fighter == "Ren" ? "Kaito" : "Ren";

        static RulesTable Rules(bool wait)
        {
            var c = RulesConfig.Default;
            if (!wait) c.KneelLandingFrames = c.LandingFrames;
            return new RulesTable(c);
        }

        /// <summary>P1 jumps forward and presses the button on the way down. Stops on the first grounded frame.</summary>
        static SimHarness JumpIn(string fighter, InputBits button, int distanceCm, bool guard = false, bool fromRight = false, bool wait = true)
            => JumpIn(fighter, button, distanceCm, guard, fromRight, wait, out _);

        /// <summary>Also tells what the strike did to the opponent.</summary>
        static SimHarness JumpIn(string fighter, InputBits button, int distanceCm, bool guard, bool fromRight, bool wait, out string outcome)
        {
            outcome = "whiff";
            var h = new SimHarness(Rules(wait), TestCharacters.ByName(fighter), TestCharacters.ByName(Other(fighter)));
            int half = Units.Cm(distanceCm) / 2 * (fromRight ? -1 : 1);
            h.Place(-half, half);
            for (int i = 0; i < 80 && h.P1.ActionId != ActionId.Landing; i++)
            {
                h.Step(i < 6 ? h.P1Dir(9) : i == 27 ? h.P1Dir(5, button) : default, guard && h.P1.InMove ? h.P2Dir(4) : default);
                if (h.P2.ActionId.IsBlockstun()) outcome = "block";
                else if (h.P2.ActionId.IsReaction()) outcome = "hit";
            }
            Assert.AreEqual(ActionId.Landing, h.P1.ActionId);
            Assert.AreEqual(1, h.P1.LandAge);
            return h;
        }

        /// <summary>P1 jumps into a standing heavy punch and comes down on the feet.</summary>
        static SimHarness HitOutOfTheAir(string fighter, bool wait = true)
        {
            SimHarness h = null;
            bool struck = false;
            for (int at = 8; at < 40 && !struck; at++)
            {
                h = new SimHarness(Rules(wait), TestCharacters.ByName(fighter), TestCharacters.ByName(Other(fighter)));
                h.Place(-Units.Cm(75), Units.Cm(75));
                for (int i = 0; i < 160 && !(i > 10 && h.P1.ActionId == ActionId.Landing); i++)
                {
                    h.Step(i < 6 ? h.P1Dir(9) : default, i == at ? h.P2Dir(5, InputBits.HP) : default);
                    struck |= h.P1.ActionId == ActionId.AirHit;
                }
            }
            Assert.IsTrue(struck);
            Assert.AreEqual(ActionId.Landing, h.P1.ActionId);
            Assert.AreEqual(FighterState.Recovered, h.P1.AirMove);
            return h;
        }

        /// <summary>Frames after touchdown, 1 on the first, on which P1 is in this action for the first time.</summary>
        static int FirstFrame(SimHarness h, int dir, ActionId action)
        {
            for (int frame = 2; frame < 70; frame++)
            {
                h.Step(h.P1Dir(dir));
                if (h.P1.ActionId == action) return frame;
            }
            return -1;
        }

        // ------------------------------------------------------------------ the wait

        [Test]
        public void AfterAJumpingPunch_AHeldDirectionWalksOnceUp([ValueSource(nameof(Fighters))] string fighter,
            [ValueSource(nameof(Punches))] InputBits punch, [Values("hit", "block", "whiff")] string outcome, [Values(false, true)] bool fromRight,
            [Values(4, 6)] int dir)
        {
            var h = JumpIn(fighter, punch, outcome == "whiff" ? 400 : 190, outcome == "block", fromRight, true, out string happened);
            Assert.AreEqual(outcome, happened);
            int x = h.P1.X;
            var walk = dir == 6 ? ActionId.WalkForward : ActionId.WalkBack;
            for (int frame = 2; frame <= h.Rules.Config.KneelLandingFrames; frame++)
            {
                h.Step(h.P1Dir(dir));
                Assert.AreEqual(frame <= h.Rules.Config.LandingFrames ? ActionId.Landing : ActionId.Stand, h.P1.ActionId, $"frame {frame}");
                if (outcome == "whiff") Assert.AreEqual(x, h.P1.X, "stays where it came down");
            }
            h.Step(h.P1Dir(dir));
            Assert.AreEqual(walk, h.P1.ActionId, "up, and walks");
        }

        [Test]
        public void KicksAndPlainJumps_WalkStraightAway([ValueSource(nameof(Fighters))] string fighter,
            [Values(InputBits.None, InputBits.LK, InputBits.MK, InputBits.HK)] InputBits button, [Values(4, 6)] int dir)
        {
            var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(Other(fighter)));
            h.Place(-Units.Cm(200), Units.Cm(200));
            for (int i = 0; i < 80 && h.P1.ActionId != ActionId.Landing; i++) h.Step(i < 6 ? h.P1Dir(9) : i == 27 ? h.P1Dir(5, button) : default);
            Assert.AreEqual(h.Rules.Config.LandingFrames + 1, FirstFrame(h, dir, dir == 6 ? ActionId.WalkForward : ActionId.WalkBack));
        }

        [Test]
        public void HitOutOfTheAir_AHeldDirectionWalksOnceUp([ValueSource(nameof(Fighters))] string fighter, [Values(4, 6)] int dir)
        {
            var h = HitOutOfTheAir(fighter);
            Assert.AreEqual(h.Rules.Config.KneelLandingFrames + 1, FirstFrame(h, dir, dir == 6 ? ActionId.WalkForward : ActionId.WalkBack));
        }

        [Test]
        public void Crouching_DoesNotWait([ValueSource(nameof(Fighters))] string fighter, [ValueSource(nameof(Punches))] InputBits punch, [Values(1, 2, 3)] int dir)
        {
            var h = JumpIn(fighter, punch, 400);
            Assert.AreEqual(h.Rules.Config.LandingFrames + 1, FirstFrame(h, dir, ActionId.Crouch));
        }

        [Test]
        public void OnceItWalked_OrCrouchedForLong_TheLandingIsForgotten([ValueSource(nameof(Fighters))] string fighter)
        {
            var h = JumpIn(fighter, InputBits.HP, 400);
            h.Step(h.Rules.Config.KneelLandingFrames, h.P1Dir(6));
            Assert.AreEqual(ActionId.WalkForward, h.P1.ActionId);
            Assert.AreEqual(0, h.P1.AirMove);
            Assert.AreEqual(0, h.P1.LandAge);

            h = JumpIn(fighter, InputBits.HP, 400);
            h.Step(FighterLogic.KneelFrames + 1, h.P1Dir(2));
            h.Step(h.P1Dir(6));
            Assert.AreEqual(ActionId.WalkForward, h.P1.ActionId, "up from a full crouch it walks like any other");
        }

        // ------------------------------------------------------------------ nothing else waits

        static readonly (string Name, int[] Dirs, InputBits Buttons)[] Presses =
        {
            ("5LP", new[] { 5 }, InputBits.LP), ("5HP", new[] { 5 }, InputBits.HP), ("5MK", new[] { 5 }, InputBits.MK), ("5HK", new[] { 5 }, InputBits.HK),
            ("2MK", new[] { 2 }, InputBits.MK), ("2HK", new[] { 2 }, InputBits.HK), ("6HP", new[] { 6 }, InputBits.HP),
            ("236P", new[] { 2, 3, 6 }, InputBits.MP), ("236K", new[] { 2, 3, 6 }, InputBits.MK), ("623P", new[] { 6, 2, 3 }, InputBits.HP), ("214K", new[] { 2, 1, 4 }, InputBits.HK),
            ("super", new[] { 2, 3, 6, 2, 3, 6 }, InputBits.HP),
            ("throw", new[] { 5 }, InputBits.LP | InputBits.LK), ("back throw", new[] { 4 }, InputBits.LP | InputBits.LK),
            ("parry", new[] { 5 }, InputBits.MP | InputBits.MK), ("impact", new[] { 5 }, InputBits.HP | InputBits.HK),
            ("jump", new[] { 8 }, InputBits.None), ("jump forward", new[] { 9 }, InputBits.None), ("jump back", new[] { 7 }, InputBits.None),
            ("dash", new[] { 5, 6, 5, 6 }, InputBits.None), ("back dash", new[] { 5, 4, 5, 4 }, InputBits.None),
        };

        /// <summary>Frame and action of the first thing P1 does that is not standing, walking, crouching or landing.</summary>
        static (int Frame, int Action) FirstDeed(SimHarness h, int held, int from, int[] dirs, InputBits buttons)
        {
            for (int frame = 2; frame < from + 30; frame++)
            {
                int k = frame - from;
                h.Step(k >= 0 && k < dirs.Length ? h.P1Dir(dirs[k], k == dirs.Length - 1 ? buttons : InputBits.None) : h.P1Dir(held));
                var id = h.P1.ActionId;
                if (id != ActionId.Landing && id != ActionId.Stand && id != ActionId.WalkForward && id != ActionId.WalkBack && id != ActionId.Crouch)
                    return (frame, h.P1.Action);
            }
            return (-1, 0);
        }

        [Test]
        public void EverythingPressed_ComesOutAsEarlyAsWithoutTheWait([ValueSource(nameof(Fighters))] string fighter,
            [ValueSource(nameof(Punches))] InputBits punch, [Values(5, 6, 4, 2)] int held)
        {
            var with = JumpIn(fighter, punch, 400);
            var without = JumpIn(fighter, punch, 400, wait: false);
            CompareAll(with, without, held);
        }

        [Test]
        public void HitOutOfTheAir_EverythingPressed_ComesOutAsEarly([ValueSource(nameof(Fighters))] string fighter, [Values(5, 6, 4, 2)] int held) =>
            CompareAll(HitOutOfTheAir(fighter), HitOutOfTheAir(fighter, false), held);

        static void CompareAll(SimHarness with, SimHarness without, int held)
        {
            var a = with.State;
            var b = without.State;
            foreach (var press in Presses)
            for (int from = 2; from <= 28; from++)
            {
                with.State = a;
                without.State = b;
                with.P1.Super = without.P1.Super = with.Rules.Config.SuperBar * 3;
                var expected = FirstDeed(without, held, from, press.Dirs, press.Buttons);
                if (from > with.Rules.Config.LandingFrames) Assert.Greater(expected.Frame, 0, $"{press.Name} at {from} comes out at all");
                Assert.AreEqual(expected, FirstDeed(with, held, from, press.Dirs, press.Buttons), $"{press.Name} pressed on frame {from} with {held} held");
            }
        }

        /// <summary>The opponent strikes so that the blow arrives on every frame of the rise; held back or down-back it is blocked all the same.</summary>
        [Test]
        public void Blocking_StandingAndLow_IsAsEarlyAsWithoutTheWait([ValueSource(nameof(Fighters))] string fighter,
            [ValueSource(nameof(Punches))] InputBits punch, [Values(4, 1)] int held, [Values(5, 2)] int attackDir)
        {
            var arrivals = new HashSet<int>();
            for (int at = 0; at <= 30; at++)
            {
                (int Frame, int Action) Meet(bool wait)
                {
                    var h = JumpIn(fighter, punch, 400, wait: wait);
                    h.P1.X = -h.P1.Facing * (h.Rules.Config.StageHalfWidth - h.Rules.Config.StandPushHalfWidth); // back to the wall: walking takes nobody out of reach
                    h.P2.X = h.P1.X + h.P1.Facing * Units.Cm(75);
                    h.P2.Facing = (sbyte)-h.P1.Facing;
                    for (int frame = 2; frame < 60; frame++)
                    {
                        h.Step(h.P1Dir(held), frame == at + 2 ? h.P2Dir(attackDir, InputBits.MK) : default);
                        if (h.P1.ActionId.IsReaction() || h.P1.ActionId.IsBlockstun()) return (frame, h.P1.Action);
                    }
                    return (-1, 0);
                }
                var without = Meet(false);
                var with = Meet(true);
                Assert.Greater(with.Frame, 0, "the blow arrives");
                bool blocks = ((ActionId)without.Action).IsBlockstun();
                Assert.AreEqual(blocks, ((ActionId)with.Action).IsBlockstun(), $"blow on frame {without.Frame}: blocked as before");
                bool canBlock = with.Frame > RulesConfig.Default.LandingFrames && (held == 1 || attackDir == 5);
                if (canBlock) Assert.IsTrue(((ActionId)with.Action).IsBlockstun(), $"blow on frame {with.Frame} is blocked");
                arrivals.Add(with.Frame);
            }
            for (int frame = 14; frame <= 28; frame++) Assert.IsTrue(arrivals.Contains(frame), $"a blow on frame {frame} was tried");
        }

        // ------------------------------------------------------------------ rules and rollback

        [Test]
        public void TheWait_IsPartOfTheRulesChecksum_AndHasLimits()
        {
            Assert.AreNotEqual(Rules(true).Checksum, Rules(false).Checksum);
            var c = RulesConfig.Default;
            c.KneelLandingFrames = 61;
            Assert.Throws<ArgumentException>(() => new RulesTable(c));
            c.KneelLandingFrames = -1;
            Assert.Throws<ArgumentException>(() => new RulesTable(c));
        }

        [Test]
        public void WhatTheWaitGoesBy_IsInTheHash()
        {
            var h = JumpIn("Kaito", InputBits.HP, 400);
            uint before = GameState.Hash(ref h.State);
            var other = h.State;
            other.P1.AirMove = 0;
            Assert.AreNotEqual(before, GameState.Hash(ref other));
            other = h.State;
            other.P1.LandAge++;
            Assert.AreNotEqual(before, GameState.Hash(ref other));
        }

        [Test]
        public void SteppedAgainFromAnyFrame_ItEndsTheSame([ValueSource(nameof(Fighters))] string fighter, [ValueSource(nameof(Punches))] InputBits punch)
        {
            var h = JumpIn(fighter, punch, 190);
            var states = new List<GameState> { h.State };
            for (int i = 0; i < 40; i++) { h.Step(h.P1Dir(6)); states.Add(h.State); }
            uint end = GameState.Hash(ref h.State);
            for (int from = 0; from < 40; from += 3)
            {
                h.State = states[from];
                for (int i = from; i < 40; i++) h.Step(h.P1Dir(6));
                Assert.AreEqual(end, GameState.Hash(ref h.State), $"from frame {from}");
            }
        }
    }
}
