using ConceptHaus.Fighting.Sim;
using NUnit.Framework;
using static ConceptHaus.Fighting.Tests.HistoryBuilder;

namespace ConceptHaus.Fighting.Tests
{
    public class MotionParserTests
    {
        static Motion Special(string digits, int facing = 1)
        {
            var h = FromNumpad(digits, facing);
            return MotionParser.DetectSpecial(ref h, facing);
        }

        static Motion Dash(string digits, int facing = 1)
        {
            var h = FromNumpad(digits, facing);
            return MotionParser.DetectDash(ref h, facing);
        }

        [TestCase("5236", Motion.QuarterCircleForward)]
        [TestCase("52223336", Motion.QuarterCircleForward)]
        [TestCase("5214", Motion.QuarterCircleBack)]
        [TestCase("5623", Motion.DragonPunch)]
        [TestCase("56323", Motion.DragonPunch)]
        [TestCase("5323", Motion.DragonPunch)]
        [TestCase("52552", Motion.DownDown)]
        [TestCase("5236236", Motion.DoubleQuarterForward)]
        [TestCase("5214214", Motion.DoubleQuarterBack)]
        public void Recognises(string input, Motion expected)
        {
            Assert.AreEqual(expected, Special(input));
        }

        [Test]
        public void Mirrors_WhenFacingLeft()
        {
            // The same physical stick motion: for a fighter facing left, 236 is down, down-left, left.
            var h = new InputHistory();
            h.Push(new InputFrame(InputBits.None));
            h.Push(new InputFrame(InputBits.Down));
            h.Push(new InputFrame(InputBits.Down | InputBits.Left));
            h.Push(new InputFrame(InputBits.Left));
            Assert.AreEqual(Motion.QuarterCircleForward, MotionParser.DetectSpecial(ref h, -1));
            Assert.AreEqual(Motion.QuarterCircleBack, MotionParser.DetectSpecial(ref h, +1));
        }

        [Test]
        public void ButtonWithinEightFrames_AfterMotion_StillCounts()
        {
            Assert.AreEqual(Motion.QuarterCircleForward, Special("5236" + Hold('5', 8)));
        }

        [Test]
        public void ButtonTooLateAfterMotion_DoesNotCount()
        {
            Assert.AreEqual(Motion.None, Special("5236" + Hold('5', 9)));
        }

        [Test]
        public void MotionSpreadPastWindow_DoesNotCount()
        {
            // 2 ... (11 frames of 3) ... 6: first to last step spans 13 frames, window is 12.
            Assert.AreEqual(Motion.None, Special("52" + Hold('3', 12) + "6"));
            Assert.AreEqual(Motion.QuarterCircleForward, Special("52" + Hold('3', 10) + "6"));
        }

        [Test]
        public void Priority_SuperBeatsSpecial_AndDpBeatsQuarterCircle()
        {
            Assert.AreEqual(Motion.DoubleQuarterForward, Special("5236236"));
            Assert.AreEqual(Motion.DragonPunch, Special("56236"), "6236 reads as 623, like the reference game");
        }

        [TestCase("5555")]
        [TestCase("66666666")]
        [TestCase("44444444")]
        [TestCase("5669999")]
        [TestCase("5777")]
        [TestCase("2222222")]
        [TestCase("55566655")]
        [TestCase("1111444")]
        public void WalkingJumpingAndCrouching_GiveNoMotion(string input)
        {
            Assert.AreEqual(Motion.None, Special(input));
            Assert.AreEqual(Motion.None, Dash(input));
        }

        [Test]
        public void HoldingDown_IsNotDownDown()
        {
            Assert.AreEqual(Motion.None, Special("5" + Hold('2', 10)));
        }

        [TestCase("5656", Motion.DashForward)]
        [TestCase("54554", Motion.DashBack)]
        [TestCase("56" + "55555555" + "6", Motion.DashForward)]
        public void Dashes(string input, Motion expected)
        {
            Assert.AreEqual(expected, Dash(input));
        }

        [Test]
        public void Dash_TapsTooFarApart_DoNotDash()
        {
            Assert.AreEqual(Motion.None, Dash("56" + Hold('5', 10) + "6"));
        }

        [Test]
        public void Dash_FiresOnce_NotEveryFrameItIsHeld()
        {
            Assert.AreEqual(Motion.DashForward, Dash("5656"));
            Assert.AreEqual(Motion.None, Dash("56566"));
        }
    }
}
