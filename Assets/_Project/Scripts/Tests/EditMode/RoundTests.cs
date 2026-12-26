using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    public class RoundTests
    {
        static readonly RulesTable Rules = RulesTable.CreateDefault();
        static RulesConfig C => Rules.Config;

        SimData _data;
        SimEvents _events;
        GameState _state;

        [SetUp]
        public void SetUp()
        {
            _data = new SimData(Rules, TestCharacters.Kaito, TestCharacters.Kaito);
            _events = new SimEvents();
            _state = GameState.Create(Rules);
        }

        void Step(int ticks, InputFrame p1 = default, InputFrame p2 = default)
        {
            for (int i = 0; i < ticks; i++)
            {
                _events.Clear();
                Simulation.Step(ref _state, p1, p2, _data, _events);
            }
        }

        void SkipReady() => Step(C.RoundReadyFrames);

        [Test]
        public void ReadyPhase_IgnoresInput_ThenFight()
        {
            Assert.AreEqual(RoundPhase.Ready, _state.Round.Phase);
            int x = _state.P1.X;
            Step(C.RoundReadyFrames - 1, new InputFrame(InputBits.Right));
            Assert.AreEqual(x, _state.P1.X);
            Step(1);
            Assert.AreEqual(RoundPhase.Fight, _state.Round.Phase);
        }

        [Test]
        public void KO_AwardsRound_AndStartsTheNext()
        {
            SkipReady();
            _state.P2.Health = 0;
            Step(1);
            Assert.AreEqual(RoundPhase.KO, _state.Round.Phase);
            Step(C.RoundEndFrames);
            Assert.AreEqual(1, _state.Round.P1Wins);
            Assert.AreEqual(2, _state.Round.Round);
            Assert.AreEqual(RoundPhase.Ready, _state.Round.Phase);
            Assert.AreEqual(C.MaxHealth, _state.P2.Health);
        }

        [Test]
        public void TimeOver_HigherHealthWins()
        {
            SkipReady();
            _state.P1.Health = 4000;
            Step(C.RoundTimerCounts * C.FramesPerTimerCount);
            Assert.AreEqual(RoundPhase.TimeOver, _state.Round.Phase);
            Assert.AreEqual(2, _state.Round.LastWinner);
        }

        [Test]
        public void TwoRoundWins_EndTheMatch_StartRestarts()
        {
            for (int round = 0; round < C.RoundsToWin; round++)
            {
                SkipReady();
                _state.P2.Health = 0;
                Step(1 + C.RoundEndFrames);
            }
            Assert.AreEqual(RoundPhase.Finish, _state.Round.Phase, "time for a finisher first (FinisherTests)");
            Step(C.FinishWindowFrames);
            Assert.AreEqual(RoundPhase.MatchOver, _state.Round.Phase);
            Assert.AreEqual(1, _state.Round.MatchWinner);

            Step(1, new InputFrame(InputBits.Start));
            Assert.AreEqual(RoundPhase.Ready, _state.Round.Phase);
            Assert.AreEqual(1, _state.Round.Round);
            Assert.AreEqual(0, _state.Round.P1Wins);
        }

        [Test]
        public void Timer_ShowsWholeSecondsRoundedUp()
        {
            SkipReady();
            Assert.AreEqual(99, _state.Round.TimerSeconds(C));
            Step(1);
            Assert.AreEqual(99, _state.Round.TimerSeconds(C));
            Step(C.FramesPerTimerCount);
            Assert.AreEqual(98, _state.Round.TimerSeconds(C));
        }
    }
}
