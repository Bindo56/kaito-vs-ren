using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Reference combos from MoveReference must connect without a gap: Kaito 1, 2, 3, 6, 7 and 12; Ren 2, 4, 5, 7
    /// and 10. Routes through moves that are not in yet (Storm Focus, SA2, Quick Run, Thunder Step follow-ups)
    /// use the closest Tier 1 ending, noted on each test.
    /// </summary>
    public class ComboTests
    {
        static ComboRunner Kaito(int p1X, int p2X)
        {
            var sim = SimHarness.With(TestCharacters.Kaito);
            sim.Place(p1X, p2X);
            return new ComboRunner(sim);
        }

        static int CornerX(SimHarness sim) => sim.Rules.Config.StageHalfWidth - sim.Rules.Config.StandPushHalfWidth;

        [Test]
        public void Combo1_JumpHK_CrouchMP_CycloneKickM()
        {
            var c = Kaito(Units.Cm(-170), 0);
            c.Tap(9).Hold(9, 3)
             .WaitUntil(s => s.P1.ActionId == ActionId.Jump && s.P1.VelY < 0 && s.P1.Y < Units.Cm(135), 9)
             .Tap(5, InputBits.HK)
             .WaitForHit(1)
             .WaitForLanding(2)
             .Tap(2, InputBits.MP)
             .WaitForHit(2, 2)
             .Motion("214", InputBits.MK)
             .WaitForHit(3)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(3, c.MaxComboHits);
        }

        [Test]
        public void Combo3_LowConfirm_IntoOverdriveCyclone_RisingFist()
        {
            var c = Kaito(Units.Cm(-35), Units.Cm(35));
            c.Tap(2, InputBits.LK).WaitForHit(1, 2)
             .Tap(2, InputBits.LP).WaitForHit(2, 2)
             .Tap(2).Tap(2, InputBits.LP).WaitForHit(3, 2);
            int drive = c.P1.Drive, damageBefore = c.P2.ComboDamage;
            c.Motion("214", InputBits.LK | InputBits.MK)
             .WaitForHit(4);
            // Two bars spent, then the Overdrive hit's own Drive gain.
            int gain = (c.P2.ComboDamage - damageBefore) * c.Sim.Rules.Config.DriveGainOnHitPercent / 100;
            Assert.AreEqual(drive - 20_000 + gain, c.P1.Drive, "Overdrive Cyclone costs two drive bars");
            c.WaitForRecovery(3)
             .Motion("623", InputBits.HP)
             .WaitForHit(5)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(5, c.MaxComboHits);
        }

        [Test]
        public void Combo12_Corner_DoubleOverdriveKiBlast_RisingFist()
        {
            var sim = SimHarness.With(TestCharacters.Kaito);
            int wall = CornerX(sim);
            sim.Place(wall - Units.Cm(70), wall);
            var c = new ComboRunner(sim);

            c.Tap(5, InputBits.MP).WaitForHit(1)
             .WaitForRecovery(2)
             .Tap(2, InputBits.MP).WaitForHit(2, 2)
             .Motion("236", InputBits.LP | InputBits.MP)
             .WaitForHit(3)
             .WaitForRecovery(3)
             .Motion("236", InputBits.LP | InputBits.MP)
             .WaitForHit(4)
             .WaitForRecovery(3)
             .Motion("623", InputBits.HP)
             .WaitForHit(5)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(5, c.MaxComboHits);
        }
    
        [Test]
        public void Ren_Combo2_LightConfirm_CycloneKickL_RisingFistM()
        {
            var sim = SimHarness.With(TestCharacters.Ren);
            sim.Place(-Units.Cm(35), Units.Cm(35));
            var c = new ComboRunner(sim);

            c.Tap(2, InputBits.LK).WaitForHit(1, 2)
             .Tap(2, InputBits.LP).WaitForHit(2, 2)
             .Motion("214", InputBits.LK)
             .WaitForHit(3)
             .WaitForRecovery(3)
             .Motion("623", InputBits.MP)
             .WaitForHit(4)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(4, c.MaxComboHits);
        }

        // ------------------------------------------------------------------ Drive and Super routes

        static ComboRunner Ren(int p1X, int p2X)
        {
            var sim = SimHarness.With(TestCharacters.Ren);
            sim.Place(p1X, p2X);
            return new ComboRunner(sim);
        }

        /// <summary>66 from a special-cancelable normal, then waits until the run can attack.</summary>
        static ComboRunner DriveRushCancel(ComboRunner c, int lead = 2)
        {
            c.Motion("656", InputBits.None)
             .WaitUntil(s => s.P1.ActionId == ActionId.DriveRush, 5, 30);
            int act = c.Sim.Rules.Config.CancelDriveRushActFrame;
            return c.WaitUntil(s => s.P1.ActionFrame >= act - lead, 6, 30);
        }

        static void JumpIn(ComboRunner c, InputBits button)
        {
            c.Tap(9).Hold(9, 3)
             .WaitUntil(s => s.P1.ActionId == ActionId.Jump && s.P1.VelY < 0 && s.P1.Y < Units.Cm(135), 9)
             .Tap(5, button)
             .WaitForHit(1)
             .WaitForLanding(2);
        }

        [Test]
        public void Combo2_JumpHP_StandMP_OverdriveCyclone_RisingFistH()
        {
            var c = Kaito(Units.Cm(-170), 0);
            JumpIn(c, InputBits.HP);
            c.Tap(5, InputBits.MP).WaitForHit(2)
             .Motion("214", InputBits.LK | InputBits.MK)
             .WaitForHit(3)
             .WaitForRecovery(3)
             .Motion("623", InputBits.HP)
             .WaitForHit(4)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(4, c.MaxComboHits);
        }

        /// <summary>Kaito 6 without the Storm Focus opener, and ending in SA1 straight from c.MP.</summary>
        [Test]
        public void Combo6_DoubleDriveRush_IntoSA1()
        {
            var c = Kaito(Units.Cm(-170), 0);
            c.Sim.P1.Super = c.Sim.Rules.Config.SuperBar;
            JumpIn(c, InputBits.HK);
            c.Tap(5, InputBits.MP).WaitForHit(2);
            DriveRushCancel(c);
            c.Tap(5, InputBits.MP).WaitForHit(3)
             .WaitForRecovery(2)
             .Tap(2, InputBits.MP).WaitForHit(4, 2);
            DriveRushCancel(c);
            c.Tap(5, InputBits.MP).WaitForHit(5)
             .WaitForRecovery(2)
             .Tap(2, InputBits.MP).WaitForHit(6, 2);
            int super = c.Sim.P1.Super;
            c.Motion("236236", InputBits.LP)
             .WaitForHit(7)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.GreaterOrEqual(c.MaxComboHits, 7);
            Assert.Less(c.Sim.P1.Super, super - c.Sim.Rules.Config.SuperBar + 1, "SA1 spent a bar");
            Assert.AreEqual(c.Sim.Rules.Config.DriveRushScalingPercent * c.Sim.Rules.Config.DriveRushScalingPercent / 100,
                c.Sim.P2.ComboMultiplier == 0 ? c.LastMultiplier : c.Sim.P2.ComboMultiplier, 1, "two Drive Rushes: 85% x 85%");
        }

        /// <summary>Kaito 7, with the crumple coming from armoring through a jab instead of a Punish Counter.</summary>
        [Test]
        public void Combo7_DriveImpactCrumple_CrouchMP_OverdriveCyclone_RisingFist()
        {
            var sim = SimHarness.With(TestCharacters.Kaito);
            sim.Place(-Units.Cm(30), Units.Cm(30));
            for (int i = 0; i < 40 && sim.P2.ActionId != ActionId.Crumple; i++)
                sim.Step(sim.P1Dir(5, i == 0 ? InputBits.HP | InputBits.HK : InputBits.None), sim.P2Dir(5, i == 2 ? InputBits.LP : InputBits.None));
            Assert.AreEqual(ActionId.Crumple, sim.P2.ActionId, "Drive Impact crumples after armor");

            var c = new ComboRunner(sim);
            c.WaitUntil(s => !s.P1.InMove || s.Data.P1.MoveFor(s.P1.Action).Total - s.P1.ActionFrame <= 2, 5, 60)
             .Tap(2, InputBits.MP).WaitForHit(2, 2)
             .Motion("214", InputBits.LK | InputBits.MK)
             .WaitForHit(3)
             .WaitForRecovery(3)
             .Motion("623", InputBits.HP)
             .WaitForHit(4)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(4, c.MaxComboHits);
        }

        /// <summary>Ren 4 with SA1 in place of SA2: c.HP super-cancelled.</summary>
        [Test]
        public void Ren_Combo4_CrouchHP_IntoSA1()
        {
            var c = Ren(-Units.Cm(35), Units.Cm(35));
            c.Sim.P1.Super = c.Sim.Rules.Config.SuperBar;
            c.Tap(2, InputBits.HP).WaitForHit(1, 2)
             .Motion("214214", InputBits.LK)
             .WaitForHit(2)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(5, c.MaxComboHits, "c.HP plus four SA1 hits");
        }

        /// <summary>Ren 5 with the Thunder Step follow-up replaced by Cyclone Kick (L).</summary>
        [Test]
        public void Ren_Combo5_Corner_DriveImpactWallSplat_StandHP_CycloneL_RisingFistM()
        {
            var sim = SimHarness.With(TestCharacters.Ren);
            int wall = CornerX(sim);
            sim.Place(wall - Units.Cm(70), wall);
            var c = new ComboRunner(sim);
            c.Tap(5, InputBits.HP | InputBits.HK)
             .WaitUntil(s => s.P2.ActionId == ActionId.WallSplat, 5, 60)
             .WaitUntil(s => !s.P1.InMove, 5, 90)
             .Tap(5, InputBits.HP).WaitForHit(2)
             .Motion("214", InputBits.LK)
             .WaitForHit(3)
             .WaitForRecovery(3)
             .Motion("623", InputBits.MP)
             .WaitForHit(4)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(4, c.MaxComboHits);
        }

        /// <summary>Ren 7 with the Quick Run ending replaced by Cyclone Kick (L) into Rising Fist.</summary>
        [Test]
        public void Ren_Combo7_DriveRushCarry()
        {
            var c = Ren(-Units.Cm(35), Units.Cm(35));
            c.Tap(2, InputBits.LK).WaitForHit(1, 2)
             .Tap(5, InputBits.LP).WaitForHit(2);
            DriveRushCancel(c);
            c.Tap(2, InputBits.LP).WaitForHit(3, 2)
             .WaitForRecovery(2, 2)
             .Tap(2, InputBits.HP).WaitForHit(4, 2)
             .Motion("214", InputBits.LK)
             .WaitForHit(5)
             .WaitForRecovery(3)
             .Motion("623", InputBits.MP)
             .WaitForHit(6)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(6, c.MaxComboHits);
        }

        [Test]
        public void Ren_Combo10_PunishCounter_StandMP_CrouchHP_CycloneL_RisingFistM()
        {
            var c = Ren(-Units.Cm(35), Units.Cm(35));
            // Ren's opponent whiffed a Drive Parry: its recovery is a Punish Counter state.
            c.Sim.P2.Start(ActionId.ParryRecovery);
            c.Sim.P2.Stun = (short)c.Sim.Rules.Config.ParryRecoveryFrames;
            c.Tap(5, InputBits.MP).WaitForHit(1)
             .WaitForRecovery(2, 2)
             .Tap(2, InputBits.HP).WaitForHit(2, 2)
             .Motion("214", InputBits.LK)
             .WaitForHit(3)
             .WaitForRecovery(3)
             .Motion("623", InputBits.MP)
             .WaitForHit(4)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(4, c.MaxComboHits);
        }

        [Test]
        public void KaitoVsRen_EachSideUsesItsOwnMoveTable()
        {
            var sim = new SimHarness(null, TestCharacters.Kaito, TestCharacters.Ren);
            // Same input (236LK), different moves: Kaito's Spear Kick vs Ren's Thunder Step.
            Assert.AreEqual(14, sim.Data.P1.Moves[sim.MoveIndex(0, "236LK")].Startup);
            Assert.AreEqual(12, sim.Data.P2.Moves[sim.MoveIndex(1, "236LK")].Startup);
            Assert.AreNotEqual(sim.Data.P1.Checksum, sim.Data.P2.Checksum);
        }
    }
}
