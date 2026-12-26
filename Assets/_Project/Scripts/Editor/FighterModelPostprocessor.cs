using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Import rules for fighter character FBX files under Art/Characters:
    /// Humanoid avatar, no root motion baked into the model, materials extracted per character.
    /// </summary>
    public class FighterModelPostprocessor : AssetPostprocessor
    {
        const string CharactersRoot = "Assets/_Project/Art/Characters/";
        /// <summary>Modular fighter: Body.fbx is the Humanoid; every other file there is a clothing piece on its skeleton.</summary>
        public const string ModularRoot = CharactersRoot + "Modular/";
        public const string ModularBody = ModularRoot + "Body.fbx";

        static bool IsModularPiece(string path) => path.StartsWith(ModularRoot) && path != ModularBody;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(CharactersRoot) || !assetPath.EndsWith(".fbx")) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.userData == "configured") return; // respect manual edits after first import

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true; // Blender Z-up -> Unity Y-up without a -90 X root rotation
            importer.importBlendShapes = assetPath == ModularBody; // the flesh of a closed fist
            importer.importBlendShapeNormals = ModelImporterNormals.None; // it only moves: the skin round it keeps its shading
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            if (assetPath == ModularBody)
                importer.isReadable = true; // ModularOutfit reads the UV3 hide bits to drop covered skin
            if (IsModularPiece(assetPath))
            {
                // pieces carry a copy of the skeleton only for binding: ModularOutfit moves them onto the body's bones
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            }
            importer.userData = "configured";
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(CharactersRoot) || !assetPath.EndsWith(".fbx")) return;
            if (IsModularPiece(assetPath)) return; // the modular prefab gets the solver once the ropes are grafted on
            if (assetPath == ModularBody) ShadeFace(root);
            // ropes (belt / headband tails) carry Phys_* bone chains: give the model the spring solver
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(ConceptHaus.Fighting.View.SpringBoneChain.Prefix)) continue;
                if (root.GetComponent<ConceptHaus.Fighting.View.SpringBoneChain>() == null)
                    root.AddComponent<ConceptHaus.Fighting.View.SpringBoneChain>();
                break;
            }
        }

        /// <summary>
        /// The lids and the grin turn the skin as well as moving it: without that a closed eye is lit like an open one. The
        /// fists keep the shading of the open hand.
        /// </summary>
        static void ShadeFace(GameObject root)
        {
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (mesh == null || mesh.GetBlendShapeIndex(ConceptHaus.Fighting.View.Outfit.ModularOutfit.LidsClosed) < 0) continue;
                var at = mesh.vertices;
                var triangles = mesh.triangles;
                var spots = new System.Collections.Generic.Dictionary<Vector3, int>();
                var spot = new int[at.Length];
                for (int i = 0; i < at.Length; i++) if (!spots.TryGetValue(at[i], out spot[i])) spots[at[i]] = spot[i] = spots.Count;
                var rest = Normals(at, triangles, spot, spots.Count);
                var shapes = new System.Collections.Generic.List<(string name, Vector3[] move, Vector3[] turn)>();
                for (int s = 0; s < mesh.blendShapeCount; s++)
                {
                    string name = mesh.GetBlendShapeName(s);
                    Vector3[] move = new Vector3[at.Length], turn = null;
                    mesh.GetBlendShapeFrameVertices(s, mesh.GetBlendShapeFrameCount(s) - 1, move, null, null);
                    if (!name.StartsWith("Fist"))
                    {
                        turn = new Vector3[at.Length];
                        var moved = new Vector3[at.Length];
                        for (int i = 0; i < at.Length; i++) moved[i] = at[i] + move[i];
                        var now = Normals(moved, triangles, spot, spots.Count);
                        for (int i = 0; i < at.Length; i++)
                        {
                            Vector3 d = now[spot[i]] - rest[spot[i]];
                            turn[i] = d.sqrMagnitude > 1e-8f ? d : Vector3.zero;
                        }
                    }
                    shapes.Add((name, move, turn));
                }
                mesh.ClearBlendShapes();
                foreach (var (name, move, turn) in shapes) mesh.AddBlendShapeFrame(name, 100f, move, turn, null);
            }
        }

        static Vector3[] Normals(Vector3[] at, int[] triangles, int[] spot, int count)
        {
            var sum = new Vector3[count];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 n = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
                sum[spot[a]] += n; sum[spot[b]] += n; sum[spot[c]] += n;
            }
            for (int i = 0; i < count; i++) { float l = sum[i].magnitude; sum[i] = l > 1e-14f ? sum[i] / l : Vector3.zero; }
            return sum;
        }

        /// <summary>
        /// Rebuilds the Humanoid mapping of every fighter FBX from bone names (the rig uses Unity's
        /// Humanoid names without spaces, fingers included). Eyes are left unmapped on purpose: the
        /// auto-mapper would otherwise take the headband rope bones as eyes. Run after adding bones.
        /// </summary>
        [MenuItem("Concept Haus/Remap Fighter Avatars")]
        public static void RemapFighterAvatars()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { CharactersRoot.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".fbx")) RemapAvatar(path);
            }
        }

        /// <summary>Rebuilds one fighter FBX's Humanoid mapping and T-pose (see <see cref="RemapFighterAvatars"/>).</summary>
        public static bool RemapAvatar(string path)
        {
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (importer == null || model == null || importer.animationType != ModelImporterAnimationType.Human) return false;

                var transforms = model.GetComponentsInChildren<Transform>(true);
                var names = new System.Collections.Generic.HashSet<string>();
                foreach (var t in transforms) names.Add(t.name);
                var human = new System.Collections.Generic.List<HumanBone>();
                foreach (var humanName in HumanTrait.BoneName)
                {
                    var boneName = humanName.Replace(" ", "");
                    if (!names.Contains(boneName)) continue;
                    human.Add(new HumanBone { humanName = humanName, boneName = boneName,
                                              limit = new HumanLimit { useDefaultValues = true } });
                }
                // The fighters are modelled in an A-pose (upper arms ~55 degrees down). Humanoid retargeting
                // treats the skeleton's rest pose as the T-pose, so the rest pose handed to the avatar is
                // straightened into a true T-pose first: arms horizontal, legs vertical. Without this every
                // retargeted arm motion lands ~55 degrees low and guards and punches sink into the body.
                var clone = Object.Instantiate(model);
                clone.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    var bones = new System.Collections.Generic.Dictionary<string, Transform>();
                    foreach (var t in clone.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
                    EnforceTPose(bones);
                    var cloneTransforms = clone.GetComponentsInChildren<Transform>(true);
                    var skeleton = new SkeletonBone[cloneTransforms.Length];
                    for (int i = 0; i < cloneTransforms.Length; i++)
                    {
                        var t = cloneTransforms[i];
                        // Quantized so the avatar, and every clip meta that copies it, is byte-stable: copies of
                        // the same FBX in different folders import with ~1e-5 float noise otherwise.
                        skeleton[i] = new SkeletonBone { name = i == 0 ? model.name : t.name,
                                                         position = Quantize(t.localPosition, 1e4f),
                                                         rotation = Quantize(t.localRotation),
                                                         scale = Quantize(t.localScale, 1e4f) };
                    }
                    var hd0 = importer.humanDescription;
                    hd0.skeleton = skeleton;
                    importer.humanDescription = hd0;
                }
                finally { Object.DestroyImmediate(clone); }
                var hd = importer.humanDescription;
                hd.human = human.ToArray();
                importer.humanDescription = hd;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = false;
                importer.SaveAndReimport();
                Debug.Log($"{path}: mapped {human.Count} Humanoid bones");
            }
            return true;
        }

        static float Q(float v, float steps)
        {
            float r = Mathf.Round(v * steps) / steps;
            return r == 0f ? 0f : r; // -0 compares equal to 0; store +0 so the meta text is stable
        }

        static Vector3 Quantize(Vector3 v, float steps) => new Vector3(Q(v.x, steps), Q(v.y, steps), Q(v.z, steps));

        static Quaternion Quantize(Quaternion q)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); // one sign convention
            return new Quaternion(Q(q.x, 1e4f), Q(q.y, 1e4f), Q(q.z, 1e4f), Q(q.w, 1e4f));
        }

        static void Align(System.Collections.Generic.Dictionary<string, Transform> b, string bone, string child, Vector3 dir)
        {
            if (!b.TryGetValue(bone, out var t) || !b.TryGetValue(child, out var c)) return;
            var cur = c.position - t.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            t.rotation = Quaternion.FromToRotation(cur, dir) * t.rotation;
        }

        static void EnforceTPose(System.Collections.Generic.Dictionary<string, Transform> b)
        {
            var root = b["Hips"].root;
            var down = -root.up;
            foreach (var side in new[] { "Left", "Right" })
            {
                // outward = the direction this side's arm already points, flattened onto the root's right axis
                var outward = Vector3.Project(b[side + "LowerArm"].position - b[side + "UpperArm"].position, root.right).normalized;
                Align(b, side + "UpperArm", side + "LowerArm", outward);
                Align(b, side + "LowerArm", side + "Hand", outward);
                Align(b, side + "Hand", side + "MiddleProximal", outward);
                Align(b, side + "UpperLeg", side + "LowerLeg", down);
                Align(b, side + "LowerLeg", side + "Foot", down);
            }
        }
    }
}
