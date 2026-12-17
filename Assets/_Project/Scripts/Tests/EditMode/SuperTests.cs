using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Super gauge, Super Arts and the Critical Art.</summary>
    public class SuperTests
    {
        SimHarness _sim;
        RulesConfig C => _sim.Rules.Config;

        [SetUp]
        public void SetUp()
        {
            _sim = SimHarness.With(TestCharacters.Kaito);
            _sim.Place(-Units.Cm(30), Units.Cm(30));
        }

        void Input(string motion, InputBits buttons, int p2Dir = 5)
        {
            for (int i = 0; i < motion.Length; i++)
                _sim.Step(_sim.P1Dir(motion[i] - '0', i == motion.Length - 1 ? buttons : InputBits.None), _sim.P2Dir(p2Dir));
        }

        [Test]
        public void SA1_WithoutABar_FallsBackToASpecial()
        {
            Input("236236", InputBits.LP);
            Assert.IsTrue(_sim.P1.InMove);
            var move = _sim.Data.P1.MoveFor(_sim.P1.Action);
            Assert.AreEqual(MoveKind.Special, move.Kind, $"got {move.Id}");
        }

        [Test]
        public void SA1_SpendsOneBar()
        {
            _sim.P1.Super = C.SuperBar + 500;
            Input("236236", InputBits.LP);
            Assert.IsTrue(_sim.P1InMove("SA1"));
            Assert.AreEqual(500, _sim.P1.Super);
        }

        [Test]
        public void SA3_NeedsThreeBars()
        {
            _sim.P1.Super = 2 * C.SuperBar;
            Input("236236", InputBits.LK);
            Assert.IsFalse(_sim.P1InMove("SA3"));

            SetUp();
            _sim.P1.Super = 3 * C.SuperBar;
            Input("236236", InputBits.LK);
            Assert.IsTrue(_sim.P1InMove("SA3"));
            Assert.AreEqual(0, _sim.P1.Super);
        }

        [Test]
        public void CriticalArt_ReplacesSA3_AtLowHealth()
        {
            _sim.P1.Super = 3 * C.SuperBar;
            _sim.P1.Health = C.CriticalArtHealth;
            Input("236236", InputBits.LK);
            Assert.IsTrue(_sim.P1InMove("CA"));
        }

        [Test]
        public void Supers_AreInvulnerableAtTheStart()
        {
            _sim.P1.Super = 3 * C.SuperBar;
            for (int i = 0; i < 6; i++)
                _sim.Step(_sim.P1Dir("236236"[i] - '0', i == 5 ? InputBits.LK : InputBits.None), _sim.P2Dir(5, i == 2 ? InputBits.LP : InputBits.None));
            _sim.StepUntil(s => !s.P1InMove("SA3"), 80);
            Assert.AreEqual(C.MaxHealth, _sim.P1.Health, "the jab passes through");
            Assert.Less(_sim.P2.Health, C.MaxHealth);
        }

        [Test]
        public void SA3_HitsFullyAndKnocksDown()
        {
            _sim.P1.Super = 3 * C.SuperBar;
            Input("236236", InputBits.LK);
            _sim.StepUntil(s => !s.P1InMove("SA3") && !s.P2.Airborne, 120);
            Assert.AreEqual(C.MaxHealth - 4000, _sim.P2.Health);
            Assert.AreEqual(0, _sim.P1.Super, "supers build no meter");
        }

        [Test]
        public void Supers_ChipOnBlock()
        {
            _sim.P1.Super = C.SuperBar;
            Input("236236", InputBits.LP, p2Dir: 4);
            _sim.StepUntil(s => !s.P1.InMove, 120, default, _sim.P2Dir(4));
            Assert.AreEqual(C.MaxHealth - 2000 * C.SuperChipPercent / 100, _sim.P2.Health);
        }

        [Test]
        public void Supers_GuaranteeAMinimumOfTheirDamage()
        {
            _sim.P1.Super = 3 * C.SuperBar;
            _sim.P2.ComboHits = 9; // deep in a combo: 10% scaling
            _sim.P2.Start(ActionId.Hitstun);
            _sim.P2.Stun = 60;
            Input("236236", InputBits.LK);
            _sim.StepUntil(s => !s.P1InMove("SA3") && !s.P2.Airborne, 120);
            Assert.AreEqual(C.MaxHealth - 4000 * 50 / 100, _sim.P2.Health);
        }

        [Test]
        public void Super_CarriesOverToTheNextRound_DriveDoesNot()
        {
            var s = GameState.Create(_sim.Rules, 1);
            s.P1.Super = 2 * C.SuperBar;
            s.P1.Drive = 1000;
            s.Round.Phase = RoundPhase.Fight;
            s.P2.Health = 0;
            var data = new SimData(_sim.Rules, TestCharacters.Kaito, TestCharacters.Kaito);
            var events = new SimEvents();
            for (int i = 0; i < C.RoundEndFrames + 2; i++) Simulation.Step(ref s, default, default, data, events);
            Assert.AreEqual(2, s.Round.Round);
            Assert.AreEqual(2 * C.SuperBar, s.P1.Super);
            Assert.AreEqual(C.DriveMax, s.P1.Drive);
        }

        [Test]
        public void SuperGauge_IsCapped()
        {
            _sim.P1.Super = 3 * C.SuperBar - 10;
            Gauges.GainSuper(ref _sim.P1, 5000, C);
            Assert.AreEqual(3 * C.SuperBar, _sim.P1.Super);
        }
    }
}
