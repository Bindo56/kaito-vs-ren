using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Picks the outermost points of skin and clothes round every bone of a fighter and keeps them in the animation set, for
    /// <see cref="FloorContact"/>: the meshes themselves cannot be read in a build. Run again after a change of body or outfit.
    /// </summary>
    public static class SkinPoints
    {
        [MenuItem("Concept Haus/Animation/Refresh Skin Points")]
        public static void Refresh()
        {
            foreach (var entry in AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries)
            {
                if (entry.model == null || entry.animations == null) continue;
                entry.animations.skin = Of(entry.model);
                EditorUtility.SetDirty(entry.animations);
                Debug.Log($"{entry.animations.name}: {entry.animations.skin.Length} skin points");
            }
            AssetDatabase.SaveAssets();
        }

        static FloorContact.SkinPoint[] Of(GameObject prefab)
        {
            var body = Object.Instantiate(prefab);
            try
            {
                var outfit = body.GetComponent<ModularOutfit>();
                if (outfit != null) outfit.Refresh(); // drops the skin that clothes cover
                var animator = body.GetComponent<Animator>();
                var human = new Dictionary<Transform, HumanBodyBones>();
                for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
                    if (animator.GetBoneTransform(b) is { } t && t != null) human[t] = b;

                var ways = new List<Vector3>();
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    if (x != 0 || y != 0 || z != 0) ways.Add(new Vector3(x, y, z).normalized);

                var most = new Dictionary<(HumanBodyBones, int), (float Out, FloorContact.SkinPoint Point)>();
                foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = smr.sharedMesh;
                    if (mesh == null || !smr.enabled) continue;
                    var weights = mesh.boneWeights;
                    var binds = mesh.bindposes;
                    var points = mesh.vertices;
                    if (weights.Length == 0) continue;
                    // a loose tail of a coat or belt counts as fixed to the bone it hangs on
                    var bones = smr.bones.Select(b =>
                    {
                        var t = b;
                        while (t != null && !human.ContainsKey(t)) t = t.parent;
                        return t;
                    }).ToArray();
                    var intoBone = smr.bones.Select((b, i) => bones[i] == null ? Matrix4x4.identity : bones[i].worldToLocalMatrix * b.localToWorldMatrix * binds[i]).ToArray();
                    foreach (int i in mesh.triangles.Distinct())
                    {
                        var w = weights[i];
                        if (bones[w.boneIndex0] == null || smr.bones[w.boneIndex0].name.StartsWith(SpringBoneChain.Prefix)) continue; // tails look after themselves
                        var bone = human[bones[w.boneIndex0]];
                        var holds = new List<FloorContact.Hold>();
                        foreach (var (index, share) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) })
                            if (share > 0.01f && bones[index] != null) holds.Add(new FloorContact.Hold { bone = human[bones[index]], at = intoBone[index].MultiplyPoint3x4(points[i]), share = share });
                        float all = holds.Sum(h => h.share);
                        var point = new FloorContact.SkinPoint { bone = bone, holds = holds.Select(h => { h.share /= all; return h; }).ToArray() };
                        bool finger = bone >= HumanBodyBones.LeftThumbProximal && bone <= HumanBodyBones.RightLittleDistal;
                        for (int d = 0; d < ways.Count; d++)
                        {
                            if (finger && ways[d].x * ways[d].y * ways[d].z == 0f) continue; // eight are enough for a finger
                            float far = Vector3.Dot(point.holds[0].at, ways[d]);
                            if (!most.TryGetValue((bone, d), out var best) || far > best.Out) most[(bone, d)] = (far, point);
                        }
                    }
                }
                return most.OrderBy(m => m.Key.Item1).ThenBy(m => m.Key.Item2).Select(m => m.Value.Point).GroupBy(p => (p.bone, p.holds[0].at)).Select(g => g.First()).ToArray();
            }
            finally { Object.DestroyImmediate(body); }
        }
    }
}
