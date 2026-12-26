using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The Drive Impact's paint suits itself to the picture wherever on the stage the fighters are.</summary>
    public class DriveImpactPlacementTests
    {
        const float Wall = 7.5f, Corner = 7.2f;
        GameObject _root;
        FightCamera _view;
        Camera _camera;
        Transform _attacker, _victim;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Placement");
            _attacker = Child("Attacker");
            _victim = Child("Victim");
            _camera = Child("Camera").gameObject.AddComponent<Camera>();
            _camera.fieldOfView = 40f;
            _camera.aspect = 16f / 9f;
            _view = _camera.gameObject.AddComponent<FightCamera>();
            _view.SetTargets(_attacker, _victim);
            _view.SetStageLimits(-Wall, Wall);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        Transform Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            return go.transform;
        }

        VfxEffect Spawn(string id, float x, bool left)
        {
            var guid = AssetDatabase.FindAssets("t:VfxLibrary").Single();
            var prefab = AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(guid)).Get(id);
            var fx = Object.Instantiate(prefab, _root.transform);
            fx.transform.position = new Vector3(x, 0f, 0f);
            fx.SetFacing(left);
            return fx;
        }

        void Stand(float attacker, float victim)
        {
            _attacker.position = new Vector3(attacker, 0f, 0f);
            _victim.position = new Vector3(victim, 0f, 0f);
        }

        float Seen(VfxPaintPart part)
        {
            Rect shown = _view.ViewAt(part.transform.position.z, false, part.Pin);
            return part.samples.Count(p => shown.Contains(part.transform.TransformPoint(p))) / (float)part.samples.Length;
        }

        static VfxPaintPart[] Parts(VfxEffect fx, VfxPaintPart.FitTo how) =>
            fx.GetComponentsInChildren<VfxPaintPart>(true).Where(p => p.fit == how).ToArray();

        /// <summary>Somebody lying with their head past the wall is seen whole, and once they are up the corner looks as it always does.</summary>
        [Test]
        public void SomebodyDownAtTheWall_IsWhollyInThePicture([Values(false, true)] bool left, [Values(0f, 0.5f, 1.2f)] float past)
        {
            float side = left ? -1f : 1f;
            Stand(side * (Corner - 1f), side * Corner);
            Rect usual = _view.ViewAt(0f);
            float far = side * (Wall + past), near = side * (Corner - 0.5f);
            _view.Downed = new Vector2(Mathf.Min(far, near), Mathf.Max(far, near));
            Rect shown = _view.ViewAt(0f);
            Assert.Greater(left ? far - shown.xMin : shown.xMax - far, 0.3f, "hands and hair past the outermost joint");
            Assert.Greater(left ? shown.xMax : -shown.xMin, -(Corner - 1f) + 1f, "the other fighter");
            _view.Downed = new Vector2(-1f, 1f);
            Assert.AreEqual(usual, _view.ViewAt(0f), "down in the middle of the stage");
            _view.Downed = null;
            Assert.AreEqual(usual, _view.ViewAt(0f));
        }

        [Test]
        public void CorneredFighter_IsWhollyInThePicture([Values(false, true)] bool left, [Values(1f, 1.5f, 4f)] float apart)
        {
            const float Body = 0.6f; // furthest a standing fighter reaches back from the middle, with a margin
            float side = left ? -1f : 1f;
            Stand(side * (Corner - apart), side * Corner);
            Rect shown = _view.ViewAt(0f);
            Assert.GreaterOrEqual(left ? -shown.xMin : shown.xMax, Corner + Body);
        }

        [Test]
        public void EveryShotOfACorneredFighter_StaysInsideTheStage([Values(false, true)] bool left, [Values("fight", "super", "win", "punish")] string shot,
            [Values("Main", "Practice")] string scene)
        {
            const float Shake = 0.2f; // more than any hit moves the picture
            float side = left ? -1f : 1f;
            Stand(side * (Corner - 1.1f), side * Corner);
            // the distances the match runner and the event player ask for
            if (shot == "super") _view.Focus(_victim, 1f);
            if (shot == "win") _view.Focus(_victim, 1f, 4.3f, 1.05f);
            if (shot == "punish") _view.Focus(_victim, 1f, 4.6f, 1.35f, 1.2f);
            var stage = EditorSceneManager.OpenPreviewScene($"Assets/_Project/Scenes/{scene}.unity");
            try
            {
                var set = stage.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToArray();
                Bounds backdrop = set.Single(r => r.name == "Front").bounds, floor = set.Single(r => r.name == "Ground").bounds;
                const float HouseFronts = 6.2f;
                Rect shown = _view.ViewAt(HouseFronts);
                Assert.GreaterOrEqual(shown.xMin - Shake, Mathf.Max(backdrop.min.x, floor.min.x));
                Assert.LessOrEqual(shown.xMax + Shake, Mathf.Min(backdrop.max.x, floor.max.x));
                Assert.LessOrEqual(shown.yMax + Shake, backdrop.max.y);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        [Test]
        public void CorneredOpponent_KeepsTheSplashInThePicture([Values(false, true)] bool left, [Values(VfxIds.DriveImpactSplash, VfxIds.DriveImpactBlock)] string id)
        {
            float side = left ? -1f : 1f;
            Stand(side * (Corner - 1.1f), side * Corner);
            var fx = Spawn(id, side * (Corner - 0.25f), left);
            fx.Fit(_view);
            foreach (var part in Parts(fx, VfxPaintPart.FitTo.Swing)) Assert.GreaterOrEqual(Seen(part), 0.6f, part.name);
        }

        [Test]
        public void AttackerWithBackToTheWall_KeepsThePaintInThePicture([Values(false, true)] bool left)
        {
            float side = left ? 1f : -1f;
            Stand(side * Corner, side * (Corner - 1.5f));
            var fx = Spawn(VfxIds.DriveImpactAura, side * Corner, left);
            fx.Fit(_view);
            var parts = Parts(fx, VfxPaintPart.FitTo.Swing);
            Assert.IsNotEmpty(parts);
            foreach (var part in parts) Assert.GreaterOrEqual(Seen(part), 0.6f, part.name);
        }

        [Test]
        public void PinnedPaint_MeetsTheFighterAtTheSamePointOfThePicture([Values(-Corner, -3f, 0f, 3f, Corner)] float at, [Values(false, true)] bool left,
            [Values(VfxIds.DriveImpactAura, VfxIds.DriveImpactSplash, VfxIds.DriveImpactBlock, VfxIds.DriveImpactPunish)] string id)
        {
            var fx = Spawn(id, at, left);
            var pinned = fx.GetComponentsInChildren<VfxPaintPart>(true).Where(p => p.pinned).ToArray();
            Assert.IsNotEmpty(pinned);
            foreach (float eye in new[] { -3.5f, 0f, 3.5f })
            {
                _camera.transform.position = new Vector3(eye, 1.6f, -6.5f);
                foreach (var part in pinned)
                {
                    Vector3 pin = part.Pin.Value, deep = pin;
                    deep.z = part.transform.position.z;
                    Vector2 want = _camera.WorldToViewportPoint(pin), is_ = _camera.WorldToViewportPoint(part.AsDrawn(deep, _camera.transform.position));
                    Assert.Less(Vector2.Distance(want, is_), 0.001f, part.name);
                }
            }
        }

        [Test]
        public void FloorPaint_StaysBetweenTheWalls([Values(false, true)] bool left, [Values(VfxIds.DriveImpactSplash, VfxIds.DriveImpactPunish)] string id)
        {
            float side = left ? -1f : 1f;
            Stand(side * (Corner - 1.1f), side * Corner);
            var fx = Spawn(id, side * (Corner - 0.25f), left);
            fx.Fit(_view);
            foreach (var part in Parts(fx, VfxPaintPart.FitTo.Floor))
            {
                float reach = Mathf.Abs(part.transform.TransformPoint(part.extent.center).x) + part.extent.extents.x * Mathf.Abs(part.transform.lossyScale.x);
                Assert.LessOrEqual(reach, Wall + 0.01f, part.name);
            }
        }

        [Test]
        public void PunishBackdrop_CoversThePicture([Values(-Corner, 0f, Corner)] float at, [Values(false, true)] bool left)
        {
            Stand(at - (left ? -1.1f : 1.1f), at);
            _view.Focus(_victim, 1f, 4.6f, 1.35f, 1.2f);
            var fx = Spawn(VfxIds.DriveImpactPunish, at, left);
            fx.Fit(_view);
            foreach (var part in Parts(fx, VfxPaintPart.FitTo.Backdrop))
            {
                Vector3 a = part.transform.TransformPoint(part.extent.min), b = part.transform.TransformPoint(part.extent.max);
                Rect shown = _view.ViewAt(Mathf.Max(a.z, b.z), true);
                Assert.LessOrEqual(Mathf.Min(a.x, b.x), shown.xMin);
                Assert.GreaterOrEqual(Mathf.Max(a.x, b.x), shown.xMax);
                Assert.GreaterOrEqual(Mathf.Max(a.y, b.y), shown.yMax);
            }
        }

        [Test]
        public void ReusedEffect_IsBackAsAuthoredAtCentreStage([Values(VfxIds.DriveImpactAura, VfxIds.DriveImpactSplash)] string id)
        {
            var fx = Spawn(id, -Corner, true);
            var parts = fx.GetComponentsInChildren<VfxPaintPart>(true);
            var authored = parts.Select(p => (p.transform.localPosition, p.transform.localRotation)).ToArray();
            Stand(-Corner, -Corner + 1.1f);
            fx.Fit(_view);
            Stand(-0.6f, 0.6f);
            fx.transform.position = Vector3.zero;
            fx.SetFacing(false);
            fx.Fit(_view);
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.Less(Vector3.Distance(authored[i].localPosition, parts[i].transform.localPosition), 0.001f, parts[i].name);
                Assert.Less(Quaternion.Angle(authored[i].localRotation, parts[i].transform.localRotation), 0.1f, parts[i].name);
            }
        }
    }
}
