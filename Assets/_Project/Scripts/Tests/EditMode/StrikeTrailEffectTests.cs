using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The fire and ki that a striking fist or foot draws: on its real way, behind the fighters, and gone in time.</summary>
    public class StrikeTrailEffectTests
    {
        const float Fps = 60f, Contact = EventPlayer.TrailContactFrame, Far = 9f;
        static readonly string[] Rising = { VfxIds.KaitoRisingFist, VfxIds.RenRisingFlame, VfxIds.KaitoHeavenlyFist, VfxIds.RenInfernoDragon };
        static readonly string[] Ki = { VfxIds.KaitoRisingFist, VfxIds.KaitoCycloneKick, VfxIds.KaitoSpearKick, VfxIds.KaitoHeavenlyFist };
        static readonly string[] Fire = { VfxIds.RenRisingFlame, VfxIds.RenCycloneKick, VfxIds.RenDragonHeel, VfxIds.RenInfernoDragon, VfxIds.RenBlazingHeel };
        static IEnumerable<string> All => Ki.Concat(Fire);
        GameObject _root;

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        [SetUp] public void SetUp() => _root = new GameObject("Trails");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        VfxTrail Spawn(string id)
        {
            var fx = Object.Instantiate(Library.Get(id), _root.transform);
            var trail = fx.GetComponent<VfxTrail>();
            Assert.IsNotNull(trail, id);
            trail.Begin(1f, 1f);
            return trail;
        }

        /// <summary>A fist that goes up and forward, or the foot of a raised leg that goes forward, one picture per frame up to the one given.</summary>
        static Vector3 Strike(VfxTrail trail, float until, float opponent = Far)
        {
            Vector3 tip = default;
            for (float f = trail.from; f <= until; f++)
            {
                float t = (f - trail.from) / Fps;
                tip = trail.level ? new Vector3(6f * t, 1f, 0f) : new Vector3(1.2f * t, 0.8f + 5f * t, 0f);
                Vector3 back = trail.level ? Vector3.left : Vector3.down;
                trail.Follow(tip + back * 0.5f, tip + back * 0.25f, tip, f, opponent, 1f / Fps);
            }
            return tip;
        }

        [Test]
        public void EveryTrail_IsMadeOfDifferentDrawingsOfItsFighter([ValueSource(nameof(All))] string id)
        {
            string folder = Ki.Contains(id) ? "/Meshes/Ki/" : "/Meshes/Fire/";
            var shapes = Spawn(id).GetComponentsInChildren<VfxPaintPart>(true).Where(p => p.drawings != null && p.drawings.Length > 0).ToArray();
            Assert.GreaterOrEqual(shapes.Length, 2);
            foreach (var part in shapes)
            {
                Assert.GreaterOrEqual(part.drawings.Length, 5, part.name);
                Assert.AreEqual(part.drawings.Length, part.drawings.Distinct().Count(), part.name);
                foreach (var d in part.drawings) StringAssert.Contains(folder, AssetDatabase.GetAssetPath(d));
            }
        }

        /// <summary>Every effect is drawn once behind the backdrop before it is needed; none of it may show in front.</summary>
        [Test]
        public void Trail_WarmedBehindTheBackdrop_StaysThere([ValueSource(nameof(All))] string id)
        {
            var trail = Spawn(id);
            trail.Warm(new Vector3(0f, 2f, 30f));
            foreach (var point in trail.Path) Assert.AreEqual(30f, point.z, 0.01f);
            if (trail.head != null) Assert.AreEqual(30f, trail.head.position.z, 0.01f, "what flies off the limb");
        }

        [Test]
        public void Trail_StartsAtTheLimbAndGoesBackAlongItsWay([ValueSource(nameof(Rising))] string id)
        {
            var trail = Spawn(id);
            Vector3 tip = Strike(trail, Contact + 6f);
            var path = trail.Path;
            Assert.AreEqual(tip.x, path[0].x, 0.02f);
            Assert.AreEqual(tip.y, path[0].y, 0.02f);
            for (int i = 1; i * trail.step < 0.8f; i++)
            {
                Assert.Less(path[i].y, path[i - 1].y, $"point {i}");
                // the way is x = 0.24 (y - 0.8)
                Assert.AreEqual(0.24f * (path[i].y - 0.8f), path[i].x, 0.04f, $"point {i}");
            }
            Assert.Greater(trail.Length, 0.5f);
        }

        [Test]
        public void Trail_StandsBehindTheOpponent_WhereItWouldCoverThem([ValueSource(nameof(All))] string id)
        {
            var trail = Spawn(id);
            Strike(trail, Contact + 6f, 0.2f);
            for (int i = 0; i < VfxTrail.Points && i * trail.step < trail.Length; i++)
                Assert.GreaterOrEqual(trail.Path[i].z, EventPlayer.BehindDepth(Mathf.Abs(0.2f - trail.Path[i].x)) - 0.12f, $"point {i}");
        }

        [Test]
        public void Trail_LeavesTheContactFreeForItsFirstFrames([ValueSource(nameof(All))] string id)
        {
            var trail = Spawn(id);
            Assert.GreaterOrEqual(trail.clearFrames, 4f);
            Strike(trail, Contact);
            trail.Contact();
            Vector3 tip = trail.Path[0];
            var part = trail.onPath[0];
            float gap()
            {
                trail.Follow(tip + Vector3.down * 0.5f, tip + Vector3.down * 0.25f, tip, Contact, Far, 1f / Fps);
                part.Evaluate(Contact / Fps, float.PositiveInfinity);
                var block = new MaterialPropertyBlock();
                part.GetComponent<Renderer>().GetPropertyBlock(block);
                return block.GetFloat("_Tail");
            }
            for (int i = 0; i < 4; i++) Assert.Greater(gap() * trail.reach, 0.3f, $"picture {i}");
            for (int i = 0; i < 4; i++) gap();
            Assert.AreEqual(0f, gap(), 0.001f);
        }

        [Test]
        public void Trail_IsBurntUpHalfASecondAfterTheLimbLetsGo([ValueSource(nameof(All))] string id)
        {
            var trail = Spawn(id);
            Strike(trail, trail.to);
            Assert.IsFalse(trail.Drawing);
            foreach (var part in trail.GetComponentsInChildren<VfxPaintPart>(true))
            {
                part.Evaluate((trail.to + 30f) / Fps, float.PositiveInfinity);
                Assert.IsFalse(part.GetComponent<Renderer>().enabled, part.name);
            }
        }

        [Test]
        public void StoppedTrail_BreaksUpWithinItsLinger([ValueSource(nameof(All))] string id)
        {
            var trail = Spawn(id);
            Strike(trail, Contact);
            foreach (var part in trail.GetComponentsInChildren<VfxPaintPart>(true))
            {
                part.Evaluate((Contact + 20f) / Fps, Contact / Fps);
                Assert.IsFalse(part.GetComponent<Renderer>().enabled, part.name);
            }
        }

        [Test]
        public void WarmingUp_ShowsEveryDrawing([ValueSource(nameof(All))] string id)
        {
            var trail = Spawn(id);
            var fx = trail.GetComponent<VfxEffect>();
            fx.Play();
            var part = trail.onPath[0];
            var seen = new HashSet<Mesh>();
            for (int i = 0; i < part.drawings.Length; i++)
            {
                fx.WarmDrawing(i);
                Assert.IsTrue(part.GetComponent<Renderer>().enabled);
                seen.Add(part.GetComponent<MeshFilter>().sharedMesh);
            }
            Assert.AreEqual(part.drawings.Length, seen.Count);
        }
    }
}
