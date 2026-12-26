using System;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Drive gauge, Burnout, Drive Parry, Drive Rush and Drive Impact.</summary>
    public class DriveTests
    {
        SimHarness _sim;
        RulesConfig C => _sim.Rules.Config;

        [SetUp]
        public void SetUp()
        {
            _sim = SimHarness.With(TestCharacters.Kaito);
            _sim.Place(-Units.Cm(30), Units.Cm(30));
        }

        /// <summary>Steps with per-tick inputs; i counts from 0.</summary>
        void Play(int ticks, Func<int, InputFrame> p1, Func<int, InputFrame> p2 = null)
        {
            for (int i = 0; i < ticks; i++) _sim.Step(p1(i), p2 != null ? p2(i) : default);
        }

        InputFrame P1(int dir, InputBits b = InputBits.None) => _sim.P1Dir(dir, b);
        InputFrame P2(int dir, InputBits b = InputBits.None) => _sim.P2Dir(dir, b);
        static InputFrame Idle(int i) => default;

        void Burnout(ref FighterState f)
        {
            f.Drive = 0;
            f.Flags |= FighterFlags.Burnout;
        }

        // ------------------------------------------------------------------ gauge

        [Test]
        public void Drive_RefillsOverTime()
        {
            _sim.P1.Drive = 30_000;
            Play(60, Idle);
            Assert.AreEqual(30_000 + 60 * C.DriveRegenPerFrame, _sim.P1.Drive);
        }

        [Test]
        public void Drive_WaitsBeforeRefillingAfterSpending()
        {
            _sim.Place(-Units.Cm(300), Units.Cm(300));
            int before = _sim.P1.Drive;
            Play(C.DriveRegenDelay, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5));
            Assert.AreEqual(before - C.DriveImpactCost, _sim.P1.Drive, "no refill during the delay");
        }

        [Test]
        public void Blocking_CostsDrive()
        {
            Play(14, i => i == 0 ? P1(5, InputBits.HP) : P1(5), i => P2(4));
            Assert.IsTrue(_sim.P2.ActionId.IsBlockstun());
            Assert.AreEqual(C.DriveMax - 800 * C.BlockDriveDamagePercent / 100, _sim.P2.Drive);
        }

        [Test]
        public void SpendingTheLastBars_StartsBurnout_AndOverdriveFallsBackToTheNormalVersion()
        {
            _sim.Place(-Units.Cm(300), Units.Cm(300));
            _sim.P1.Drive = C.OverdriveCost;
            _sim.P1.DriveDelay = 100; // no refill on the way in
            string motion = "236";
            Play(3, i => P1(motion[i] - '0', i == 2 ? InputBits.LP | InputBits.MP : InputBits.None));
            Assert.IsTrue(_sim.P1InMove("236PP"));
            Assert.IsTrue(_sim.P1.Burnout, "empty gauge is Burnout");
            Assert.AreEqual(0, _sim.P1.Drive);

            _sim.StepUntil(s => !s.P1.InMove, 120);
            _sim.P1.Drive = C.OverdriveCost + 1_000; // refilling, but still in Burnout
            Play(3, i => P1(motion[i] - '0', i == 2 ? InputBits.LP | InputBits.MP : InputBits.None));
            Assert.IsTrue(_sim.P1InMove("236LP"), "no Drive actions in Burnout");
        }

        [Test]
        public void Burnout_EndsWhenTheGaugeIsFull()
        {
            Burnout(ref _sim.P1);
            _sim.P1.Drive = C.DriveMax - C.BurnoutRegenPerFrame;
            Play(1, Idle);
            Assert.IsFalse(_sim.P1.Burnout);
            Assert.AreEqual(C.DriveMax, _sim.P1.Drive);
        }

        [Test]
        public void Burnout_DefenderTakesChipFromSpecials_AndExtraBlockstun()
        {
            Burnout(ref _sim.P2);
            var blast = TestCharacters.Kaito.Moves[TestCharacters.Kaito.IndexOf("236HP")].Projectile.Hit;
            int blockstun = blast.Blockstun - HitPause.Blocked(blast, C); // the ball stops its victim alone
            string motion = "236";
            bool blocked = false;
            for (int i = 0; i < 40 && !blocked; i++)
            {
                _sim.Step(P1(i < 3 ? motion[i] - '0' : 5, i == 2 ? InputBits.HP : InputBits.None), P2(4));
                blocked = _sim.P2.ActionId.IsBlockstun();
            }
            Assert.IsTrue(blocked);
            Assert.AreEqual(C.MaxHealth - 700 * C.BurnoutChipPercent / 100, _sim.P2.Health);
            Assert.AreEqual(blockstun + C.BurnoutBlockstunBonus, _sim.P2.Stun);
        }

        [Test]
        public void NormalsDoNotChip_EvenInBurnout()
        {
            Burnout(ref _sim.P2);
            Play(14, i => i == 0 ? P1(5, InputBits.HP) : P1(5), i => P2(4));
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);
        }

        [Test]
        public void Hitting_FillsDriveAndSuper()
        {
            _sim.P1.Drive = 30_000;
            Play(12, i => i == 0 ? P1(5, InputBits.HP) : P1(5));
            Assert.AreEqual(C.MaxHealth - 800, _sim.P2.Health);
            Assert.AreEqual(800 * C.SuperGainOnHitPercent / 100, _sim.P1.Super);
            Assert.AreEqual(800 * C.SuperGainWhenHitPercent / 100, _sim.P2.Super);
            Assert.Greater(_sim.P1.Drive, 30_000 + 12 * C.DriveRegenPerFrame, "hit gain on top of the refill");
        }

        // ------------------------------------------------------------------ parry

        [Test]
        public void Parry_StopsAStrike_AndGainsDrive()
        {
            Play(14, i => i == 0 ? P1(5, InputBits.HP) : P1(5), i => P2(5, i >= 2 ? InputBits.MP | InputBits.MK : InputBits.None));
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);
            Assert.AreEqual(ActionId.Parry, _sim.P2.ActionId);
            Assert.IsTrue((_sim.P2.Flags & FighterFlags.Parried) != 0);
            Assert.IsTrue((_sim.P1.Move & MoveFlags.Blocked) != 0, "the attacker sees a block");
        }

        [Test]
        public void Parry_StopsAProjectile()
        {
            _sim.Place(-Units.Cm(150), Units.Cm(150));
            string motion = "236";
            Play(90, i => P1(i < 3 ? motion[i] - '0' : 5, i == 2 ? InputBits.LP : InputBits.None),
                     i => P2(5, i >= 4 ? InputBits.MP | InputBits.MK : InputBits.None));
            Assert.AreEqual(C.MaxHealth, _sim.P2.Health);
            Assert.IsTrue((_sim.P2.Flags & FighterFlags.Parried) != 0);
        }

        [Test]
        public void WhiffedParry_HasALongRecovery()
        {
            Play(2, i => default, i => P2(5, InputBits.MP | InputBits.MK));
            Assert.AreEqual(ActionId.Parry, _sim.P2.ActionId);
            _sim.StepUntil(s => s.P2.ActionId != ActionId.Parry, 40);
            Assert.AreEqual(ActionId.ParryRecovery, _sim.P2.ActionId);
            Assert.AreEqual(C.ParryMinFrames + 1, _sim.P2.ActionFrame + C.ParryMinFrames, "ends at the minimum length");
            Assert.AreEqual(C.ParryRecoveryFrames, _sim.P2.Stun);
        }

        [Test]
        public void Throw_BeatsParry_AsAPunishCounter()
        {
            Play(50, i => i == 3 ? P1(5, InputBits.LP | InputBits.LK) : P1(5), i => P2(5, InputBits.MP | InputBits.MK));
            Assert.AreEqual(C.MaxHealth - 1200 * C.PunishCounterThrowDamagePercent / 100, _sim.P2.Health);
        }

        [Test]
        public void DriveImpact_CrumplesAParry()
        {
            Play(28, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5), i => P2(5, i >= 20 ? InputBits.MP | InputBits.MK : InputBits.None));
            Assert.AreEqual(ActionId.Crumple, _sim.P2.ActionId);
            Assert.AreEqual(C.MaxHealth - 800 * C.CounterDamagePercent / 100, _sim.P2.Health);
        }

        // ------------------------------------------------------------------ Drive Rush

        [Test]
        public void ParryDriveRush_RunsForward_AndItsNormalGetsPlusFrames()
        {
            _sim.Place(-Units.Cm(180), 0);
            int drive = _sim.P1.Drive;
            // Parry, then 66 while holding it.
            Play(5, i => P1(i == 2 || i == 4 ? 6 : 5, InputBits.MP | InputBits.MK));
            Assert.AreEqual(ActionId.DriveRush, _sim.P1.ActionId);
            Assert.AreEqual(drive - C.ParryCost - C.ParryDriveRushCost, _sim.P1.Drive, 5 * C.ParryHoldDrainPerFrame);
            int x = _sim.P1.X;
            Play(C.ParryDriveRushActFrame, i => P1(6));
            Assert.Greater(_sim.P1.X, x + Units.Cm(40), "runs");

            var hp = TestCharacters.Kaito.Moves[TestCharacters.Kaito.IndexOf("5HP")].Hits[0];
            bool hit = false;
            for (int i = 0; i < 30 && !hit; i++)
            {
                _sim.Step(P1(5, i == 0 ? InputBits.HP : InputBits.None));
                hit = _sim.P2.ActionId.IsHitstun();
            }
            Assert.IsTrue(hit);
            Assert.AreEqual(hp.Hitstun + C.DriveRushStunBonus, _sim.P2.Stun, "+4 on the Drive Rush normal");
        }

        [Test]
        public void CancelDriveRush_CostsThreeBars_AndScalesTheRestOfTheCombo()
        {
            var c = new ComboRunner(_sim);
            int drive = _sim.P1.Drive;
            c.Tap(2, InputBits.MP).WaitForHit(1, 2);
            c.Tap(5).Tap(6).Tap(5).Tap(6);
            c.WaitUntil(s => s.P1.ActionId == ActionId.DriveRush, 6, 20);
            Assert.AreEqual(ActionId.DriveRush, _sim.P1.ActionId);
            Assert.AreEqual(C.DriveMax - C.CancelDriveRushCost, _sim.P1.Drive, 600, "three bars, plus the hit's gain");

            c.WaitUntil(s => s.P1.ActionFrame >= C.CancelDriveRushActFrame, 6);
            int healthBefore = _sim.P2.Health;
            c.Tap(2, InputBits.MP).WaitForHit(2, 2);
            Assert.AreEqual(C.DriveRushScalingPercent, _sim.P2.ComboMultiplier);
            Assert.AreEqual(600 * C.DriveRushScalingPercent / 100, healthBefore - _sim.P2.Health, "second hit: 100% x 85%");
        }

        // ------------------------------------------------------------------ Drive Impact

        [Test]
        public void DriveImpact_ArmorsThroughAHit()
        {
            Play(12, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5), i => i == 2 ? P2(5, InputBits.LP) : P2(5));
            Assert.IsTrue(_sim.P1InMove("DI"), "still in Drive Impact");
            Assert.AreEqual(1, _sim.P1.ArmorUsed);
            Assert.AreEqual(C.MaxHealth - 300, _sim.P1.Health, "armor takes the damage, not the reaction");
        }

        [Test]
        public void DriveImpact_AfterArmor_Crumples()
        {
            Play(40, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5), i => i == 2 ? P2(5, InputBits.LP) : P2(5));
            Assert.AreEqual(ActionId.Crumple, _sim.P2.ActionId);
        }

        [Test]
        public void DriveImpact_InTheCorner_WallSplats()
        {
            int corner = C.StageHalfWidth - C.StandPushHalfWidth;
            _sim.Place(corner - Units.Cm(70), corner);
            Play(28, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5));
            Assert.AreEqual(ActionId.WallSplat, _sim.P2.ActionId);
            Assert.AreEqual(C.MaxHealth - 800, _sim.P2.Health);

            _sim.StepUntil(s => s.P2.ActionId != ActionId.WallSplat, C.WallSplatFrames + 30);
            Assert.AreEqual(ActionId.AirHit, _sim.P2.ActionId, "slides off the wall");
            _sim.StepUntil(s => s.P2.ActionId != ActionId.AirHit, 30);
            Assert.AreEqual(ActionId.Knockdown, _sim.P2.ActionId);
            Assert.AreEqual(HitZone.Walled, _sim.P2.HitZone, "and sits against it");
            int down = 0;
            while (_sim.P2.ActionId == ActionId.Knockdown && down < 200) { _sim.Step(1); down++; }
            Assert.AreEqual(C.KnockdownFrames, down, "with the whole time to get up");
        }

        /// <summary>The hit itself pushes the attacker off the wall, however close it was, so nobody gets up inside the other.</summary>
        [Test]
        public void WallSplat_LeavesRoomToGetUp([Values(-1, 1)] int wall, [Values(60, 70, 100, 130)] int cm)
        {
            int corner = wall * (C.StageHalfWidth - C.StandPushHalfWidth);
            _sim.Place(corner - wall * Units.Cm(cm), corner);
            _sim.P1.Facing = (sbyte)wall;
            _sim.P2.Facing = (sbyte)-wall;
            Play(28, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5));
            Assert.AreEqual(ActionId.WallSplat, _sim.P2.ActionId);
            _sim.StepUntil(s => s.P2.ActionId.IsNeutral(), C.WallSplatFrames + C.KnockdownFrames + 80);
            Assert.GreaterOrEqual(Units.Abs(_sim.P2.X - _sim.P1.X), C.WallSplatRoom - Units.Cm(5));
            Assert.LessOrEqual(Units.Abs(_sim.P2.X - _sim.P1.X), Units.Cm(130));
        }

        [Test]
        public void DriveImpact_Midscreen_KnocksDown()
        {
            Play(28, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5));
            Assert.AreEqual(ActionId.Knockdown, _sim.P2.ActionId);
        }

        [Test]
        public void DriveImpact_BlockedByBurnoutDefenderInTheCorner_Stuns()
        {
            int corner = C.StageHalfWidth - C.StandPushHalfWidth;
            _sim.Place(corner - Units.Cm(70), corner);
            Burnout(ref _sim.P2);
            Play(28, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5), i => P2(4));
            Assert.AreEqual(ActionId.Crumple, _sim.P2.ActionId);
            Assert.AreEqual(C.BurnoutStunFrames, _sim.P2.Stun);
        }

        [Test]
        public void DriveImpact_BlockedMidscreen_CostsHalfABar()
        {
            Play(28, i => i == 0 ? P1(5, InputBits.HP | InputBits.HK) : P1(5), i => P2(4));
            Assert.IsTrue(_sim.P2.ActionId.IsBlockstun());
            Assert.AreEqual(C.DriveMax - 5_000, _sim.P2.Drive);
        }
    }
}
