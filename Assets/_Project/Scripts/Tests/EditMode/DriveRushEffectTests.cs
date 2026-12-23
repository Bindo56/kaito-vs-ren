using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The Drive Rush paint stays behind the fighters, leaves an attack readable and is gone after a reset.</summary>
    public class DriveRushEffectTests
    {
        const float FirstAttackFrame = 9f;
        GameObject _root;

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        [SetUp] public void SetUp() => _root = new GameObject("Rush");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        VfxPaintPart[] Parts(string id, bool left)
        {
            var fx = Object.Instantiate(Library.Get(id), _root.transform);
            fx.SetFacing(left);
            return fx.GetComponentsInChildren<VfxPaintPart>(true);
        }

        [Test]
        public void PaintOnTheBack_StandsBehindTheFighterAndNeverReachesTheOpponent([Values(false, true)] bool left, [Values(VfxIds.DriveRush, VfxIds.DriveRushKick)] string id)
        {
            foreach (var part in Parts(id, left).Where(p => p.pinned))
            {
                var box = part.GetComponent<MeshRenderer>().bounds;
                Assert.Greater(box.min.z, 0.1f, part.name + " is not behind the fighter");
                Assert.Less(left ? -box.min.x : box.max.x, 0.5f, part.name + " reaches the opponent");
            }
        }

        [Test]
        public void StrokesInFrontOfTheBody_AreBeingWipedOffWhenAnAttackCanComeOut()
        {
            var front = Parts(VfxIds.DriveRush, false).Where(p => !p.pinned).ToArray();
            Assert.IsNotEmpty(front);
            foreach (var part in front)
            {
                Assert.Greater(part.tail.Evaluate(FirstAttackFrame), 0f, part.name);
                Assert.LessOrEqual(part.to, 18f, part.name);
            }
        }

        [Test]
        public void NewRound_TakesThePaintOffTheScreen()
        {
            var spawner = _root.AddComponent<VfxSpawner>();
            spawner.Library = Library;
            var trail = spawner.Spawn(VfxIds.DriveRush, Vector3.zero);
            var kick = spawner.Spawn(VfxIds.DriveRushKick, Vector3.zero, true);
            Assert.IsTrue(trail.gameObject.activeSelf && kick.gameObject.activeSelf);
            spawner.CutPaint();
            Assert.IsFalse(trail.gameObject.activeSelf || kick.gameObject.activeSelf);
        }
    }
}
