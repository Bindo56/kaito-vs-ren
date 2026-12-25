using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Close look at the hands: every clip of both fighters on the real models, without an opponent.
    /// Options (string, space separated): out=dir only=regex fighters=Kaito,Ren pictures=1 every=n
    ///   hands.csv            wrist bend, knuckle and palm direction of both hands at each looked-at frame
    ///   Kaito_5LP_f003.jpg   that frame: left hand from the fight camera and from the front, then the right hand
    /// With angles=1 the pictures are large, one per hand (Kaito_5LP_f003_L.png): fight camera, thumb side, front, palm side.
    /// With shape=1 fists.csv holds the shape of both hands at the same frames, see <see cref="Shape"/>.
    /// With every=n, all clip frames n apart instead of the start, strike and recovery.
    /// </summary>
    public static class HandReview
    {
        const int Tile = 260;

        /// <summary>
        /// One hand in the fighter's own space (x right, y up, z towards the opponent). Knuckles: from the wrist to the
        /// middle knuckle. Thumb: across the knuckles to the index finger's side. Palm: the way the palm faces.
        /// </summary>
        public struct Hand
        {
            public Vector3 Forearm, Knuckles, Thumb, Palm;
            /// <summary>Angle in degrees between the forearm and the back of the hand; 0 is a straight wrist.</summary>
            public float Bend => Vector3.Angle(Forearm, Knuckles);
        }

        /// <summary>
        /// How well a hand is closed, measured on its skin, in centimetres. Tips: from each fingertip, index to little finger,
        /// to the nearest skin of the palm. Thumb: from the end of the thumb to the middle segments of the index and middle
        /// fingers. ThumbOver: how far it lies outside them, away from the palm. Hole: how deep a look from the thumb side
        /// gets into the fist before it meets skin.
        /// </summary>
        public struct Shape
        {
            public float[] Tips;
            public float Thumb, ThumbOver, Hole;
        }

        static readonly string[] Fingers = { "Index", "Middle", "Ring", "Little" };

        static HumanBodyBones Bone(bool left, string name) => (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), (left ? "Left" : "Right") + name);

        public static Shape MeasureShape(Animator model, ModularOutfit outfit, bool left)
        {
            var body = outfit.body;
            var hand = Measure(model, model.transform.root, left);
            Vector3 World(Vector3 v) => model.transform.root.TransformDirection(v);
            Vector3 forward = World(hand.Knuckles), thumbSide = World(hand.Thumb), palm = World(hand.Palm);
            Vector3 At(string bone) => model.GetBoneTransform(Bone(left, bone)).position;

            var bones = body.bones;
            var names = new int[bones.Length]; // 1 palm, 2..5 fingertips, 6 thumb tip, 7 the rest of the hand
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == model.GetBoneTransform(Bone(left, "Hand"))) names[i] = 1;
                else if (bones[i] == model.GetBoneTransform(Bone(left, "ThumbDistal"))) names[i] = 6;
                else
                    for (int f = 0; f < 4; f++)
                    {
                        if (bones[i] == model.GetBoneTransform(Bone(left, Fingers[f] + "Distal"))) names[i] = 2 + f;
                        else if (bones[i] == model.GetBoneTransform(Bone(left, Fingers[f] + "Proximal")) || bones[i] == model.GetBoneTransform(Bone(left, Fingers[f] + "Intermediate"))) names[i] = 7;
                    }
                if (bones[i] == model.GetBoneTransform(Bone(left, "ThumbProximal")) || bones[i] == model.GetBoneTransform(Bone(left, "ThumbIntermediate"))) names[i] = 7;
            }

            var skin = outfit.SourceMesh;
            var baked = new Mesh();
            body.BakeMesh(baked, true);
            var vertices = baked.vertices;
            Object.DestroyImmediate(baked);
            var weights = skin.boneWeights;
            var part = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                part[i] = names[weights[i].boneIndex0];
                vertices[i] = body.transform.TransformPoint(vertices[i]);
            }

            Vector3 wrist = At("Hand");
            var palmSkin = new List<Vector3>();
            for (int i = 0; i < vertices.Length; i++)
                if (part[i] == 1 && Vector3.Dot(vertices[i] - wrist, forward) > 0.035f && Vector3.Dot(vertices[i] - wrist, palm) > -0.005f) palmSkin.Add(vertices[i]);

            var shape = new Shape { Tips = new float[4] };
            for (int f = 0; f < 4; f++)
            {
                shape.Tips[f] = float.MaxValue;
                for (int i = 0; i < vertices.Length; i++)
                    if (part[i] == 2 + f)
                        foreach (var q in palmSkin) shape.Tips[f] = Mathf.Min(shape.Tips[f], (vertices[i] - q).sqrMagnitude);
                shape.Tips[f] = Mathf.Sqrt(shape.Tips[f]) * 100f;
            }

            Transform distal = model.GetBoneTransform(Bone(left, "ThumbDistal"));
            Vector3 joint = distal.position, end = joint;
            for (int i = 0; i < vertices.Length; i++)
                if (part[i] == 6 && (vertices[i] - joint).sqrMagnitude > (end - joint).sqrMagnitude) end = vertices[i];
            shape.Thumb = float.MaxValue;
            for (int f = 0; f < 2; f++)
                for (int k = 0; k <= 8; k++)
                {
                    Vector3 q = Vector3.Lerp(At(Fingers[f] + "Intermediate"), At(Fingers[f] + "Distal"), k / 8f);
                    float gap = Vector3.Distance(q, end) * 100f;
                    if (gap >= shape.Thumb) continue;
                    shape.Thumb = gap;
                    shape.ThumbOver = Vector3.Dot(end - q, palm) * 100f;
                }

            // a look into the fist from the thumb side, at the space the index finger folds round
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = vertices };
            var triangles = new List<int>();
            for (int m = 0; m < skin.subMeshCount; m++)
            {
                var all = skin.GetTriangles(m);
                for (int i = 0; i < all.Length; i += 3)
                    if (part[all[i]] != 0 && part[all[i + 1]] != 0 && part[all[i + 2]] != 0) { triangles.Add(all[i]); triangles.Add(all[i + 1]); triangles.Add(all[i + 2]); }
            }
            mesh.SetTriangles(triangles, 0);
            var target = new GameObject("Fist") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<MeshCollider>();
            target.sharedMesh = mesh;
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            Vector3 knuckle = At("IndexProximal"), fold = At("IndexIntermediate");
            float outside = Mathf.Max(Vector3.Dot(knuckle, thumbSide), Vector3.Dot(fold, thumbSide)) + 0.008f;
            for (float u = -0.035f; u <= 0.0001f; u += 0.0025f)
                for (float v = 0.15f; v <= 0.95f; v += 0.1f)
                {
                    Vector3 from = Vector3.Lerp(knuckle, fold, v) + forward * u;
                    from += thumbSide * (outside - Vector3.Dot(from, thumbSide) + 0.05f);
                    float deep = target.Raycast(new Ray(from, -thumbSide), out var hit, 0.2f) ? hit.distance - 0.05f : 0.1f;
                    shape.Hole = Mathf.Max(shape.Hole, deep * 100f);
                }
            Physics.queriesHitBackfaces = backfaces;
            Object.DestroyImmediate(target.gameObject);
            Object.DestroyImmediate(mesh);
            return shape;
        }

        /// <summary>The way the hips face, in degrees about the vertical, to tell a spin of the body from a roll of the arm.</summary>
        static float Heading(Animator model, Transform space)
        {
            Vector3 across = space.InverseTransformPoint(model.GetBoneTransform(HumanBodyBones.RightUpperLeg).position)
                           - space.InverseTransformPoint(model.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position);
            return Mathf.Atan2(-across.z, across.x) * Mathf.Rad2Deg;
        }

        public static Hand Measure(Animator model, Transform space, bool left)
        {
            Vector3 At(HumanBodyBones l, HumanBodyBones r) => space.InverseTransformPoint(model.GetBoneTransform(left ? l : r).position);
            Vector3 elbow = At(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm), wrist = At(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
            Vector3 middle = At(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
            Vector3 index = At(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal), little = At(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal);
            var h = new Hand { Forearm = (wrist - elbow).normalized, Knuckles = (middle - wrist).normalized };
            h.Thumb = Vector3.ProjectOnPlane(index - little, h.Knuckles).normalized;
            h.Palm = Vector3.Cross(h.Knuckles, h.Thumb) * (left ? -1f : 1f);
            return h;
        }

        /// <summary>For batch mode: runs the options in CH_HANDS; with CH_BUILD=1 the fighters are put together again first.</summary>
        public static void RunBatch()
        {
            if (System.Environment.GetEnvironmentVariable("CH_BUILD") == "1") ModularCharacterBuilder.BuildBoth();
            Debug.Log("review: " + Run(System.Environment.GetEnvironmentVariable("CH_HANDS")));
        }

        public static string Run(string options)
        {
            var o = options.Split(' ').Where(x => x.Contains('=')).ToDictionary(x => x.Substring(0, x.IndexOf('=')), x => x.Substring(x.IndexOf('=') + 1));
            string Get(string key, string fallback) => o.TryGetValue(key, out var v) ? v : fallback;
            string dir = Get("out", "Temp/HandReview");
            Directory.CreateDirectory(dir);
            var only = new Regex(Get("only", "."));
            bool pictures = Get("pictures", "0") == "1";
            bool angles = Get("angles", "0") == "1", shapes = Get("shape", "0") == "1";
            int every = int.Parse(Get("every", "0"));
            var clock = System.Diagnostics.Stopwatch.StartNew();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool async = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.62f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.4f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.17f);
            var sun = new GameObject("Key").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f; sun.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.01f;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var csv = new StringBuilder("fighter,key,frame,phase,hand,bend,knF,knU,knR,thF,thU,thR,paF,paU,paR,foF,foU,foR,wF,wU,wR,heading,kF,kU,kR,hF,hU,hR\n");
            var fists = new StringBuilder("fighter,key,frame,phase,hand,index,middle,ring,little,thumb,thumbOver,hole\n");
            int count = 0;
            try
            {
                foreach (var name in Get("fighters", "Kaito,Ren").Split(','))
                {
                    var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == name);
                    var view = new GameObject(name).AddComponent<FighterView>();
                    view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                    view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var outfit = view.Model.GetComponent<ModularOutfit>();
                    if (outfit != null) outfit.Refresh(); // Awake does not run in edit mode
                    foreach (var smr in view.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.forceMatrixRecalculationPerRender = true; smr.updateWhenOffscreen = true; }

                    foreach (var e in entry.animations.entries)
                    {
                        if (e.clip == null || !only.IsMatch(e.key)) continue;
                        foreach (var (frame, phase) in Frames(e, every))
                        {
                            view.RenderStaged(Vector3.zero, 90f, e.key, null, frame / 60f + 1e-4f);
                            for (int side = 0; side < 2; side++)
                            {
                                var h = Measure(view.Model, view.transform, side == 0);
                                Vector3 w = view.transform.InverseTransformPoint(view.Model.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position);
                                Vector3 Place(HumanBodyBones bone) => view.transform.InverseTransformPoint(view.Model.GetBoneTransform(bone).position);
                                Vector3 knuckle = Place(side == 0 ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal), head = Place(HumanBodyBones.Head);
                                csv.AppendLine(string.Join(",", name, e.key, frame, phase, side == 0 ? "L" : "R", h.Bend.ToString("0", CultureInfo.InvariantCulture),
                                    Text(h.Knuckles), Text(h.Thumb), Text(h.Palm), Text(h.Forearm), Text(w), Heading(view.Model, view.transform).ToString("0", CultureInfo.InvariantCulture),
                                    Text(knuckle), Text(head)));
                                if (shapes)
                                {
                                    var f = MeasureShape(view.Model, outfit, side == 0);
                                    fists.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5:0.00},{6:0.00},{7:0.00},{8:0.00},{9:0.00},{10:0.00},{11:0.00}",
                                        name, e.key, frame, phase, side == 0 ? "L" : "R", f.Tips[0], f.Tips[1], f.Tips[2], f.Tips[3], f.Thumb, f.ThumbOver, f.Hole));
                                }
                                if (angles) ShootAngles(cam, view, h, side == 0, Path.Combine(dir, $"{name}_{e.key.Replace('.', '_')}_f{frame:000}_{(side == 0 ? "L" : "R")}.png"));
                            }
                            if (pictures) Shoot(cam, rt, view, Path.Combine(dir, $"{name}_{e.key.Replace('.', '_')}_f{frame:000}.jpg"));
                            count++;
                        }
                    }
                    var field = typeof(FighterView).GetField("_animator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    (field.GetValue(view) as FighterAnimator)?.Dispose();
                    Object.DestroyImmediate(view.gameObject);
                }
            }
            finally
            {
                EditorSettings.asyncShaderCompilation = async;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
            }
            File.WriteAllText(Path.Combine(dir, "hands.csv"), csv.ToString());
            if (shapes) File.WriteAllText(Path.Combine(dir, "fists.csv"), fists.ToString());
            return $"{count} poses in {clock.Elapsed.TotalSeconds:0} s, {dir}";
        }

        static string Text(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.00},{1:0.00},{2:0.00}", v.z, v.y, v.x);

        static IEnumerable<(int, string)> Frames(FighterAnimationSet.Entry e, int every)
        {
            int last = Mathf.RoundToInt(e.clip.length * 60f);
            if (every > 0)
            {
                for (int f = 0; f <= last; f += every) yield return (f, "sweep");
                yield break;
            }
            if (e.HasStrikeMarkers)
            {
                yield return (Mathf.Max(0, e.strikeStart - 3), "startup");
                yield return (e.strikeStart, "contact");
                if (e.strikeEnd > e.strikeStart + 3) yield return ((e.strikeStart + e.strikeEnd) / 2, "active");
                yield return (e.strikeEnd + (last - e.strikeEnd) * 2 / 5, "recovery");
                yield break;
            }
            yield return (0, "start");
            yield return (last / 3, "early");
            yield return (last * 2 / 3, "late");
        }

        const int LargeTile = 560;

        /// <summary>One hand, large: from the fight camera, the thumb side, the front and the palm side.</summary>
        static void ShootAngles(Camera cam, FighterView view, Hand hand, bool left, string path)
        {
            var target = cam.targetTexture;
            var rt = new RenderTexture(LargeTile, LargeTile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            Vector3 World(Vector3 v) => view.transform.TransformDirection(v).normalized;
            Vector3 knuckles = World(hand.Knuckles), thumb = World(hand.Thumb), palm = World(hand.Palm);
            Vector3 middle = view.Model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position - knuckles * 0.025f + palm * 0.015f;
            var from = new[] { new Vector3(0f, 0f, -1f), thumb, knuckles, palm };
            var up = new[] { Vector3.up, -palm, -palm, thumb };
            var sheet = new Texture2D(LargeTile * 4, LargeTile, TextureFormat.RGB24, false);
            var sun = Object.FindFirstObjectByType<Light>().transform;
            var light = sun.rotation;
            for (int i = 0; i < 4; i++)
            {
                cam.orthographicSize = 0.09f;
                cam.nearClipPlane = i == 0 ? 0.01f : 0.2f; // past whatever the hand is held in front of
                cam.farClipPlane = 6f;
                cam.transform.SetPositionAndRotation(middle + from[i] * 0.3f, Quaternion.LookRotation(-from[i], up[i]));
                sun.rotation = Quaternion.LookRotation(cam.transform.TransformDirection(new Vector3(0.45f, -0.6f, 1f)));
                cam.Render();
                var before = RenderTexture.active;
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, LargeTile, LargeTile), i * LargeTile, 0);
                RenderTexture.active = before;
            }
            sun.rotation = light;
            cam.targetTexture = target;
            Object.DestroyImmediate(rt);
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }

        /// <summary>Left hand from the fight camera and from the front, then the right hand the same way.</summary>
        static void Shoot(Camera cam, RenderTexture rt, FighterView view, string path)
        {
            var sheet = new Texture2D(Tile * 4, Tile, TextureFormat.RGB24, false);
            for (int i = 0; i < 4; i++)
            {
                bool left = i < 2;
                Vector3 at = view.Model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
                Vector3 from = i % 2 == 0 ? new Vector3(0f, 0f, -1f) : new Vector3(1f, 0.25f, -0.25f).normalized;
                cam.orthographicSize = 0.21f;
                cam.nearClipPlane = i == 0 ? 0.01f : 0.2f; // past whatever the hand is held in front of
                cam.farClipPlane = 6f;
                cam.transform.SetPositionAndRotation(at + from * 0.45f, Quaternion.LookRotation(-from));
                cam.Render();
                var before = RenderTexture.active;
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, Tile, Tile), i * Tile, 0);
                RenderTexture.active = before;
            }
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToJPG(88));
            Object.DestroyImmediate(sheet);
        }
    }
}
