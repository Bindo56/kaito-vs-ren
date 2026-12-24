using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Kaito's painted ki: it turns in changing drawings, leaves the contact visible and is gone with its round.</summary>
    public class KiEffectTests
    {
        const float Fps = 60f;
        static readonly string[] All = { VfxIds.KaitoKiCharge, VfxIds.KaitoKiMuzzle, VfxIds.KaitoKiOrb, VfxIds.KaitoKiDissipate, VfxIds.KaitoKiHit, VfxIds.KaitoKiBlock, VfxIds.KaitoKiClash };
        GameObject _root;

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        [SetUp] public void SetUp() => _root = new GameObject("Ki");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        VfxEffect Spawn(string id, bool left = false)
        {
            var fx = Object.Instantiate(Library.Get(id), _root.transform);
            fx.transform.position = Vector3.up;
            fx.SetFacing(left);
            return fx;
        }

        static VfxPaintPart[] Shapes(VfxEffect fx) => fx.GetComponentsInChildren<VfxPaintPart>(true).Where(p => p.drawings != null && p.drawings.Length > 0).ToArray();

        [Test]
        public void EveryKi_IsMadeOfDifferentDrawingsOfItsOwn([ValueSource(nameof(All))] string id)
        {
            var shapes = Shapes(Spawn(id));
            Assert.IsNotEmpty(shapes);
            foreach (var part in shapes)
            {
                Assert.GreaterOrEqual(part.drawings.Length, 5, part.name);
                Assert.AreEqual(part.drawings.Length, part.drawings.Distinct().Count(), part.name);
                foreach (var d in part.drawings) StringAssert.Contains("/Meshes/Ki/", AssetDatabase.GetAssetPath(d));
            }
        }

        [Test]
        public void Ball_TurnsRoundOnceAndStartsAgain()
        {
            var fx = Spawn(VfxIds.KaitoKiOrb);
            foreach (var part in Shapes(fx))
            {
                Assert.IsTrue(part.loopDrawings, part.name);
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
        public void Hit_ShowsTheContactFirst_ThenBreaksBehindTheFighters([Values(false, true)] bool left)
        {
            foreach (var part in Shapes(Spawn(VfxIds.KaitoKiHit, left)))
            {
                Assert.GreaterOrEqual(part.from, 3f, part.name);
                Assert.IsTrue(part.pinned, part.name);
                foreach (var d in part.drawings) Assert.Greater(part.transform.TransformPoint(d.bounds.min).z, 0.25f, d.name);
            }
        }

        [Test]
        public void StoppedKi_IsGoneWithinItsLinger([ValueSource(nameof(All))] string id)
        {
            const float Stopped = 20f / Fps;
            foreach (var part in Spawn(id).GetComponentsInChildren<VfxPaintPart>(true))
            {
                part.Evaluate(Stopped + 0.5f, Stopped);
                Assert.IsFalse(part.GetComponent<MeshRenderer>().enabled, part.name);
            }
        }

        [Test]
        public void NewRound_ClearsTheKi()
        {
            var spawner = _root.AddComponent<VfxSpawner>();
            spawner.Library = Library;
            var all = All.Select(id => spawner.Spawn(id, Vector3.up)).ToArray();
            Assert.IsTrue(all.All(fx => fx.IsPlaying));
            spawner.CutPaint();
            Assert.IsFalse(all.Any(fx => fx.IsPlaying));
        }

        [Test]
        public void Light_IsCool_AndStandsBehindTheFighters([ValueSource(nameof(All))] string id, [Values(false, true)] bool left)
        {
            var fx = Spawn(id, left);
            fx.SetColors(new PaintColors { main = Color.red, second = Color.red, accent = Color.red, ink = Color.black });
            foreach (var light in fx.GetComponentsInChildren<Light>(true))
            {
                Assert.Greater(light.color.b, light.color.r, light.name);
                Assert.Greater(light.transform.position.z, 0.4f, light.name);
            }
        }

        [Test]
        public void ClashHalves_AreThrownBackToTheirOwnSide([Values(VfxIds.KaitoKiClash, VfxIds.RenFlameClash)] string id, [Values(false, true)] bool left)
        {
            foreach (var part in Shapes(Spawn(id, left)))
            {
                Assert.IsTrue(part.pinned, part.name);
                var last = part.drawings[part.drawings.Length - 1].bounds;
                float back = part.transform.TransformPoint(last.min).x, ahead = part.transform.TransformPoint(last.max).x;
                Assert.Greater(Mathf.Abs(back), Mathf.Abs(ahead), part.name);
            }
        }

        [Test]
        public void Library_HasNoEmptyEntries() => Assert.IsTrue(Library.Entries.All(e => e.prefab != null));

        [Test]
        public void SuperBall_IsTheBiggest() => Assert.Greater(EventPlayer.FireballSize("SA1"), EventPlayer.FireballSize("236PP"));

        [Test]
        public void FireAndKi_ShareTheBody_AndComeOffAgain()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(_root.transform);
            var renderer = body.GetComponent<Renderer>();
            var own = renderer.sharedMaterials;
            var tint = body.AddComponent<FighterTint>();
            tint.Init(Library.BodyTint);
            tint.Warm(Library.BodyPaint, Library.BodyFire, true, Library.BodyKi);
            Assert.AreEqual(own.Length + 4, renderer.sharedMaterials.Length);
            tint.Warm(Library.BodyPaint, Library.BodyFire, false, Library.BodyKi);
            CollectionAssert.AreEqual(own, renderer.sharedMaterials);
        }
    }
}
