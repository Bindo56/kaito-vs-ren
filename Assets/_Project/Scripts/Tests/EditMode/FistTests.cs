using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Editor;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Fists as the game draws them, on both fighters: the wrist straight behind the knuckles, the knuckles and the palm facing
    /// the way the punch needs, and no forearm flipping over between two frames.
    /// Directions are in the fighter's own space: x to the right, y up, z towards the opponent.
    /// </summary>
    [TestFixture("Kaito")]
    [TestFixture("Ren")]
    public class FistTests
    {
        /// <summary>Straightest a wrist has to be on a closed fist, and on a hand that is open or loose, in degrees.</summary>
        const float MaxFistBend = 12f, MaxOpenBend = 50f;
        /// <summary>Furthest the hand may roll about the forearm from one frame to the next, in degrees.</summary>
        const float MaxRoll = 45f;

        struct Row
        {
            public string Key, Phase;
            public int Frame;
            public bool Left;
            public HandReview.Hand Hand;
        }

        readonly string _fighter;
        List<Row> _every, _strikes;

        public FistTests(string fighter) => _fighter = fighter;

        [OneTimeSetUp]
        public void Measure()
        {
            _every = Review("every=1");
            _strikes = Review("");
        }

        List<Row> Review(string options)
        {
            string dir = $"Temp/Fists_{_fighter}";
            HandReview.Run($"out={dir} fighters={_fighter} {options}");
            float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            Vector3 V(string[] c, int i) => new Vector3(F(c[i + 2]), F(c[i + 1]), F(c[i])); // written forward, up, right
            return File.ReadAllLines(Path.Combine(dir, "hands.csv")).Skip(1).Select(l => l.Split(',')).Select(c => new Row
            {
                Key = c[1], Frame = int.Parse(c[2]), Phase = c[3], Left = c[4] == "L",
                Hand = new HandReview.Hand { Knuckles = V(c, 6), Thumb = V(c, 9), Palm = V(c, 12), Forearm = V(c, 15) },
            }).ToList();
        }

        /// <summary>Both palms push the ball out, so these wrists are meant to bend.</summary>
        bool IsKiBlast(string key) => Regex.IsMatch(key, "^236.?P$") || key == "SA1" && _fighter == "Kaito";

        Row Contact(string key, bool left) => _strikes.First(r => r.Key == key && r.Left == left && r.Phase == "contact");

        [TestCase("5LP", true)]
        [TestCase("5MP", false)]
        [TestCase("5HP", false)]
        [TestCase("2LP", true)]
        [TestCase("2MP", false)]
        [TestCase("j.LP", true)]
        [TestCase("j.MP", false)]
        [TestCase("j.HP", false)]
        [TestCase("DI", false)]
        public void Straight_LandsOnTheKnuckles_PalmDown(string key, bool left)
        {
            var h = Contact(key, left).Hand;
            Assert.Less(h.Bend, MaxFistBend, "wrist");
            Assert.Greater(h.Knuckles.z, 0.7f, "knuckles towards the opponent");
            Assert.Less(h.Palm.y, -0.7f, "palm down");
            Assert.Greater(h.Thumb.x * (left ? 1f : -1f), 0.9f, "thumb side inward");
        }

        [TestCase("2HP")]
        [TestCase("623LP")]
        [TestCase("623MP")]
        [TestCase("623HP")]
        [TestCase("623PP")]
        public void Uppercut_RisesWithThePalmTowardsThePuncher(string key)
        {
            foreach (var r in _strikes.Where(r => r.Key == key && !r.Left && (r.Phase == "contact" || r.Phase == "active")))
            {
                Assert.Less(r.Hand.Bend, MaxFistBend, $"wrist, frame {r.Frame}");
                Assert.Greater(r.Hand.Knuckles.y, 0.5f, $"knuckles up, frame {r.Frame}");
                Assert.Less(r.Hand.Palm.z, -0.5f, $"palm back, frame {r.Frame}");
            }
        }

        [Test]
        public void Wrists_StayStraight_InEveryStrike()
        {
            var bad = _strikes.Where(r => r.Phase == "contact" && Regex.IsMatch(r.Key, "^[25j]|^623|^214|^236|^DI$|^S|^C") && !r.Key.Contains("Crouch"))
                .Where(r => !IsKiBlast(r.Key) && r.Hand.Bend > MaxFistBend).Select(Name);
            CollectionAssert.IsEmpty(bad);
        }

        [Test]
        public void Wrists_NeverKink_OnAnyFrameOfAnyClip() =>
            CollectionAssert.IsEmpty(_every.Where(r => !IsKiBlast(r.Key) && r.Hand.Bend > MaxOpenBend).Select(Name));

        [Test]
        public void Forearms_NeverFlipOver_BetweenTwoFrames()
        {
            var bad = new List<string>();
            foreach (var hand in _every.Where(r => !IsKiBlast(r.Key) && r.Key != "Win").GroupBy(r => (r.Key, r.Left)))
            {
                var rows = hand.OrderBy(r => r.Frame).ToList();
                for (int i = 1; i < rows.Count; i++)
                {
                    Vector3 from = rows[i - 1].Hand.Forearm, to = rows[i].Hand.Forearm;
                    Vector3 carried = Quaternion.FromToRotation(from, to) * rows[i - 1].Hand.Thumb;
                    float roll = Vector3.Angle(Vector3.ProjectOnPlane(carried, to), Vector3.ProjectOnPlane(rows[i].Hand.Thumb, to));
                    if (roll > MaxRoll) bad.Add($"{Name(rows[i])}: {roll:0} degrees");
                }
            }
            CollectionAssert.IsEmpty(bad);
        }

        [TestCase("236LP")]
        [TestCase("236MP")]
        [TestCase("236HP")]
        [TestCase("236PP")]
        public void KiBlast_KeepsItsHands_RightUpLeftDownPalmsForward(string key)
        {
            var right = Contact(key, false).Hand;
            var left = Contact(key, true).Hand;
            Assert.Greater(right.Palm.z, 0.95f);
            Assert.Greater(left.Palm.z, 0.95f);
            Assert.Greater(right.Knuckles.y, 0.9f, "right fingers up");
            Assert.Less(left.Knuckles.y, -0.9f, "left fingers down");
        }

        static string Name(Row r) => $"{r.Key} frame {r.Frame} {(r.Left ? "left" : "right")}, wrist {r.Hand.Bend:0}";
    }
}
