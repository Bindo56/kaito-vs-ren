using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>What a super shows besides its strikes: the storm behind the fighter, the flames and waves on the limbs, and the paint on the cloth.</summary>
    public class SuperEffectTests
    {
        static readonly string[] Storms = { VfxIds.KaitoStormFocus, VfxIds.RenGroundFire }, Auras = { VfxIds.KaitoSuperAura, VfxIds.RenSuperAura };
        GameObject _root;

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        [SetUp] public void SetUp() => _root = new GameObject("Supers");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void Storm_IsDrawnBehindTheFighter_WithDifferentDrawings([ValueSource(nameof(Storms))] string id)
        {
            var fx = Object.Instantiate(Library.Get(id), _root.transform);
            Assert.IsTrue(fx.Loop);
            var storm = fx.GetComponentsInChildren<VfxPaintPart>(true).Single();
            Assert.GreaterOrEqual(storm.drawings.Distinct().Count(), 8);
            float front = storm.drawings.Min(d => d.bounds.min.z) + storm.transform.localPosition.z;
            Assert.Greater(front, 0.2f, "in front of the fighter's back");
        }

        [Test]
        public void Storm_IsGoneWithinItsLinger([ValueSource(nameof(Storms))] string id)
        {
            var storm = Object.Instantiate(Library.Get(id), _root.transform).GetComponentInChildren<VfxPaintPart>(true);
            storm.Evaluate(1f, 0.5f);
            Assert.IsFalse(storm.GetComponent<Renderer>().enabled);
        }

        [Test]
        public void Aura_HangsOnTheLimbs_BehindThem([ValueSource(nameof(Auras))] string id)
        {
            var flames = Object.Instantiate(Library.Get(id), _root.transform).GetComponent<VfxBoneFire>().flames;
            Assert.GreaterOrEqual(flames.Length, 6);
            foreach (var f in flames)
            {
                Assert.Greater(f.depth, 0f, f.holder.name);
                Assert.AreNotEqual(HumanBodyBones.Head, f.to, f.holder.name);
            }
        }

        [Test]
        public void BodyPaintAndScreenPaint_UseTheBrushTexture()
        {
            Assert.AreEqual("T_FirePaint", Library.BodyTint.GetTexture("_PaintTex").name);
            Assert.AreEqual("T_FirePaint", Library.ScreenSpeedLines.GetTexture("_MainTex").name);
        }

        [TestCase("CA", 1.15f)]
        [TestCase("SA1", 1f)]
        [TestCase("SA3", 1f)]
        public void SupersHaveTrailsOfTheirOwnSize(string move, float size) => Assert.AreEqual(size, EventPlayer.StrikeSize(move), 0.001f);
    }
}
