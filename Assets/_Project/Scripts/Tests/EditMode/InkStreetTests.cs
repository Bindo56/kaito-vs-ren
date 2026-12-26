using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ConceptHaus.Fighting.Editor.Stage;
using ConceptHaus.Fighting.View.Stage;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The ink street: that it is put together completely, and that it answers to what happens in the fight.</summary>
    public class InkStreetTests
    {
        GameObject _go;
        InkStreet _street;

        [SetUp]
        public void Open()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InkStreetBuilder.PrefabPath);
            Assert.IsNotNull(prefab, "Concept Haus > Stage > Build Ink Street has not been run");
            _go = Object.Instantiate(prefab);
            _street = _go.GetComponent<InkStreet>();
        }

        [TearDown]
        public void Close() => Object.DestroyImmediate(_go);

        [Test]
        public void EveryPartIsDrawnInInkWithItsPicture()
        {
            var parts = _go.GetComponentsInChildren<MeshRenderer>(true);
            Assert.GreaterOrEqual(parts.Length, 9);
            foreach (var part in parts)
            {
                Assert.IsNotNull(part.GetComponent<MeshFilter>().sharedMesh, part.name);
                foreach (var m in part.sharedMaterials)
                {
                    Assert.AreEqual(InkStreetBuilder.ShaderName, m.shader.name, part.name);
                    Assert.IsNotNull(m.GetTexture("_Paper"), m.name);
                    if (part.name == "Sky") continue;
                    var art = m.GetTexture("_Art");
                    Assert.IsNotNull(art, m.name);
                    Assert.LessOrEqual(Mathf.Max(art.width, art.height), 1024, art.name);
                }
            }
        }

        [Test]
        public void TheNarrowStreetRunsAwayFromTheCameraAndTheOtherSideIsBehindIt()
        {
            Bounds Of(string part) => _go.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == part).sharedMesh.bounds;
            Assert.Greater(Of("Street").max.z, 60f);
            Assert.Less(Of("Back").max.z, -10f);
            Assert.That(Of("Ground").max.y, Is.InRange(0.05f, 0.2f)); // the pavement
            Assert.That(Of("Front").min.z, Is.GreaterThan(3f), "nothing stands where the fight is");
        }

        [Test]
        public void AJabLeavesTheBirdsAloneAndAHardHitSendsThemUpOnce()
        {
            _street.Strike(Vector3.up, 0.12f, 1f, Color.blue, Color.white);
            Assert.Greater(_street.SinceBurst, InkStreet.Quiet);
            Assert.AreEqual(0, _street.PaintOnFloor);
            _street.Strike(Vector3.up, 1f, 1f, Color.blue, Color.white);
            Assert.AreEqual(0f, _street.SinceBurst);
            _street.Advance(2f);
            _street.Strike(Vector3.up, 1f, 1f, Color.blue, Color.white);
            Assert.AreEqual(2f, _street.SinceBurst, 0.001f, "still in the air");
        }

        [Test]
        public void PaintStaysOnTheFloorUntilTheRoundIsOverAndABlockLeavesNone()
        {
            _street.Strike(Vector3.up, 1f, 1f, Color.blue, Color.white, true);
            Assert.AreEqual(0, _street.PaintOnFloor);
            for (int i = 0; i < 40; i++) _street.Strike(Vector3.up, 1f, 1f, Color.blue, Color.white);
            int most = _street.PaintOnFloor;
            Assert.That(most, Is.InRange(10, 40), "the oldest makes way");
            _street.Advance(30f);
            Assert.AreEqual(most, _street.PaintOnFloor);
            _street.Clean();
            Assert.AreEqual(0, _street.PaintOnFloor);
            _street.Advance(1f);
            Assert.IsFalse(_go.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Floor Paint" && r.enabled));
        }

        [Test]
        public void ASuperTurnsTheStreetAndAnEntranceTakesItBack()
        {
            _street.Negative(true, Vector3.up);
            _street.Advance(0.1f);
            Assert.IsTrue(_street.IsNegative);
            _street.Show(InkStreet.Mood.Night);
            Assert.IsFalse(_street.IsNegative);
            _street.Show(InkStreet.Mood.Away);
            Assert.IsFalse(_go.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == "Front" && r.gameObject.activeInHierarchy));
            _street.Show(InkStreet.Mood.Fight);
            Assert.IsTrue(_go.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Front").gameObject.activeInHierarchy);
        }

        [Test]
        public void TheCrowdRisesWithTheHitsAndCalmsDown()
        {
            float calm = _street.Cheer;
            _street.Strike(Vector3.up, 1f, 1f, Color.blue, Color.white);
            Assert.Greater(_street.Cheer, calm + 0.2f);
            _street.Advance(10f);
            Assert.AreEqual(calm, _street.Cheer, 0.001f);
        }
    }
}
