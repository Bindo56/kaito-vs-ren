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
        /// <summary>A flat hand that carries the body off the floor bends as far as a real wrist goes, while it is this near the floor, in metres.</summary>
        const float MaxPlantedBend = 85f, Planted = 0.2f;
        /// <summary>Furthest the hand may roll about the forearm from one frame to the next, in degrees.</summary>
        const float MaxRoll = 45f;

        /// <summary>
        /// A closed fist, on its skin and in centimetres: every fingertip on the palm; the end of the thumb on the middle segments
        /// of the index and middle fingers (bone to skin, so half a finger away) and not underneath them; and nothing to look
        /// into from the thumb side deeper than the dent between two folded fingers.
        /// </summary>
        const float MaxTipToPalm = 1f, MaxThumb = 1.8f, MinThumbOver = -0.5f, MaxHole = 2.8f;
        /// <summary>The nearest any fingertip may be to the palm on a hand that is meant to be open.</summary>
        const float MinOpenTip = 2f;

        /// <summary>
        /// Clips a fighter is on guard in, or on the way back to it. After a hit the hands may give on the impact, but they are
        /// fists on straight wrists again from this clip frame on.
        /// </summary>
        const string OnGuard = "^(Idle|Crouch$|WalkForward|WalkBack|Block|Dash|PreJump|Jump|Landing|Hit)";
        const float MaxGuardBend = 10f;
        const int ClosedAfterHit = 11;

        struct Fist
        {
            public string Key, Phase;
            public int Frame;
            public bool Left;
            public float[] Tips;
            public float Thumb, ThumbOver, Hole;

            public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0} frame {1} {2}: tips {3}, thumb {4} over {5}, hole {6}",
                Key, Frame, Left ? "left" : "right", string.Join(" ", Tips), Thumb, ThumbOver, Hole);
        }

        struct Row
        {
            public string Key, Phase;
            public int Frame;
            public bool Left;
            public HandReview.Hand Hand;
            public Vector3 Wrist, Knuckle, Head;
            public float Heading;
        }

        readonly string _fighter;
        List<Row> _every, _strikes;
        List<Fist> _fists, _guards;

        public FistTests(string fighter) => _fighter = fighter;

        [OneTimeSetUp]
        public void Measure()
        {
            _every = Review("every=1");
            _strikes = Review("shape=1");
            _fists = Shapes();
            Review($"every=3 shape=1 only={OnGuard}");
            _guards = Shapes().Where(f => Regained(f.Key, f.Frame)).ToList();
        }

        static bool Regained(string key, int frame) => Regex.IsMatch(key, OnGuard) && (!key.StartsWith("Hit") || frame >= ClosedAfterHit);

        List<Fist> Shapes() => File.ReadAllLines($"Temp/Fists_{_fighter}/fists.csv").Skip(1).Select(l => l.Split(',')).Select(c =>
            {
                float F(int i) => float.Parse(c[i], CultureInfo.InvariantCulture);
                return new Fist
                {
                    Key = c[1], Frame = int.Parse(c[2]), Phase = c[3], Left = c[4] == "L",
                    Tips = new[] { F(5), F(6), F(7), F(8) }, Thumb = F(9), ThumbOver = F(10), Hole = F(11),
                };
            }).ToList();

        /// <summary>Strikes that hit with an open hand, or whose hands grab.</summary>
        bool IsOpenHanded(string key) => IsKiBlast(key) || Regex.IsMatch(key, "Throw|Parry");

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
                Wrist = V(c, 18),
                Heading = F(c[21]),
                Knuckle = V(c, 22),
                Head = V(c, 25),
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

        /// <summary>He stands in this pose for seconds beside his name: turned past upright, a fist looks wrung.</summary>
        [Test]
        public void KaitosWinPose_HoldsBothFistsUpright_OnStraightWrists()
        {
            if (_fighter != "Kaito") return;
            var held = _every.Where(r => r.Key == "Win" && r.Frame >= 40).ToList();
            Assert.Greater(held.Count, 20);
            foreach (var r in held)
            {
                Assert.Less(r.Hand.Bend, MaxFistBend, $"wrist, frame {r.Frame} {(r.Left ? "left" : "right")}");
                Assert.Greater(r.Hand.Thumb.y, 0.5f, $"thumb on top, frame {r.Frame} {(r.Left ? "left" : "right")}");
            }
        }

        /// <summary>Beaten and on one knee: loose hands that go on the way the forearms do, not hands that hang off bent wrists.</summary>
        [Test]
        public void OnTheKnee_BothWristsAreLoose_NotBent()
        {
            var held = _every.Where(r => r.Key == "Dazed" || r.Key == "DazedDrop").ToList();
            Assert.Greater(held.Count, 200);
            foreach (var r in held) Assert.Less(r.Hand.Bend, 42f, $"{r.Key} frame {r.Frame} {(r.Left ? "left" : "right")}");
        }

        [Test]
        public void OnGuard_AndAfterEveryHit_TheHandsAreClosedFists()
        {
            Assert.Greater(_guards.Select(f => f.Key).Distinct().Count(k => k.StartsWith("Hit")), 7);
            CollectionAssert.IsEmpty(_guards.Where(f => f.Tips.Max() > MaxTipToPalm || f.Hole > MaxHole).Select(f => f.ToString()));
        }

        [Test]
        public void OnGuard_AndAfterEveryHit_TheWristsAreStraight() =>
            CollectionAssert.IsEmpty(_every.Where(r => Regained(r.Key, r.Frame) && r.Hand.Bend > MaxGuardBend).Select(Name));

        /// <summary>The chin sits this far below the head bone on both fighters, in metres.</summary>
        const float ChinDrop = 0.03f;

        /// <summary>
        /// A boxer's guard: both fists upright, the rear one beside the chin, the lead one further forward and lower.
        /// The guard was lowered so that the rear fist no longer hides the mouth, which left it 2.5 cm above the lead one in
        /// the stance; these places are written in whole centimetres, so 1 is asked for here. What the height is there for is
        /// asked for directly: the chin lies between the rear wrist and its knuckles, with the fist close in front of it.
        /// </summary>
        [TestCase("Idle")]
        [TestCase("Crouch")]
        public void Guard_HoldsTheFistsUpright_RearByTheChin_LeadInFront(string key)
        {
            foreach (var frame in _every.Where(r => r.Key == key).GroupBy(r => r.Frame))
            {
                Row lead = frame.First(r => r.Left), rear = frame.First(r => !r.Left);
                Assert.Greater(lead.Hand.Knuckles.y, 0.7f, $"lead fist up, frame {frame.Key}");
                Assert.Greater(rear.Hand.Knuckles.y, 0.7f, $"rear fist up, frame {frame.Key}");
                Assert.Greater(rear.Wrist.y, lead.Wrist.y + 0.009f, $"rear fist higher, frame {frame.Key}");
                float chin = rear.Head.y - ChinDrop;
                Assert.Greater(rear.Knuckle.y, chin + 0.02f, $"rear knuckles above the chin, frame {frame.Key}");
                Assert.Less(rear.Wrist.y, chin, $"rear wrist below the chin, frame {frame.Key}");
                Assert.That(rear.Knuckle.z - rear.Head.z, Is.InRange(0.1f, 0.35f), $"rear fist close in front of the chin, frame {frame.Key}");
                Assert.Less(Mathf.Abs(rear.Knuckle.x - rear.Head.x), 0.2f, $"rear fist beside the chin, frame {frame.Key}");
                Assert.Greater(lead.Wrist.z, rear.Wrist.z + 0.1f, $"lead fist further forward, frame {frame.Key}");
            }
        }

        [Test]
        public void EveryStrikeHasFistsToCheck() =>
            Assert.GreaterOrEqual(_fists.Where(f => f.Phase == "contact" && !IsOpenHanded(f.Key)).Select(f => f.Key).Distinct().Count(), 28);

        [Test]
        public void ClosedFists_HaveEveryFingertipOnThePalm_AndNoHole()
        {
            var closed = _fists.Where(f => !IsOpenHanded(f.Key) && (f.Phase == "contact" || f.Key == "Idle" || f.Key == "Crouch"));
            CollectionAssert.IsEmpty(closed.Where(f => f.Tips.Max() > MaxTipToPalm || f.Hole > MaxHole).Select(f => f.ToString()));
        }

        [Test]
        public void ClosedFists_LockTheThumbOverTheFingers()
        {
            var closed = _fists.Where(f => !IsOpenHanded(f.Key) && (f.Phase == "contact" || f.Key == "Idle" || f.Key == "Crouch"));
            CollectionAssert.IsEmpty(closed.Where(f => f.Thumb > MaxThumb || f.ThumbOver < MinThumbOver).Select(f => f.ToString()));
        }

        [Test]
        public void OpenHands_StayOpen()
        {
            var open = _fists.Where(f => IsKiBlast(f.Key) && f.Phase == "contact" || f.Key == "Parry").ToList();
            Assert.Greater(open.Count, 0);
            CollectionAssert.IsEmpty(open.Where(f => f.Tips.Min() < MinOpenTip).Select(f => f.ToString()));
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
            CollectionAssert.IsEmpty(_every.Where(r => !IsKiBlast(r.Key) && r.Hand.Bend > (r.Key.StartsWith("Knockdown") && r.Wrist.y < Planted ? MaxPlantedBend : MaxOpenBend)).Select(Name));

        /// <summary>
        /// Crossfades mix these values, so an arm that ends most of a turn (4) away from the stance spins on the way back to
        /// it although both poses look alike.
        /// </summary>
        [Test]
        public void Arms_EndEveryClip_WithoutATurnToUnwind()
        {
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<ConceptHaus.Fighting.View.FighterAnimationSet>(AnimationSetGenerator.PathFor(_fighter));
            Assert.IsTrue(set.TryGet("Idle", out var idle));
            var bad = new List<string>();
            foreach (var e in set.entries.Where(e => e.clip != null))
            foreach (string arm in new[] { "Left Arm", "Left Forearm", "Right Arm", "Right Forearm" })
            {
                var binding = UnityEditor.EditorCurveBinding.FloatCurve("", typeof(Animator), arm + " Twist In-Out");
                var curve = UnityEditor.AnimationUtility.GetEditorCurve(e.clip, binding);
                if (curve == null) continue;
                float off = curve.Evaluate(e.clip.length) - UnityEditor.AnimationUtility.GetEditorCurve(idle.clip, binding).Evaluate(0f);
                if (Mathf.Abs(off) > 2f) bad.Add($"{e.key} {arm}: {off:0.0} at the end");
            }
            CollectionAssert.IsEmpty(bad);
        }

        [Test]
        public void Forearms_NeverFlipOver_BetweenTwoFrames()
        {
            var bad = new List<string>();
            foreach (var hand in _every.Where(r => !IsKiBlast(r.Key) && r.Key != "Win").GroupBy(r => (r.Key, r.Left)))
            {
                var rows = hand.OrderBy(r => r.Frame).ToList();
                for (int i = 1; i < rows.Count; i++)
                {
                    // a spinning body takes its arms along, so a flip is one that shows both in the world and on the body
                    float Roll(Quaternion body)
                    {
                        Vector3 from = body * rows[i - 1].Hand.Forearm, to = rows[i].Hand.Forearm;
                        Vector3 carried = Quaternion.FromToRotation(from, to) * (body * rows[i - 1].Hand.Thumb);
                        return Vector3.Angle(Vector3.ProjectOnPlane(carried, to), Vector3.ProjectOnPlane(rows[i].Hand.Thumb, to));
                    }
                    float spun = Mathf.DeltaAngle(rows[i - 1].Heading, rows[i].Heading);
                    float roll = Mathf.Min(Roll(Quaternion.identity), Roll(Quaternion.AngleAxis(spun, Vector3.up)));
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
