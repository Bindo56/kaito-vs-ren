using System.IO;
using System.Linq;
using System.Reflection;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Every effect is 3D paint. These fail when a flat glowing billboard, an old material or a leftover effect comes back.</summary>
    public class PaintedLookTests
    {
        const string Art = "Assets/_Project/Art", Effects = Art + "/VFX";
        static readonly string[] Painted =
        {
            "ConceptHaus/VFX/Fire", "ConceptHaus/VFX/Ember", "ConceptHaus/VFX/Paint", "ConceptHaus/VFX/PaintLetters",
            "ConceptHaus/VFX/BodyFire", "ConceptHaus/VFX/BodyKi", "ConceptHaus/VFX/BodyPaint", "ConceptHaus/VFX/BodyTint",
            "ConceptHaus/Screen/InkWipe", "ConceptHaus/Screen/SpeedLines",
            // no paint, but the set of the second match entrance: the light behind the dark shapes and the other half of the split picture
            "ConceptHaus/VFX/IntroGlow", "ConceptHaus/VFX/IntroSplit",
            // the fighters themselves, in ink, ice and coal
            "ConceptHaus/VFX/FinisherBody",
        };

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        static string[] Ids => typeof(VfxIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()).ToArray();

        static T[] All<T>(string folder) where T : Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(AssetDatabase.LoadAssetAtPath<T>).Where(a => a != null).ToArray();

        [Test]
        public void Library_HoldsEveryEffectOnce_AndNoOthers()
        {
            CollectionAssert.AreEquivalent(Ids, Library.Entries.Select(e => e.id));
            CollectionAssert.AreEquivalent(Library.Entries.Select(e => AssetDatabase.GetAssetPath(e.prefab)),
                AssetDatabase.FindAssets("t:Prefab", new[] { Effects }).Select(AssetDatabase.GUIDToAssetPath), "an effect prefab that nothing shows");
        }

        [Test]
        public void Effects_AreMeshesInPaint([ValueSource(nameof(Ids))] string id)
        {
            foreach (var r in Library.Get(id).GetComponentsInChildren<Renderer>(true))
            {
                Assert.IsTrue(r is MeshRenderer || r is SkinnedMeshRenderer || r is ParticleSystemRenderer, $"{r.name} is a {r.GetType().Name}");
                if (r is ParticleSystemRenderer p)
                {
                    Assert.AreEqual(ParticleSystemRenderMode.Mesh, p.renderMode, r.name);
                    Assert.IsNotNull(p.mesh, r.name);
                }
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, r.name);
                    CollectionAssert.Contains(Painted, m.shader.name, $"{r.name}: {m.name}");
                }
            }
        }

        [Test]
        public void EffectMaterials_AllUseThePaintShaders()
        {
            foreach (var m in All<Material>(Effects)) CollectionAssert.Contains(Painted, m.shader.name, m.name);
        }

        [Test]
        public void NoParticleMaterialIsLeftInTheArtFolder()
        {
            foreach (var m in All<Material>(Art)) StringAssert.DoesNotContain("Particle", m.shader.name, m.name);
        }

        [Test]
        public void EffectMaterials_AreAllInUse()
        {
            var used = AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(Library), true).ToHashSet();
            foreach (string guid in AssetDatabase.FindAssets("t:Material t:Texture2D t:Shader", new[] { Effects }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                CollectionAssert.Contains(used, path, Path.GetFileName(path));
            }
        }
    }
}
