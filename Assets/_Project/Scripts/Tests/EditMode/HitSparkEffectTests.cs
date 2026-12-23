using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The painted hit sparks stay behind the fighters, inside the picture, short, and never pile up.</summary>
    public class HitSparkEffectTests
    {
        const float Wall = 7.5f, Corner = 7.2f, Fps = 60f;
        GameObject _root;
        FightCamera _view;
        Transform _attacker, _victim;

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Sparks");
            _attacker = Child("Attacker");
            _victim = Child("Victim");
            var cam = Child("Camera").gameObject.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.aspect = 16f / 9f;
            _view = cam.gameObject.AddComponent<FightCamera>();
            _view.SetTargets(_attacker, _victim);
            _view.SetStageLimits(-Wall, Wall);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        Transform Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            return go.transform;
        }

        VfxEffect Spawn(string id, Vector3 at, bool left)
        {
            var fx = Object.Instantiate(Library.Get(id), _root.transform);
            fx.transform.position = at;
            fx.SetFacing(left);
            return fx;
        }

        static VfxPaintPart[] Parts(VfxEffect fx) => fx.GetComponentsInChildren<VfxPaintPart>(true);

        [Test]
        public void Paint_StandsBehindBothFighters([Values(false, true)] bool left, [Values(VfxIds.HitLight, VfxIds.HitMedium, VfxIds.HitHeavy, VfxIds.HitCounter,
            VfxIds.HitPunish, VfxIds.Block, VfxIds.ThrowTech, VfxIds.ProjectileClash, VfxIds.DriveRushHit)] string id)
        {
            var parts = Parts(Spawn(id, Vector3.up * 1.2f, left));
            Assert.IsNotEmpty(parts);
            foreach (var part in parts.Where(p => p.fit != VfxPaintPart.FitTo.Floor))
            {
                Assert.IsTrue(part.pinned, part.name + " would drift off the contact point near the edge of the picture");
                Assert.Greater(part.transform.position.z, 0.2f, part.name);
            }
        }

        [Test]
        public void FirstFrames_ShowOnlyTheSmallStar([Values(VfxIds.HitLight, VfxIds.HitMedium, VfxIds.HitHeavy, VfxIds.HitCounter, VfxIds.HitPunish, VfxIds.DriveRushHit)] string id)
        {
            foreach (var part in Parts(Spawn(id, Vector3.up, false)).Where(p => p.fit != VfxPaintPart.FitTo.None))
                Assert.GreaterOrEqual(part.from, 2f, part.name);
        }

        [Test]
        public void StrongerHits_AreBiggerAndLastLonger()
        {
            float Reach(string id) => Parts(Spawn(id, Vector3.up, false)).Where(p => p.fit == VfxPaintPart.FitTo.Swing)
                .Max(p => p.samples.Max(s => p.transform.TransformPoint(s).x));
            string[] order = { VfxIds.HitLight, VfxIds.HitMedium, VfxIds.HitHeavy, VfxIds.HitPunish };
            for (int i = 1; i < order.Length; i++)
            {
                Assert.Greater(Reach(order[i]), Reach(order[i - 1]), order[i]);
                Assert.Greater(Library.Get(order[i]).Duration, Library.Get(order[i - 1]).Duration, order[i]);
            }
        }

        [Test]
        public void AtBothEdges_TheSplashStaysInThePicture([Values(false, true)] bool left, [Values(false, true)] bool cornered, [Values(-30f, 4f, 60f)] float angle,
            [Values(VfxIds.HitLight, VfxIds.HitHeavy, VfxIds.HitPunish)] string id)
        {
            float side = left ? -1f : 1f, victim = cornered ? side * Corner : side * (1.1f - Corner);
            _attacker.position = new Vector3(victim - side * 1.1f, 0f, 0f);
            _victim.position = new Vector3(victim, 0f, 0f);
            var fx = Spawn(id, new Vector3(victim - side * 0.18f, 1.2f, 0f), left);
            fx.Aim(angle);
            fx.Fit(_view);
            foreach (var part in Parts(fx).Where(p => p.fit == VfxPaintPart.FitTo.Swing))
            {
                Rect shown = _view.ViewAt(part.transform.position.z, false, part.Pin);
                float seen = part.samples.Count(p => shown.Contains(part.transform.TransformPoint(p))) / (float)part.samples.Length;
                Assert.GreaterOrEqual(seen, 0.55f, part.name);
            }
        }

        [Test]
        public void ReusedSpark_ForgetsTheLastStrikesAngle()
        {
            var fx = Spawn(VfxIds.HitHeavy, Vector3.up, false);
            var parts = Parts(fx);
            var authored = parts.Select(p => p.transform.localRotation).ToArray();
            fx.Aim(60f);
            fx.Fit(null);
            Assert.IsTrue(parts.Any(p => Quaternion.Angle(p.transform.localRotation, Quaternion.identity) > 50f));
            fx.Aim(0f);
            fx.Fit(null);
            for (int i = 0; i < parts.Length; i++) Assert.Less(Quaternion.Angle(authored[i], parts[i].transform.localRotation), 0.1f, parts[i].name);
        }

        [Test]
        public void InterruptedSpark_IsGoneInFiveFrames([Values(VfxIds.HitHeavy, VfxIds.HitPunish, VfxIds.Block, VfxIds.DriveRushHit)] string id)
        {
            const float Stopped = 9f / Fps;
            foreach (var part in Parts(Spawn(id, Vector3.up, false)))
            {
                part.Evaluate(Stopped + 5f / Fps, Stopped);
                Assert.IsFalse(part.GetComponent<MeshRenderer>().enabled, part.name);
            }
        }

        [Test]
        public void NewRound_TakesTheSparksOffTheScreen()
        {
            var spawner = _root.AddComponent<VfxSpawner>();
            spawner.Library = Library;
            var all = new[] { VfxIds.HitHeavy, VfxIds.HitPunish, VfxIds.DriveRushFist }.Select(id => spawner.Spawn(id, Vector3.up)).ToArray();
            Assert.IsTrue(all.All(fx => fx.gameObject.activeSelf));
            spawner.CutPaint();
            Assert.IsFalse(all.Any(fx => fx.gameObject.activeSelf));
        }

        [TestCase("5LP", 300, 0), TestCase("2LK", 300, 0), TestCase("5MP", 600, 1), TestCase("2HK", 270, 2), TestCase("j.HP", 800, 2), TestCase("236LP", 600, 1),
         TestCase("623PP", 500, 2), TestCase("SA1", 200, 2), TestCase("CA", 200, 2), TestCase(null, 600, 1), TestCase("Throw", 1200, 2)]
        public void Strength_FollowsTheButtonNotTheScaledDamage(string move, int damage, int expected) => Assert.AreEqual(expected, EventPlayer.Strength(move, damage));
    }
}
