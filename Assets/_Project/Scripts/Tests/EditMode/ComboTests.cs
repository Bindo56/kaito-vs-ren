using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Reference combos from MoveReference (Kaito 1, 3, 12; Ren 2) must connect without a gap.</summary>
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
            int drive = c.P1.Drive;
            c.Tap(2, InputBits.LK).WaitForHit(1, 2)
             .Tap(2, InputBits.LP).WaitForHit(2, 2)
             .Tap(2).Tap(2, InputBits.LP).WaitForHit(3, 2)
             .Motion("214", InputBits.LK | InputBits.MK)
             .WaitForHit(4)
             .WaitForRecovery(3)
             .Motion("623", InputBits.HP)
             .WaitForHit(5)
             .Settle();

            Assert.IsFalse(c.Dropped, "combo dropped");
            Assert.AreEqual(5, c.MaxComboHits);
            Assert.AreEqual(drive - 20_000, c.P1.Drive, "Overdrive Cyclone costs two drive bars");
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
