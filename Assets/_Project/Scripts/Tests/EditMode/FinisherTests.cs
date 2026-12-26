using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;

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
