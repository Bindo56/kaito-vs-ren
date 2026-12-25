using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The paint in slow motion and in the camera shots of a hit.</summary>
    public class VfxShotTests
    {
        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));
        static readonly string[] SuperHits = { VfxIds.KaitoSuperHit, VfxIds.RenSuperHit };
        GameObject _root;

        [SetUp] public void SetUp() => _root = new GameObject("Shots");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        /// <summary>A clock of its own would let paint run on at full speed while the fighters are slow.</summary>
        [Test]
        public void NoEffect_HasAClockOfItsOwn()
        {
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles("Assets/_Project/Art/VFX/Shaders").Where(f => f.EndsWith(".shader") || f.EndsWith(".hlsl")))
                if (Regex.IsMatch(File.ReadAllText(file), @"\b(_Time|_SinTime|_CosTime|_TimeParameters|unity_DeltaTime)\b")) wrong.Add(file);
            foreach (string file in Directory.GetFiles("Assets/_Project/Scripts/View/Vfx", "*.cs", SearchOption.AllDirectories).Where(f => !f.EndsWith("PaintPace.cs")))
                if (Regex.IsMatch(File.ReadAllText(file), @"\bTime\.(time|deltaTime|unscaled\w+|realtime\w+)\b")) wrong.Add(file);
            foreach (var entry in Library.Entries)
                foreach (var ps in entry.prefab.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.main.useUnscaledTime) wrong.Add($"{entry.id}: {ps.name}");
            CollectionAssert.IsEmpty(wrong);
        }

        [Test]
        public void Drawings_AreHeldAsPaintedAtFullSpeed_AndNeverStandStillInSlowMotion([Values(2, 3, 4)] int hold, [Values(0.2f, 0.28f, 0.45f, 0.7f, 1f)] float speed)
        {
            Assert.AreEqual(hold, PaintPace.Hold(hold, 1f));
            float pictures = PaintPace.Hold(hold, speed) / speed;
            Assert.LessOrEqual(pictures, 9f, "pictures for which a drawing stands still");
            Assert.GreaterOrEqual(pictures, hold * 0.99f, "never faster than at full speed");
        }

        static readonly Vector2[] Shots = { new Vector2(24f, -11f), new Vector2(-32f, -5f), new Vector2(27f, -15f), new Vector2(-27f, -15f), new Vector2(50f, 20f) };

        /// <summary>Paint that hangs on a point is seen from every shot as it is in the fight view: round that point, facing the picture and behind it.</summary>
        [Test]
        public void HangingPaint_LooksTheSameFromEveryShot([ValueSource(nameof(Shots))] Vector2 shot)
        {
            var fx = Object.Instantiate(Library.Get(VfxIds.KaitoKiHit), _root.transform);
            fx.transform.position = new Vector3(3f, 1.4f, 0f);
            var part = fx.GetComponentsInChildren<VfxPaintPart>(true).First(p => p.pinned);
            Vector3 pin = part.Pin.Value;
            var turn = Quaternion.Euler(shot.y, shot.x, 0f);
            Vector3 eye = pin + turn * new Vector3(0.2f, 0.1f, -3f), level = pin + new Vector3(0.2f, 0.1f, -3f);
            foreach (var off in new[] { Vector3.zero, new Vector3(0.6f, 0.3f, 0f), new Vector3(-0.5f, 0.4f, 0f) })
            {
                Vector3 seen = Quaternion.Inverse(turn) * (part.AsDrawn(pin + off, eye, turn * Vector3.forward) - eye), side = part.AsDrawn(pin + off, level) - level;
                Assert.AreEqual(side.x, seen.x, 0.001f);
                Assert.AreEqual(side.y, seen.y, 0.001f);
                Assert.AreEqual(side.z, seen.z, 0.001f);
            }
            Vector3 behind = Quaternion.Inverse(turn) * (part.AsDrawn(pin + Vector3.forward * 0.8f, eye, turn * Vector3.forward) - eye);
            Assert.GreaterOrEqual(behind.z, 3.79f, "it stays behind the fighters");
            Assert.AreEqual(-0.2f / 3f, behind.x / behind.z, 0.001f, "and behind the point it hangs on");
        }

        [Test]
        public void SuperHit_BreaksOutWithTheSlowMotion_AndIsMoreThanAnUsualHit([ValueSource(nameof(SuperHits))] string id)
        {
            var fx = Library.Get(id);
            Assert.AreEqual(EventPlayer.SuperReleaseFrame, fx.Open.y);
            var burst = fx.GetComponentsInChildren<VfxPaintPart>(true).Single(p => p.name.EndsWith("_Splash"));
            Assert.AreEqual(EventPlayer.SuperReleaseFrame, burst.from);
            Assert.GreaterOrEqual(burst.to - burst.from, 24f, "frames of the fight, enough for the slow motion");
            var usual = Library.Get(id == VfxIds.KaitoSuperHit ? VfxIds.KaitoKiHit : VfxIds.RenFlameHit).GetComponentsInChildren<VfxPaintPart>(true).Single(p => p.name.EndsWith("_Splash"));
            Assert.GreaterOrEqual(burst.transform.localScale.y, usual.transform.localScale.y * 1.35f);
            Assert.LessOrEqual(fx.GetComponentsInChildren<VfxPaintPart>(true).Length, 5, "few layers at once");
        }

        [Test]
        public void RisingTrail_IsDrawnAnewForEveryBlow()
        {
            var trail = Object.Instantiate(Library.Get(VfxIds.KaitoHeavenlyFist), _root.transform).GetComponent<VfxTrail>();
            trail.Begin(1f, 1f);
            float frame = trail.from;
            void To(float from, float to, int pictures)
            {
                for (int i = 1; i <= pictures; i++)
                {
                    var tip = new Vector3(0.4f, Mathf.Lerp(from, to, i / (float)pictures), 0f);
                    trail.Follow(tip + Vector3.down * 0.5f, tip + Vector3.down * 0.25f, tip, frame, 9f, 1f / 60f);
                }
            }
            To(0.8f, 1.9f, 6);
            Assert.IsTrue(trail.Drawing);
            To(1.9f, 1f, 4);
            Assert.IsFalse(trail.Drawing, "the fist only comes back");
            Assert.AreEqual(1.9f, trail.Path[0].y, 0.05f, "and leaves what it has drawn");
            To(1f, 1.7f, 5);
            Assert.IsTrue(trail.Drawing);
            Assert.AreEqual(1.7f, trail.Path[0].y, 0.02f);
            for (int i = 1; i < 8; i++) Assert.Less(trail.Path[i].y, trail.Path[i - 1].y, $"point {i}");
        }

        /// <summary>The wind-up lay across the way up as a loop while the slow motion showed it.</summary>
        [Test]
        public void RisingTrail_DragsItsWindUpInAfterTheContact()
        {
            var trail = Object.Instantiate(Library.Get(VfxIds.KaitoRisingFist), _root.transform).GetComponent<VfxTrail>();
            trail.Begin(1f, 1f);
            void To(Vector2 a, Vector2 b, int pictures)
            {
                for (int i = 1; i <= pictures; i++)
                {
                    Vector3 tip = Vector2.Lerp(a, b, i / (float)pictures);
                    trail.Follow(tip + Vector3.down * 0.5f, tip + Vector3.down * 0.25f, tip, trail.from, 9f, 1f / 60f);
                }
            }
            Vector2 low = new Vector2(-0.8f, 0.7f), chin = new Vector2(0.5f, 1.5f), high = new Vector2(0.2f, 2.3f);
            To(low, chin, 5);
            float before = trail.Length;
            Assert.Greater(before, 1.3f);
            trail.Contact();
            To(chin, chin, 3);
            Assert.AreEqual(before, trail.Length, 0.001f, "it stands with the fighters in the pause");
            To(chin, high, 12);
            Assert.AreEqual(Vector2.Distance(chin, high) + 0.2f, trail.Length, 0.05f, "from the contact up to the fist");
        }
    }
}
