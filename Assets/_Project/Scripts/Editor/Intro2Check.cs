using System;
using System.IO;
using System.Linq;
using System.Text;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>Connects the clips of the second entrance and measures them on the stage.</summary>
    public static class Intro2Check
    {
        public static void Connect()
        {
            foreach (var who in new[] { "Kaito", "Ren" })
            {
                var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(who));
                var clip = AssetDatabase.LoadAllAssetsAtPath($"Assets/_Project/Art/Animations/{who}/Intro2.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
                int at = set.entries.FindIndex(e => e.key == FighterAnimationSet.Keys.Intro2);
                if (at < 0)
                {
                    at = set.entries.FindIndex(e => e.key == FighterAnimationSet.Keys.Intro) + 1;
                    set.entries.Insert(at, set.entries[at - 1]);
                }
                var entry = set.entries[at];
                entry.key = FighterAnimationSet.Keys.Intro2;
                entry.clip = clip;
                set.entries[at] = entry;
                EditorUtility.SetDirty(set);
                Debug.Log($"CHECK {who} clip {clip.name} {clip.length * 60:F1} frames");
            }
            AssetDatabase.SaveAssets();
        }

        public static void Batch()
        {
            AssetDatabase.ImportAsset(FighterModelPostprocessor.ModularBody, ImportAssetOptions.ForceUpdate);
            Connect();
            string dir = Environment.GetEnvironmentVariable("CH_OUT");
            Directory.CreateDirectory(dir);
            var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                HumanBodyBones.LeftToes, HumanBodyBones.RightToes };
            var csv = new StringBuilder("who,frame,lowest,lowL,lowR,kneeL,kneeR," + string.Join(",", bones.Select(b => $"{b}x,{b}y,{b}z,{b}qx,{b}qy,{b}qz,{b}qw")) + "\n");
            for (int player = 1; player <= 2; player++)
            {
                string who = player == 1 ? "Kaito" : "Ren";
                var go = new GameObject(who);
                var view = go.AddComponent<FighterView>();
                view.SetCharacter(AssetDatabase.LoadAssetAtPath<GameObject>(player == 1 ? TestStageBuilder.KaitoModel : TestStageBuilder.RenModel),
                    AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(who)), Color.white, Color.white);
                view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var skins = view.Model.GetComponentsInChildren<SkinnedMeshRenderer>();
                foreach (var s in skins) Debug.Log($"CHECK {who} skin {s.name}");
                var body = skins.First(s => s.name == "Body");
                var low = skins.Where(s => s.name == "Body" || s.name.StartsWith("Trousers") || s.name.StartsWith("Wraps")).ToArray();
                var mesh = new Mesh();
                for (int f = 0; f < 786; f++)
                {
                    MatchIntro.Second.Fighter((f + 0.01f) / 60f, player, out var p);
                    if (p.Take == 0) continue;
                    view.RenderStaged(p);
                    float[] lows = { 9f, 9f, 9f, 9f, 9f };
                    foreach (var s in low)
                    {
                        s.BakeMesh(mesh, true);
                        var v = mesh.vertices;
                        var w = s.sharedMesh.boneWeights;
                        var names = s.bones.Select(b => b == null ? "" : b.name).ToArray();
                        for (int i = 0; i < v.Length; i++)
                        {
                            float y = s.transform.TransformPoint(v[i]).y;
                            lows[0] = Mathf.Min(lows[0], y);
                            string n = names[w[i].boneIndex0];
                            int k = n is "LeftFoot" or "LeftToes" ? 1 : n is "RightFoot" or "RightToes" ? 2 : n is "LeftLowerLeg" ? 3 : n is "RightLowerLeg" ? 4 : 0;
                            lows[k] = Mathf.Min(lows[k], y);
                        }
                    }
                    csv.Append($"{who},{f}," + string.Join(",", lows.Select(x => x.ToString("F4"))));
                    foreach (var b in bones)
                    {
                        var t = view.Model.GetBoneTransform(b);
                        var a = t.position; var q = t.rotation;
                        csv.Append($",{a.x:F5},{a.y:F5},{a.z:F5},{q.x:F5},{q.y:F5},{q.z:F5},{q.w:F5}");
                    }
                    csv.Append('\n');
                }
                Object.DestroyImmediate(go);
            }
            File.WriteAllText(Path.Combine(dir, "motion.csv"), csv.ToString());
            Debug.Log("CHECK done");
        }
    }
}
