using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    public class InputFrameTests
    {
        [TestCase(InputBits.None, 1, 5)]
        [TestCase(InputBits.Right, 1, 6)]
        [TestCase(InputBits.Right, -1, 4)]
        [TestCase(InputBits.Left, -1, 6)]
        [TestCase(InputBits.Down | InputBits.Right, 1, 3)]
        [TestCase(InputBits.Down | InputBits.Left, 1, 1)]
        [TestCase(InputBits.Up | InputBits.Left, 1, 7)]
        [TestCase(InputBits.Up | InputBits.Right, -1, 7)]
        [TestCase(InputBits.Up, 1, 8)]
        [TestCase(InputBits.Down, -1, 2)]
        public void Numpad_IsRelativeToFacing(InputBits bits, int facing, int expected)
        {
            Assert.AreEqual(expected, new InputFrame(bits).Numpad(facing));
        }

        [Test]
        public void FromNumpad_RoundTrips_ForBothFacings()
        {
            for (int facing = -1; facing <= 1; facing += 2)
                for (int n = 1; n <= 9; n++)
                    Assert.AreEqual(n, InputFrame.FromNumpad(n, facing).Numpad(facing), $"numpad {n}, facing {facing}");
        }

        [Test]
        public void Socd_LeftPlusRight_IsNeutral()
        {
            var f = InputFrame.Clean(InputBits.Left | InputBits.Right | InputBits.LP);
            Assert.IsFalse(f.Any(InputBits.Left | InputBits.Right));
            Assert.IsTrue(f.Has(InputBits.LP));
        }

        [Test]
        public void Socd_UpPlusDown_IsUp()
        {
            var f = InputFrame.Clean(InputBits.Up | InputBits.Down);
            Assert.IsTrue(f.Has(InputBits.Up));
            Assert.IsFalse(f.Has(InputBits.Down));
        }

        [Test]
        public void History_PressedEdges_ComeFromStoredFrames()
        {
            var h = new InputHistory();
            h.Push(new InputFrame(InputBits.None));
            h.Push(new InputFrame(InputBits.LP));
            h.Push(new InputFrame(InputBits.LP));
            Assert.IsFalse(h.Pressed(InputBits.LP, 0), "held, not a new press");
            Assert.IsTrue(h.Pressed(InputBits.LP, 1), "pressed one frame ago");
            Assert.IsTrue(h.Held(InputBits.LP));
        }

        [Test]
        public void History_KeepsOnlyTheLast32Frames()
        {
            var h = new InputHistory();
            for (int i = 0; i < 40; i++) h.Push(new InputFrame((ushort)i));
            Assert.AreEqual(InputHistory.Capacity, h.Count);
            Assert.AreEqual(39, h.Get(0).Bits);
            Assert.AreEqual(8, h.Get(31).Bits);
            Assert.AreEqual(0, h.Get(32).Bits, "older than the history reads as neutral");
        }
    }
}
