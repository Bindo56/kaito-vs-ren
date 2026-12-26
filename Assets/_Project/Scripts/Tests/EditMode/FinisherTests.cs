using System.Linq;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The time for a finisher after the K.O. that decides the match, and the commands.</summary>
    public class FinisherTests
    {
        SimHarness _h;
        RulesConfig C => _h.Rules.Config;
        ref RoundState Round => ref _h.State.Round;

        void Start(string p1 = "Kaito", string p2 = "Ren", int p1Wins = 1, int p2Wins = 0)
        {
            _h = new SimHarness(null, TestCharacters.ByName(p1), TestCharacters.ByName(p2));
            _h.Place(-Units.Cm(60), Units.Cm(60));
            Round.P1Wins = (byte)p1Wins;
            Round.P2Wins = (byte)p2Wins;
        }

        /// <summary>One fighter is knocked out, and the round plays out.</summary>
        void Beat(int loser = 1)
        {
            GameState.Fighter(ref _h.State, loser).Health = 0;
            _h.Step(1 + C.RoundEndFrames);
        }

        [TestCase(0, 0, false)]
        [TestCase(0, 1, false)]
        [TestCase(1, 0, true)]
        [TestCase(1, 1, true)]
        public void OnlyTheRoundThatDecidesTheMatchHasOne(int p1Wins, int p2Wins, bool finish)
        {
            Start(p1Wins: p1Wins, p2Wins: p2Wins);
            Beat();
            Assert.AreEqual(finish ? RoundPhase.Finish : RoundPhase.Ready, Round.Phase);
            Assert.AreEqual(finish, _h.P2.ActionId == ActionId.Dazed);
        }

        [Test]
        public void TheOneWhoIsBehindWinsOnlyTheRound()
        {
            Start(p1Wins: 1, p2Wins: 0);
            Beat(loser: 0);
            Assert.AreEqual(RoundPhase.Ready, Round.Phase);
        }

        [Test]
        public void DoubleKnockOutAndTimeOver_HaveNone()
        {
            Start(p1Wins: 1, p2Wins: 1);
            _h.P1.Health = 0;
            Beat();
            Assert.AreEqual(RoundPhase.MatchOver, Round.Phase);

            Start(p1Wins: 1);
            Round.Timer = 1;
            _h.P2.Health--;
            _h.Step(1 + C.RoundEndFrames);
            Assert.AreEqual(RoundPhase.MatchOver, Round.Phase);
        }

        [Test]
        public void WithoutTheCommand_TheLoserFallsAndItIsAnOrdinaryWin()
        {
            Start();
            Beat();
            _h.StepUntil(h => h.State.Round.Phase == RoundPhase.MatchOver, C.FinishWindowFrames);
            Assert.AreEqual(RoundPhase.MatchOver, Round.Phase);
            Assert.AreEqual(1, Round.MatchWinner);
            Assert.AreEqual(2, Round.P1Wins);
            Assert.AreEqual(FinisherId.None, Round.Finisher);
            _h.Step(60);
            Assert.AreEqual(ActionId.KO, _h.P2.ActionId);
            Assert.AreEqual(HitZone.Slumped, _h.P2.HitZone, "off the knee, on the face");
            Assert.IsFalse(_h.P2.Airborne);
        }

        [Test]
        public void TheTimeForTheCommandBegins_WhenTheLoserIsOnTheKnee()
        {
            Start();
            Beat();
            Assert.AreEqual(RoundPhase.Finish, Round.Phase);
            Assert.Greater(_h.P2.ActionFrame, RoundLogic.KneelFrames);
            Assert.AreEqual(FighterAnimationSet.Keys.Dazed, FighterAnimator.KeyFor(_h.P2, _h.Data.P2));
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void TheBeatenOneFightsForAir_AndTheBreathIsInTheSet(string fighter)
        {
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
            Assert.IsNotNull(set.heaving, "the deep breath");
            Assert.AreEqual(BreathingClip.HeaveFrames / 60f, set.heaving.length, 1e-3f);
            float Heave(ActionId action, int frame, HitZone zone = HitZone.None) =>
                FighterAnimator.HeaveFor(new FighterState { Action = (short)action, ActionFrame = (short)frame, HitZone = zone });
            Assert.AreEqual(0f, Heave(ActionId.Dazed, 1));
            Assert.AreEqual(1f, Heave(ActionId.Dazed, RoundLogic.KneelFrames));
            Assert.That(Heave(ActionId.KO, 60, HitZone.Slumped), Is.GreaterThan(0f).And.LessThan(0.5f), "out cold, but alive");
            Assert.AreEqual(0f, Heave(ActionId.Stand, 60));
            Assert.AreEqual(0f, Heave(ActionId.KO, 60));
        }

        [Test]
        public void TheWinnerIsOutOfBreath_OnlyAfterTheFight()
        {
            float Winded(RoundPhase phase, int player, int frame, float posed = 0f, ActionId action = ActionId.Stand) =>
                FighterAnimator.WindedFor(new RoundState { Phase = phase, PhaseFrame = (short)frame, LastWinner = 1 }, player,
                    new FighterState { Action = (short)action, ActionFrame = (short)frame }, posed);
            Assert.AreEqual(0f, Winded(RoundPhase.Fight, 1, 100), "a fight is on");
            Assert.AreEqual(0f, Winded(RoundPhase.Finish, 2, 100), "the loser has a breath of their own");
            Assert.AreEqual(0f, Winded(RoundPhase.KO, 1, 100, 0f, ActionId.Hitstun));
            for (int i = 1; i < 60; i++)
                Assert.Less(Mathf.Abs(Winded(RoundPhase.KO, 1, i) - Winded(RoundPhase.KO, 1, i - 1)), 0.05f, "it comes on softly");
            Assert.AreEqual(Winded(RoundPhase.KO, 1, 100), Winded(RoundPhase.Finish, 1, 1), 1e-4f, "and runs on from one phase to the next");
            Assert.AreEqual(FighterAnimator.PosedHeave, Winded(RoundPhase.MatchOver, 1, 9, 5f), 1e-4f, "calm in the victory pose");
        }

        [TestCase(FinisherId.WashedAway)]
        [TestCase(FinisherId.FrozenSolid)]
        [TestCase(FinisherId.BurntPage)]
        public void InTheFilm_BothBreathe_UntilTheLoserIsAThing(FinisherId id)
        {
            var film = FinisherFilm.Of(id);
            Assert.AreEqual(1f, film.LoserHeave(0f), 1e-4f);
            float was = 1f;
            for (float t = 0f; t < film.BreakAt; t += 1f / 60f)
            {
                float now = film.LoserHeave(t);
                Assert.Less(Mathf.Abs(now - was), 0.1f, $"{t:0.00} s: the breath fades, it is not cut off");
                Assert.Greater(film.WinnerHeave(t), 0f);
                if (t >= film.StillAt) Assert.AreEqual(0f, now, 1e-4f, "what breaks stands still");
                was = now;
            }
        }

        /// <summary>
        /// From the last blow to the knee and on: the legs give way out of the hit, he is never back in his stance in between, and apart from
        /// the blow itself no part of the body jumps from one frame to the next.
        /// </summary>
        [TestCase("Kaito", "Ren", InputBits.HP)]
        [TestCase("Ren", "Kaito", InputBits.HP)]
        [TestCase("Kaito", "Ren", InputBits.MK)]
        [TestCase("Ren", "Kaito", InputBits.LP)]
        public void FromTheLastBlowToTheKnee_NothingStopsOrJumps(string p1, string p2, InputBits button)
        {
            Start(p1, p2);
            _h.Place(-Units.Cm(45), Units.Cm(45));
            _h.P2.Health = 1;
            var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == p2);
            var view = new GameObject(p2).AddComponent<FighterView>();
            try
            {
                view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                    HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }.Select(b => view.Model.GetBoneTransform(b)).ToArray();
                Quaternion[] was = null;
                var speed = new float[bones.Length];
                int dazed = 0;
                for (int i = 0; i < 300 && dazed < 300 && Round.Phase != RoundPhase.Finisher; i++)
                {
                    _h.Step(i < 3 ? new InputFrame(button) : InputFrame.Neutral);
                    view.Render(_h.P2, _h.Data.P2, C);
                    if (_h.P2.Health > 0) continue;
                    Assert.AreNotEqual(ActionId.Stand, _h.P2.ActionId, "no way back to the stance");
                    var now = bones.Select(b => b.localRotation).ToArray();
                    if (_h.P2.ActionId == ActionId.Dazed && was != null)
                    {
                        dazed++;
                        for (int b = 0; b < bones.Length; b++)
                        {
                            float turned = Quaternion.Angle(was[b], now[b]);
                            Assert.Less(Mathf.Abs(turned - speed[b]), _h.P2.ActionFrame > 40 ? 4f : 12f, $"{bones[b].name} on frame {_h.P2.ActionFrame} of the drop: {speed[b]:0.0} and then {turned:0.0} degrees");
                            speed[b] = turned;
                        }
                    }
                    else if (was != null) for (int b = 0; b < bones.Length; b++) speed[b] = Quaternion.Angle(was[b], now[b]);
                    was = now;
                }
                Assert.Greater(dazed, 150);
            }
            finally { UnityEngine.Object.DestroyImmediate(view.gameObject); }
        }

        [TestCase(FinisherId.WashedAway)]
        [TestCase(FinisherId.FrozenSolid)]
        [TestCase(FinisherId.BurntPage)]
        public void ItsCommandStartsIt_FromBothSides(FinisherId id)
        {
            var def = Finishers.Get(id);
            string other = def.Character == "Ren" ? "Kaito" : "Ren";
            foreach (bool second in new[] { false, true })
            {
                Start(second ? other : def.Character, second ? def.Character : other, second ? 0 : 1, second ? 1 : 0);
                Beat(second ? 0 : 1);
                Assert.AreEqual(RoundPhase.Finish, Round.Phase);
                int facing = second ? _h.P2.Facing : _h.P1.Facing;
                int frames = 0;
                while (Round.Phase == RoundPhase.Finish && frames < 30)
                {
                    var input = Finishers.Entry(def, frames++, facing);
                    _h.Step(second ? default : input, second ? input : default);
                }
                Assert.AreEqual(id, Round.Finisher);
                Assert.AreEqual(RoundPhase.Finisher, Round.Phase);
                _h.Step(def.Frames);
                Assert.AreEqual(RoundPhase.MatchOver, Round.Phase);
                Assert.AreEqual(second ? 2 : 1, Round.MatchWinner);
                Assert.AreEqual(id, Round.Finisher, "the picture stays until a new match");
                _h.Step(new InputFrame(InputBits.Start));
                Assert.AreEqual(FinisherId.None, Round.Finisher);
            }
        }

        [Test]
        public void TheLoserAndTheOtherFightersCommandsDoNothing()
        {
            var burnt = Finishers.Get(FinisherId.BurntPage);
            Start();
            Beat();
            int x1 = _h.P1.X, x2 = _h.P2.X;
            for (int i = 0; i < 30; i++) _h.Step(Finishers.Entry(burnt, i, 1), Finishers.Entry(burnt, i, -1));
            Assert.AreEqual(RoundPhase.Finish, Round.Phase);
            for (int i = 0; i < 20; i++) _h.Step(_h.P1Dir(6), _h.P2Dir(4));
            Assert.AreEqual(x1, _h.P1.X);
            Assert.AreEqual(x2, _h.P2.X);
            Assert.AreEqual(ActionId.Stand, _h.P1.ActionId);
        }

        [Test]
        public void WhatWasPressedBeforehandDoesNotCount()
        {
            Start();
            _h.P2.Health = 0;
            // down, down over and over while the K.O. still plays, and the button alone once it is time
            for (int i = 0; i < 400 && Round.Phase != RoundPhase.Finish; i++) _h.Step(i % 10 < 5 ? _h.P1Dir(2) : default);
            _h.Step(new InputFrame(InputBits.HP));
            Assert.AreEqual(RoundPhase.Finish, Round.Phase);
        }

        [TestCase("5HP")]
        [TestCase("2HK")]
        [TestCase("SA1")]
        public void ABlowOnStandingFeet_LeavesTheLoserStanding(string move)
        {
            Start();
            _h.P2.Health = 1;
            _h.Place(-Units.Cm(45), Units.Cm(45));
            Use(move);
            Assert.IsTrue(_h.StepUntil(h => h.State.Round.Phase == RoundPhase.KO, 400), "no K.O.");
            Assert.IsTrue(_h.StepUntil(h =>
            {
                Assert.IsFalse(h.P2.Airborne);
                return h.State.Round.Phase == RoundPhase.Finish;
            }, 500));
            Assert.AreEqual(ActionId.Dazed, _h.P2.ActionId);
        }

        void Use(string move)
        {
            int row = System.Array.FindIndex(_h.Data.P1.Moves, m => m.Id == move);
            Assert.GreaterOrEqual(row, 0, move);
            _h.P1.Super = C.SuperBar * C.SuperBars;
            FighterLogic.StartMove(ref _h.P1, row, 0, _h.State.Frame, _h.Data.P1, C, _h.Events);
        }

        [Test]
        public void ABlowInTheAir_LetsThemFallAndGetUpOnceMore()
        {
            Start();
            _h.P2.Health = 1;
            _h.Place(-Units.Cm(45), Units.Cm(45));
            Use("5HP");
            _h.P2.Start(ActionId.Jump);
            _h.P2.Flags |= FighterFlags.Airborne;
            _h.P2.Y = Units.Cm(60);
            _h.P2.VelY = Units.Cm(5);
            Assert.IsTrue(_h.StepUntil(h => h.State.Round.Phase == RoundPhase.KO, 60), "no K.O.");
            Assert.IsTrue(_h.StepUntil(h => h.P2.ActionId == ActionId.Knockdown, 200));
            Assert.IsTrue(_h.StepUntil(h => h.State.Round.Phase == RoundPhase.Finish, 400));
            Assert.AreEqual(ActionId.Dazed, _h.P2.ActionId);
            Assert.AreEqual(-_h.P1.Facing, _h.P2.Facing);
        }

        [Test]
        public void AThrow_LetsThemGetUpOnceMore([Values(false, true)] bool back)
        {
            Start();
            _h.P2.Health = 1;
            _h.Place(-Units.Cm(35), Units.Cm(35));
            Assert.IsTrue(_h.StepUntil(h => h.P2.ActionId == ActionId.Thrown, 60, _h.P1Dir(back ? 4 : 5, InputBits.LP | InputBits.LK)));
            Assert.IsTrue(_h.StepUntil(h => h.State.Round.Phase == RoundPhase.Finish, 600));
            Assert.AreEqual(ActionId.Dazed, _h.P2.ActionId);
            Assert.AreEqual(Units.Sign(_h.P1.X - _h.P2.X), _h.P2.Facing);
        }

        [Test]
        public void TheCpuEntersOne([Values("Kaito", "Ren")] string winner, [Values(0, 1)] int timer)
        {
            Start(winner == "Kaito" ? "Ren" : "Kaito", winner, 0, 1);
            Round.Timer += timer;
            var cpu = new CpuBrain(_h.Data, 1, DifficultyProfile.ForLevel(4), 5);
            _h.P1.Health = 0;
            for (int i = 0; i < 500 && Round.Phase != RoundPhase.Finisher; i++) _h.Step(default, cpu.Tick(_h.State));
            Assert.AreEqual(RoundPhase.Finisher, Round.Phase);
            Assert.AreEqual(winner, Finishers.Get(Round.Finisher).Character);
        }

        /// <summary>Rolled back eight frames on every tick, from the K.O. to the end of the film.</summary>
        [Test]
        public void ARollbackChangesNothing()
        {
            Start();
            _h.P2.Health = 0;
            var tester = new SyncTester(_h.State, _h.Data, 8);
            var def = Finishers.Get(FinisherId.FrozenSolid);
            int entered = 0;
            for (int i = 0; i < 1100; i++)
            {
                bool time = tester.State.Round.Phase == RoundPhase.Finish;
                Assert.IsTrue(tester.Advance(time ? Finishers.Entry(def, entered++, 1) : default, default), $"frame {i}");
            }
            Assert.AreEqual(RoundPhase.MatchOver, tester.State.Round.Phase);
            Assert.AreEqual(FinisherId.FrozenSolid, tester.State.Round.Finisher);
        }
    }
}
