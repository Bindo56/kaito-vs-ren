using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Hit resolution rules: blocking, counters, scaling, throws, juggles and projectiles.</summary>
    public class CombatTests
    {
        SimHarness _sim;
        RulesConfig C => _sim.Rules.Config;

        [SetUp]
        public void SetUp()
        {
            _sim = SimHarness.With(TestCharacters.Kaito);
            _sim.Place(-Units.Cm(30), Units.Cm(30));
        }

        /// <summary>P1 presses a button on the first frame; P2 holds a direction the whole time.</summary>
        void Run(int ticks, int p1Dir, InputBits p1Buttons, int p2Dir = 5, InputBits p2Buttons = InputBits.None, int p2Delay = 0)
        {
            for (int i = 0; i < ticks; i++)
            {
                var p1 = _sim.P1Dir(i == 0 ? p1Dir : 5, i == 0 ? p1Buttons : InputBits.None);
                var p2 = _sim.P2Dir(p2Dir, i == p2Delay ? p2Buttons : InputBits.None);
                _sim.Step(p1, p2);
            }
        }

        [Test]
        public void Low_IsBlockedCrouching_ButHitsStandingGuard()
        {
            Run(10, 2, InputBits.LK, p2Dir: 1);
            Assert.AreEqual(ActionId.CrouchBlockstun, _sim.P2.ActionId);
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);

            SetUp();
            Run(10, 2, InputBits.LK, p2Dir: 4);
            Assert.AreEqual(C.MaxHealth - 200, _sim.P2.Health, "standing guard does not block lows");
        }

        [Test]
        public void Overhead_HitsCrouchingGuard()
        {
            _sim.Place(-Units.Cm(170), 0);
            for (int i = 0; i < 70; i++)
            {
                bool press = _sim.P1.ActionId == ActionId.Jump && _sim.P1.VelY < 0 && _sim.P1.Y < Units.Cm(135) && _sim.P1.ActionFrame > 0 && !_sim.P1.InMove;
                _sim.Step(_sim.P1Dir(i < 4 ? 9 : 5, press ? InputBits.HK : InputBits.None), _sim.P2Dir(1));
                if (_sim.P2.Health < C.MaxHealth) break;
            }
            Assert.AreEqual(C.MaxHealth - 800, _sim.P2.Health, "jump attacks must be blocked standing");
        }

        [Test]
        public void HitDuringStartup_IsCounterHit_WithBonusDamage()
        {
            // P2 starts a slow standing heavy kick; P1's light punch lands during its startup.
            Run(6, 5, InputBits.LP, p2Dir: 5, p2Buttons: InputBits.HK);
            Assert.AreEqual(C.MaxHealth - 300 * C.CounterDamagePercent / 100, _sim.P2.Health);
            Assert.IsTrue(_sim.P2.ActionId.IsHitstun());
        }

        [Test]
        public void Scaling_ThirdHitDealsEightyPercent()
        {
            Assert.AreEqual(100, Scaling.Percent(0, 0));
            Assert.AreEqual(100, Scaling.Percent(1, 0));
            Assert.AreEqual(80, Scaling.Percent(2, 0));
            Assert.AreEqual(Scaling.Minimum, Scaling.Percent(20, 0));
            Assert.AreEqual(Scaling.Minimum, Scaling.Percent(3, 90));
        }

        [Test]
        public void Throw_ConnectsOnStandingOpponent_DealsDamageAndKnocksDown()
        {
            Run(5, 5, InputBits.LP | InputBits.LK);
            Assert.AreEqual(ActionId.Thrown, _sim.P2.ActionId);
            Run(40, 5, InputBits.None);
            Assert.AreEqual(C.MaxHealth - 1200, _sim.P2.Health);
            Assert.AreEqual(ActionId.Knockdown, _sim.P2.ActionId);
        }

        [Test]
        public void Throw_TechWithLightPunchLightKick_NoDamage()
        {
            Run(5, 5, InputBits.LP | InputBits.LK);
            Assert.AreEqual(ActionId.Thrown, _sim.P2.ActionId);
            Run(30, 5, InputBits.None, p2Buttons: InputBits.LP | InputBits.LK, p2Delay: 2);
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);
            Assert.AreNotEqual(ActionId.Knockdown, _sim.P2.ActionId);
        }

        [Test]
        public void BothThrowOnTheSameFrame_IsATech()
        {
            Run(10, 5, InputBits.LP | InputBits.LK, p2Buttons: InputBits.LP | InputBits.LK);
            Assert.AreEqual(C.MaxHealth, _sim.P1.Health);
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);
            Assert.AreEqual(ActionId.ThrowTech, _sim.P1.ActionId);
            Assert.AreEqual(ActionId.ThrowTech, _sim.P2.ActionId);
        }

        [Test]
        public void ThrowCannotGrab_OpponentInBlockstun()
        {
            Run(12, 5, InputBits.LP, p2Dir: 4);
            Assert.IsTrue(_sim.P2.ActionId.IsBlockstun());
            Run(1, 5, InputBits.LP | InputBits.LK, p2Dir: 4);
            Run(6, 5, InputBits.None, p2Dir: 4);
            Assert.AreNotEqual(ActionId.Thrown, _sim.P2.ActionId);
        }

        [Test]
        public void Projectiles_FromBothSides_CancelEachOther()
        {
            _sim.Place(-Units.Cm(300), Units.Cm(300));
            foreach (char d in "23") _sim.Step(_sim.P1Dir(d - '0'), _sim.P2Dir(d - '0'));
            _sim.Step(_sim.P1Dir(6, InputBits.LP), _sim.P2Dir(6, InputBits.LP));
            _sim.Step(60);
            Assert.AreEqual(C.MaxHealth, _sim.P1.Health);
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);
            for (int i = 0; i < ProjectileSet.Capacity; i++)
                Assert.IsFalse(ProjectileSet.At(ref _sim.State.Projectiles, i).Active);
        }

        [Test]
        public void JuggleLimit_StopsFurtherHitsAfterRisingFist()
        {
            // Rising Fist launches with juggle 4; a second Rising Fist (limit 3) cannot hit the falling victim.
            foreach (char d in "62") _sim.Step(_sim.P1Dir(d - '0'));
            _sim.Step(_sim.P1Dir(3, InputBits.HP));
            _sim.StepUntil(s => s.P2.ComboHits > 0, 30);
            Assert.AreEqual(ActionId.AirHit, _sim.P2.ActionId);
            var fist = _sim.Data.P1.Moves[_sim.MoveIndex(0, "623HP")];
            Assert.Greater(_sim.P2.Juggle, fist.Hits[0].JuggleLimit, "a second Rising Fist must pass through");
        }

        [Test]
        public void Knockdown_IsInvulnerableUntilWakeUp()
        {
            Run(12, 2, InputBits.HK);
            Assert.AreEqual(ActionId.Knockdown, _sim.P2.ActionId);
            var hurt = new BoxList();
            Boxes.Hurtboxes(_sim.P2, _sim.Data.P2, ref hurt);
            Assert.AreEqual(0, hurt.Count);
        }

        [Test]
        public void KO_WhenHealthRunsOut()
        {
            _sim.P2.Health = 100;
            Run(10, 5, InputBits.LP);
            Assert.AreEqual(0, _sim.P2.Health);
            Assert.AreEqual(ActionId.KO, _sim.P2.ActionId);
            Assert.AreEqual(RoundPhase.KO, _sim.State.Round.Phase);
        }
    }
}
