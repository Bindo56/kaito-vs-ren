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

        public static string Run(string options)
        {
            var o = options.Split(' ').Where(x => x.Contains('=')).ToDictionary(x => x.Substring(0, x.IndexOf('=')), x => x.Substring(x.IndexOf('=') + 1));
            string Get(string key, string fallback) => o.TryGetValue(key, out var v) ? v : fallback;
            string dir = Get("out", "Temp/HandReview");
            Directory.CreateDirectory(dir);
            var only = new Regex(Get("only", "."));
            bool pictures = Get("pictures", "0") == "1";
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

            var csv = new StringBuilder("fighter,key,frame,phase,hand,bend,knF,knU,knR,thF,thU,thR,paF,paU,paR,foF,foU,foR,wF,wU,wR\n");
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
                                csv.AppendLine(string.Join(",", name, e.key, frame, phase, side == 0 ? "L" : "R", h.Bend.ToString("0", CultureInfo.InvariantCulture),
                                    Text(h.Knuckles), Text(h.Thumb), Text(h.Palm), Text(h.Forearm), Text(w)));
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
                cam.nearClipPlane = 0.01f;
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
