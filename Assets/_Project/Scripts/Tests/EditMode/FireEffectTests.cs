using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Ren's painted fire: it burns in changing drawings, leaves the contact visible and is gone with its round.</summary>
    public class FireEffectTests
    {
        const float Fps = 60f;
        static readonly string[] All = { VfxIds.RenFlameOrb, VfxIds.RenFlameMuzzle, VfxIds.RenFlameDissipate, VfxIds.RenFlameHit, VfxIds.RenFlameBlock, VfxIds.RenBurn };
        GameObject _root;

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        [SetUp] public void SetUp() => _root = new GameObject("Fire");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        VfxEffect Spawn(string id, bool left = false)
        {
            var fx = Object.Instantiate(Library.Get(id), _root.transform);
            fx.transform.position = Vector3.up;
            fx.SetFacing(left);
            return fx;
        }

        static VfxPaintPart[] Flames(VfxEffect fx) => fx.GetComponentsInChildren<VfxPaintPart>(true).Where(p => p.drawings != null && p.drawings.Length > 0).ToArray();

        [Test]
        public void EveryFire_IsMadeOfDifferentDrawings([ValueSource(nameof(All))] string id)
        {
            var flames = Flames(Spawn(id));
            Assert.IsNotEmpty(flames);
            foreach (var part in flames)
            {
                Assert.GreaterOrEqual(part.drawings.Length, 5, part.name);
                Assert.IsTrue(part.drawings.All(d => d != null), part.name);
                Assert.AreEqual(part.drawings.Length, part.drawings.Distinct().Count(), part.name);
                Assert.Greater(part.drawings.Select(d => d.vertexCount).Distinct().Count(), 1, part.name + " repeats one shape");
            }
        }

        [Test]
        public void LoopingFlames_GoThroughAllDrawingsAndStartAgain([Values(VfxIds.RenFlameOrb, VfxIds.RenBurn)] string id)
        {
            var fx = Spawn(id);
            foreach (var part in Flames(fx).Where(p => p.loopDrawings))
            {
                var filter = part.GetComponent<MeshFilter>();
                int lit = Mathf.CeilToInt(part.from / part.hold) + 1, round = part.drawings.Length;
                var seen = new Mesh[round * 2];
                for (int i = 0; i < seen.Length; i++)
                {
                    fx.EvaluateAt((lit + i) * part.hold / Fps);
                    seen[i] = filter.sharedMesh;
                }
                Assert.AreEqual(round, seen.Distinct().Count(), part.name);
                for (int i = 0; i < round; i++) Assert.AreSame(seen[i], seen[i + round], part.name);
            }
        }

        [Test]
        public void Hit_ShowsTheContactFirst_ThenBurnsBehindTheFighters([Values(false, true)] bool left)
        {
            var fx = Spawn(VfxIds.RenFlameHit, left);
            foreach (var part in Flames(fx))
            {
                Assert.GreaterOrEqual(part.from, 3f, part.name);
                Assert.IsTrue(part.pinned, part.name);
                foreach (var d in part.drawings) Assert.Greater(part.transform.TransformPoint(d.bounds.min).z, 0.25f, d.name);
            }
        }

        [Test]
        public void FireballSizes_FollowThePunch()
        {
            string[] order = { "236LP", "236MP", "236HP", "236PP" };
            for (int i = 1; i < order.Length; i++) Assert.Greater(EventPlayer.FireballSize(order[i]), EventPlayer.FireballSize(order[i - 1]));
        }

        [Test]
        public void StoppedFire_BurnsOutWithinItsLinger([ValueSource(nameof(All))] string id)
        {
            const float Stopped = 20f / Fps;
            foreach (var part in Spawn(id).GetComponentsInChildren<VfxPaintPart>(true))
            {
                part.Evaluate(Stopped + 0.5f, Stopped);
                Assert.IsFalse(part.GetComponent<MeshRenderer>().enabled, part.name);
            }
        }

        [Test]
        public void NewRound_PutsTheFireOut()
        {
            var spawner = _root.AddComponent<VfxSpawner>();
            spawner.Library = Library;
            var all = All.Select(id => spawner.Spawn(id, Vector3.up)).ToArray();
            Assert.IsTrue(all.All(fx => fx.IsPlaying));
            spawner.CutPaint();
            Assert.IsFalse(all.Any(fx => fx.IsPlaying));
        }

        [Test]
        public void Firelight_KeepsItsWarmColour([ValueSource(nameof(All))] string id)
        {
            var fx = Spawn(id);
            fx.SetColors(new PaintColors { main = Color.blue, second = Color.blue, accent = Color.blue, ink = Color.black });
            foreach (var light in fx.GetComponentsInChildren<Light>(true)) Assert.Greater(light.color.r, light.color.b, light.name);
        }

        [Test]
        public void Firelight_StandsBehindTheFighters_SoWhiteClothStaysWhite([ValueSource(nameof(All))] string id, [Values(false, true)] bool left)
        {
            foreach (var light in Spawn(id, left).GetComponentsInChildren<Light>(true)) Assert.Greater(light.transform.position.z, 0.4f, light.name);
        }

        [Test]
        public void FireUpClose_GoesBehindTheOpponent_AndStaysInTheLaneFurtherAway()
        {
            Assert.AreEqual(0f, EventPlayer.BehindDepth(1.5f), 1e-4f);
            Assert.Greater(EventPlayer.BehindDepth(0.5f), 0.4f);
            for (float left = 0.1f; left < 2f; left += 0.1f) Assert.GreaterOrEqual(EventPlayer.BehindDepth(left), EventPlayer.BehindDepth(left + 0.1f));
        }

        [Test]
        public void BigBalls_LeaveTheHandsSmall_AndBehindTheArms()
        {
            float full = EventPlayer.FireballSize("236PP");
            Assert.Less(EventPlayer.BallSize(full, 0), full * 0.6f);
            Assert.AreEqual(full, EventPlayer.BallSize(full, 20), 1e-4f);
            Assert.AreEqual(0.4f, EventPlayer.BallSize(0.4f, 0), 1e-4f);
            for (int i = 0; i < 20; i++) Assert.LessOrEqual(EventPlayer.BallSize(full, i), EventPlayer.BallSize(full, i + 1));
            Assert.Greater(EventPlayer.LeavingDepth(1f), 0.3f);
            Assert.AreEqual(0f, EventPlayer.LeavingDepth(2.5f), 1e-4f);
        }

        [Test]
        public void BodyFlames_StandBehindTheArmsAndHands()
        {
            foreach (var f in Spawn(VfxIds.RenBurn).GetComponent<VfxBoneFire>().flames) Assert.Greater(f.depth, 0.1f, f.holder.name);
        }

        [Test]
        public void WarmingUp_LeavesTheFighterAsItWas()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(_root.transform);
            var renderer = body.GetComponent<Renderer>();
            var own = renderer.sharedMaterials;
            var tint = body.AddComponent<FighterTint>();
            tint.Init(Library.BodyTint);
            tint.Warm(Library.BodyPaint, Library.BodyFire, true);
            Assert.AreEqual(own.Length + 3, renderer.sharedMaterials.Length);
            tint.Warm(Library.BodyPaint, Library.BodyFire, false);
            CollectionAssert.AreEqual(own, renderer.sharedMaterials);
        }

        [Test]
        public void MarksOnTheFloor_StayDownWhereverTheBallFlies()
        {
            var fx = Spawn(VfxIds.RenFlameOrb);
            var floor = fx.GetComponentInChildren<VfxOnFloor>(true);
            foreach (float high in new[] { 0.6f, 1.05f, 2f })
            {
                fx.transform.position = new Vector3(1f, high, -0.1f);
                fx.EvaluateAt(0.2f);
                Assert.AreEqual(floor.height, floor.transform.position.y, 1e-4f);
            }
        }

        [Test]
        public void BodyFlames_KeepToTheLimbs_OnABodyOfAnySize([Values(1f, 1.3f)] float size, [Values(-1f, 1f)] float facing)
        {
            var path = AssetDatabase.FindAssets("t:Prefab Ren").Concat(AssetDatabase.FindAssets("t:Model Ren")).Select(AssetDatabase.GUIDToAssetPath)
                .First(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentInChildren<Animator>() is Animator a && a.avatar != null && a.avatar.isHuman);
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), _root.transform).GetComponentInChildren<Animator>();
            model.transform.localScale *= size;
            var fire = Spawn(VfxIds.RenBurn).GetComponent<VfxBoneFire>();
            fire.Attach(model, facing);
            float limb = Vector3.Distance(model.GetBoneTransform(HumanBodyBones.Hips).position, model.GetBoneTransform(HumanBodyBones.Head).position);
            foreach (var f in fire.flames)
            {
                Vector3 a = model.GetBoneTransform(f.from).position, b = model.GetBoneTransform(f.to).position, at = f.holder.position;
                float off = Vector2.Distance(at, Vector3.Lerp(a, b, f.along));
                Assert.Less(off, limb * 0.4f, f.holder.name);
                Assert.Greater(f.holder.localScale.x, 0.2f * size, f.holder.name);
            }
        }
    }
}
