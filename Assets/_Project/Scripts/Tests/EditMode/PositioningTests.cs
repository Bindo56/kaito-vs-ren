using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    public class PositioningTests
    {
        SimHarness _sim;
        RulesConfig C => _sim.Rules.Config;
        int WallX => C.StageHalfWidth - C.StandPushHalfWidth;

        [SetUp]
        public void SetUp() => _sim = new SimHarness();

        static InputFrame Hold(int numpad, int facing) => InputFrame.FromNumpad(numpad, facing);

        [Test]
        public void WalkingIntoOpponent_PushesThemBack_PushboxesNeverOverlap()
        {
            for (int i = 0; i < 120; i++)
            {
                _sim.Step(Hold(6, 1), InputFrame.Neutral);
                var a = Positioning.Pushbox(_sim.P1, C);
                var b = Positioning.Pushbox(_sim.P2, C);
                Assert.IsFalse(a.Overlaps(b), $"overlap at frame {_sim.State.Frame}");
            }
            Assert.Greater(_sim.P2.X, C.StartDistance / 2, "P2 was pushed toward its wall");
        }

        [Test]
        public void Walls_StopFighters_AtStageEdge()
        {
            _sim.P1.X = -Units.Cm(600);
            _sim.P2.X = -Units.Cm(400);
            _sim.Step(120, Hold(4, 1), InputFrame.Neutral);
            Assert.AreEqual(-WallX, _sim.P1.X);

            _sim.P1.X = Units.Cm(400);
            _sim.P2.X = Units.Cm(600);
            _sim.Step(InputFrame.Neutral); // turn to face each other
            _sim.Step(120, InputFrame.Neutral, Hold(4, -1));
            Assert.AreEqual(WallX, _sim.P2.X);
        }

        [Test]
        public void CorneredFighter_DoesNotMove_AttackerTakesWholePush()
        {
            _sim.P2.X = WallX;
            _sim.P1.X = WallX - 2 * C.StandPushHalfWidth - Units.Cm(1);
            _sim.Step(30, Hold(6, 1), InputFrame.Neutral);
            Assert.AreEqual(WallX, _sim.P2.X);
            Assert.AreEqual(WallX - 2 * C.StandPushHalfWidth, _sim.P1.X);
        }

        [Test]
        public void MaxSeparation_StopsWalkingAway()
        {
            _sim.Step(400, Hold(4, 1), InputFrame.Neutral);
            Assert.LessOrEqual(_sim.P2.X - _sim.P1.X, C.MaxSeparation);
            Assert.AreEqual(C.StartDistance / 2, _sim.P2.X, "the opponent is not dragged");
        }

        [Test]
        public void JumpingOverOpponent_SwitchesSides_AndFacingAfterLanding()
        {
            // Close range forward jump crosses over P2.
            _sim.P1.X = -Units.Cm(60);
            _sim.P2.X = Units.Cm(20);
            _sim.Step(Hold(9, 1), InputFrame.Neutral);
            _sim.Step(C.PreJumpFrames + C.JumpAirFrames + 1, InputFrame.Neutral, InputFrame.Neutral);

            Assert.IsFalse(_sim.P1.Airborne);
            Assert.Greater(_sim.P1.X, _sim.P2.X, "P1 landed on the other side");
            Assert.AreEqual(-1, _sim.P1.Facing);
            Assert.AreEqual(1, _sim.P2.Facing);
        }

        [Test]
        public void FacingIsLockedInTheAir()
        {
            _sim.P1.X = -Units.Cm(60);
            _sim.P2.X = Units.Cm(20);
            _sim.Step(Hold(9, 1), InputFrame.Neutral);
            for (int i = 0; i < C.PreJumpFrames + C.JumpAirFrames - 1; i++)
            {
                _sim.Step(InputFrame.Neutral);
                if (_sim.P1.Airborne) Assert.AreEqual(1, _sim.P1.Facing, $"turned mid-air on frame {_sim.State.Frame}");
            }
        }

        [Test]
        public void LandingOnCorneredOpponent_IsPushedToCentreSide()
        {
            _sim.P2.X = WallX;
            _sim.P1.X = WallX - Units.Cm(140);
            _sim.Step(Hold(9, 1), InputFrame.Neutral);
            _sim.Step(C.PreJumpFrames + C.JumpAirFrames + 2, InputFrame.Neutral, InputFrame.Neutral);

            Assert.IsFalse(_sim.P1.Airborne);
            Assert.Less(_sim.P1.X, _sim.P2.X, "cannot land behind a cornered opponent");
            Assert.IsFalse(Positioning.Pushbox(_sim.P1, C).Overlaps(Positioning.Pushbox(_sim.P2, C)));
        }
    }
}
