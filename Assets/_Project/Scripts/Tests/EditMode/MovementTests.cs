using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    public class MovementTests
    {
        SimHarness _sim;
        RulesConfig C => _sim.Rules.Config;

        [SetUp]
        public void SetUp() => _sim = new SimHarness();

        [Test]
        public void StartsStandingApart_FacingEachOther()
        {
            Assert.AreEqual(-C.StartDistance / 2, _sim.P1.X);
            Assert.AreEqual(C.StartDistance / 2, _sim.P2.X);
            Assert.AreEqual(1, _sim.P1.Facing);
            Assert.AreEqual(-1, _sim.P2.Facing);
        }

        [Test]
        public void WalkForward_MovesAtWalkSpeed()
        {
            int x0 = _sim.P1.X;
            _sim.Step(10, _sim.P1Dir(6));
            Assert.AreEqual(ActionId.WalkForward, _sim.P1.ActionId);
            Assert.AreEqual(x0 + 10 * C.WalkForwardSpeed, _sim.P1.X);
        }

        [Test]
        public void WalkBack_MovesAwayAtBackSpeed()
        {
            int x0 = _sim.P1.X;
            _sim.Step(10, _sim.P1Dir(4));
            Assert.AreEqual(ActionId.WalkBack, _sim.P1.ActionId);
            Assert.AreEqual(x0 - 10 * C.WalkBackSpeed, _sim.P1.X);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void HoldingAnyDown_Crouches_AndDoesNotMove(int numpad)
        {
            int x0 = _sim.P1.X;
            _sim.Step(5, _sim.P1Dir(numpad));
            Assert.AreEqual(ActionId.Crouch, _sim.P1.ActionId);
            Assert.AreEqual(x0, _sim.P1.X);
        }

        [Test]
        public void NeutralJump_PreJumpThenAirFramesThenLanding()
        {
            int x0 = _sim.P1.X;
            _sim.Step(_sim.P1Dir(8));
            Assert.AreEqual(ActionId.PreJump, _sim.P1.ActionId);

            _sim.Step(C.PreJumpFrames - 1);
            Assert.AreEqual(ActionId.PreJump, _sim.P1.ActionId, "still on the ground during pre-jump");
            Assert.IsFalse(_sim.P1.Airborne);

            int airTicks = 0, apex = 0;
            do
            {
                _sim.Step(InputFrame.Neutral);
                airTicks++;
                if (_sim.P1.Y > apex) apex = _sim.P1.Y;
            } while (_sim.P1.Airborne && airTicks < 200);

            Assert.AreEqual(C.JumpAirFrames, airTicks, "lands on the last air frame");
            Assert.AreEqual(ActionId.Landing, _sim.P1.ActionId);
            Assert.AreEqual(0, _sim.P1.Y);
            Assert.AreEqual(x0, _sim.P1.X, "neutral jump goes straight up");
            Assert.That(apex, Is.InRange(C.JumpHeight - Units.Cm(2), C.JumpHeight + Units.Cm(2)));

            _sim.Step(C.LandingFrames - 1);
            Assert.AreEqual(ActionId.Landing, _sim.P1.ActionId);
            _sim.Step(InputFrame.Neutral);
            Assert.AreEqual(ActionId.Stand, _sim.P1.ActionId, "actionable after the landing frames");
        }

        [Test]
        public void ForwardJump_CoversJumpDistance()
        {
            // Move P2 out of the way so the pushboxes do not interfere.
            _sim.P1.X = -Units.Cm(200);
            _sim.P2.X = Units.Cm(230);
            int x0 = _sim.P1.X;

            _sim.Step(_sim.P1Dir(9));
            _sim.Step(C.PreJumpFrames + C.JumpAirFrames);
            Assert.AreEqual(ActionId.Landing, _sim.P1.ActionId);
            Assert.AreEqual(x0 + C.JumpAirFrames * _sim.Rules.JumpForwardSpeed, _sim.P1.X,
                "horizontal speed applies on every air frame, the landing frame included");
        }

        [Test]
        public void JumpDirection_CanBeChangedDuringPreJump()
        {
            _sim.Step(_sim.P1Dir(8));
            _sim.Step(_sim.P1Dir(7));
            Assert.AreEqual(-1, _sim.P1.JumpDir);
            _sim.Step(C.PreJumpFrames, InputFrame.Neutral);
            Assert.IsTrue(_sim.P1.Airborne);
            Assert.Less(_sim.P1.VelX, 0, "back jump moves away from the opponent");
        }

        [Test]
        public void ForwardDash_TotalFramesAndDistance()
        {
            _sim.P2.X = _sim.P1.X + Units.Cm(400);
            int x0 = _sim.P1.X;

            _sim.Step(_sim.P1Dir(6));
            _sim.Step(_sim.P1Dir(5));
            _sim.Step(_sim.P1Dir(6));
            Assert.AreEqual(ActionId.DashForward, _sim.P1.ActionId);
            int dashStartX = _sim.P1.X - _sim.Rules.DashForwardSpeed;

            _sim.Step(C.DashForwardFrames - 1, InputFrame.Neutral);
            Assert.AreEqual(ActionId.DashForward, _sim.P1.ActionId, "dash lasts its full frame count");
            _sim.Step(InputFrame.Neutral);
            Assert.AreEqual(ActionId.Stand, _sim.P1.ActionId);
            Assert.AreEqual(dashStartX + C.DashForwardMoveFrames * _sim.Rules.DashForwardSpeed, _sim.P1.X);
            Assert.Greater(_sim.P1.X, x0);
        }

        [Test]
        public void BackDash_TotalFrames()
        {
            _sim.Step(_sim.P1Dir(4));
            _sim.Step(_sim.P1Dir(5));
            _sim.Step(_sim.P1Dir(4));
            Assert.AreEqual(ActionId.DashBack, _sim.P1.ActionId);
            _sim.Step(C.DashBackFrames - 1, InputFrame.Neutral);
            Assert.AreEqual(ActionId.DashBack, _sim.P1.ActionId);
            _sim.Step(InputFrame.Neutral);
            Assert.AreEqual(ActionId.Stand, _sim.P1.ActionId);
        }

        [Test]
        public void DashBufferedDuringLanding_ComesOutOnFirstActionableFrame()
        {
            _sim.P2.X = _sim.P1.X + Units.Cm(400);
            _sim.Step(_sim.P1Dir(8));
            _sim.Step(C.PreJumpFrames - 1 + C.JumpAirFrames, InputFrame.Neutral);
            Assert.AreEqual(ActionId.Landing, _sim.P1.ActionId);

            // Tap 66 during landing recovery; the dash waits in the buffer.
            _sim.Step(_sim.P1Dir(6));
            _sim.Step(_sim.P1Dir(5));
            Assert.AreEqual(ActionId.Landing, _sim.P1.ActionId);
            _sim.Step(_sim.P1Dir(6));
            Assert.AreEqual(ActionId.DashForward, _sim.P1.ActionId, "starts on the first frame after landing");
            Assert.AreEqual(Command.None, _sim.P1.Buffered, "the buffered command was used");
        }

        [Test]
        public void BufferedCommand_ExpiresAfterBufferWindow()
        {
            _sim.Step(_sim.P1Dir(8)); // pre-jump: not actionable for a dash
            _sim.Step(_sim.P1Dir(6));
            _sim.Step(_sim.P1Dir(5));
            _sim.Step(_sim.P1Dir(6));
            Assert.AreEqual(Command.DashForward, _sim.P1.Buffered);
            _sim.Step(C.InputBufferFrames, InputFrame.Neutral);
            Assert.AreEqual(Command.DashForward, _sim.P1.Buffered);
            _sim.Step(InputFrame.Neutral);
            Assert.AreEqual(Command.None, _sim.P1.Buffered);
        }
    }
}
