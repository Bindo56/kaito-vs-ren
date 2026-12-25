using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Ren's coat against his legs: plays clips on the real model with the rope physics running, and looks at how much of the
    /// trousers that the coat covers in the stance comes through the cloth.
    /// Batch: CH_KEYS=key,key and CH_OUT=folder, -executeMethod ConceptHaus.Fighting.Editor.CoatReview.RenderBatch -quit; CH_BUILD=1 first makes the prefab again from the models.
    ///   coat.csv     per looked-at frame, in percent of the covered part: through (outside a cloth that is right behind it)
    ///                and bare (no cloth near); deep is how far the furthest point is through, in centimetres
    ///   coat_*.jpg   one column per frame: the fight camera, from ahead, from behind
    /// </summary>
    public static class CoatReview
    {
        const int Tile = 420, Columns = 8;
        const string Coat = "Coat_Ren", Trousers = "Trousers_Ren";
        /// <summary>How far off the leg cloth still counts as lying over it, and how far inside as pierced, in metres.</summary>
        const float Over = 0.35f, Inside = 0.10f;

        public struct Look { public float Through, Bare, Deep; }

        public static void RenderBatch()
        {
            if (System.Environment.GetEnvironmentVariable("CH_BUILD") == "1") ModularCharacterBuilder.BuildRen();
            string keys = System.Environment.GetEnvironmentVariable("CH_KEYS"), dir = System.Environment.GetEnvironmentVariable("CH_OUT");
            Debug.Log(Run(string.IsNullOrEmpty(keys) ? "LandingKneel" : keys, string.IsNullOrEmpty(dir) ? "Temp/CoatReview" : dir));
        }

        public static string Run(string keys, string dir, bool pictures = true)
        {
            Directory.CreateDirectory(dir);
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
            cam.backgroundColor = new Color(0.5f, 0.54f, 0.6f);
            cam.fieldOfView = 24f;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var csv = new StringBuilder("key,frame,through,bare,deep\n");
            var worst = new StringBuilder();
            using (var stage = new Stage())
            {
                foreach (var key in keys.Split(','))
                {
                    if (!stage.Set.TryGet(key, out var entry)) { Debug.LogWarning($"Coat review: no clip for {key}"); continue; }
                    int last = Mathf.RoundToInt(entry.clip.length * 60f), step = Mathf.Max(1, Mathf.CeilToInt(last / (float)Columns));
                    var shots = new List<Texture2D[]>();
                    stage.Settle();
                    var most = new Look();
                    for (int f = 0; f <= last; f++)
                    {
                        stage.Pose(key, f);
                        if (f % step != 0) continue;
                        var look = stage.Measure();
                        csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:0.0},{3:0.0},{4:0.0}", key, f, look.Through, look.Bare, look.Deep));
                        if (look.Through > most.Through) most = look;
                        if (!pictures || shots.Count == Columns) continue;
                        Vector3 at = stage.View.Model.GetBoneTransform(HumanBodyBones.Hips).position + Vector3.down * 0.2f;
                        shots.Add(new[] { Quaternion.Euler(4f, 0f, 0f), Quaternion.Euler(12f, -55f, 0f), Quaternion.Euler(12f, 50f, 0f) }.Select(turn =>
                        {
                            cam.transform.SetPositionAndRotation(at + turn * Vector3.back * 4.4f, turn);
                            cam.Render();
                            RenderTexture.active = rt;
                            var tex = new Texture2D(Tile, Tile, TextureFormat.RGB24, false);
                            tex.ReadPixels(new Rect(0, 0, Tile, Tile), 0, 0);
                            RenderTexture.active = null;
                            return tex;
                        }).ToArray());
                    }
                    worst.Append(string.Format(CultureInfo.InvariantCulture, " {0} {1:0.0}%/{2:0.0}cm", key, most.Through, most.Deep));
                    if (!pictures) continue;
                    var sheet = new Texture2D(Tile * shots.Count, Tile * 3, TextureFormat.RGB24, false);
                    for (int x = 0; x < shots.Count; x++)
                    for (int y = 0; y < 3; y++)
                    {
                        sheet.SetPixels32(x * Tile, (2 - y) * Tile, Tile, Tile, shots[x][y].GetPixels32());
                        Object.DestroyImmediate(shots[x][y]);
                    }
                    File.WriteAllBytes(Path.Combine(dir, $"coat_{key.Replace('.', '_')}.jpg"), sheet.EncodeToJPG(88));
                    Object.DestroyImmediate(sheet);
                }
            }
            File.WriteAllText(Path.Combine(dir, "coat.csv"), csv.ToString());
            EditorSettings.asyncShaderCompilation = async;
            return "Coat review:" + worst;
        }

        /// <summary>Ren on his own, posed clip frame by clip frame with the ropes keeping up.</summary>
        public sealed class Stage : System.IDisposable
        {
            public readonly FighterView View;
            public readonly FighterAnimationSet Set;
            readonly SpringBoneChain _ropes;
            readonly SkinnedMeshRenderer _coat, _legs;
            readonly Mesh _cloth = new Mesh(), _skin = new Mesh();
            readonly MeshCollider _target;
            readonly List<int> _covered = new List<int>();

            public Stage()
            {
                var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == "Ren");
                Set = entry.animations;
                View = new GameObject("Ren").AddComponent<FighterView>();
                View.SetCharacter(entry.model, Set, Color.white, Color.white);
                View.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                View.Model.GetComponent<ModularOutfit>().Refresh(); // Awake does not run in edit mode
                foreach (var smr in View.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.forceMatrixRecalculationPerRender = true; smr.updateWhenOffscreen = true; }
                _coat = View.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == Coat);
                _legs = View.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == Trousers);
                _target = new GameObject("Cloth") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<MeshCollider>();
                _ropes = View.GetComponentInChildren<SpringBoneChain>();
                _ropes.Build();
                Settle();
                Bake();
                var points = _skin.vertices;
                var normals = _skin.normals;
                bool both = Physics.queriesHitBackfaces;
                Physics.queriesHitBackfaces = true;
                for (int i = 0; i < points.Length; i++)
                    if (points[i].y > 0.3f && Hits(points[i], normals[i], 0.2f, out _)) _covered.Add(i);
                Physics.queriesHitBackfaces = both;
            }

            /// <summary>Into the stance, with the ropes at rest.</summary>
            public void Settle()
            {
                for (int f = 0; f < 45; f++) Pose(FighterAnimationSet.Keys.Idle, 0);
            }

            public void Pose(string key, int frame)
            {
                View.RenderStaged(Vector3.zero, 90f, key, null, frame / 60f + 1e-4f);
                _ropes.Advance(1f / 60f);
            }

            void Bake()
            {
                BakeOne(_coat, _cloth);
                BakeOne(_legs, _skin);
                _target.sharedMesh = null;
                _target.sharedMesh = _cloth;
            }

            static void BakeOne(SkinnedMeshRenderer smr, Mesh into)
            {
                smr.BakeMesh(into, true);
                var toWorld = smr.transform.localToWorldMatrix;
                into.vertices = into.vertices.Select(p => toWorld.MultiplyPoint3x4(p)).ToArray();
                into.normals = into.normals.Select(n => toWorld.MultiplyVector(n).normalized).ToArray();
                into.RecalculateBounds();
            }

            bool Hits(Vector3 from, Vector3 way, float reach, out float distance)
            {
                bool hit = _target.Raycast(new Ray(from, way), out var at, reach);
                distance = hit ? at.distance : 0f;
                return hit;
            }

            public Look Measure()
            {
                Bake();
                var points = _skin.vertices;
                var normals = _skin.normals;
                bool both = Physics.queriesHitBackfaces;
                Physics.queriesHitBackfaces = true;
                int through = 0, bare = 0;
                float deep = 0f;
                foreach (int i in _covered)
                {
                    if (Hits(points[i] + normals[i] * 0.001f, normals[i], Over, out _)) continue;
                    bare++;
                    if (!Hits(points[i], -normals[i], Inside, out float d)) continue;
                    through++;
                    deep = Mathf.Max(deep, d);
                }
                Physics.queriesHitBackfaces = both;
                return new Look { Through = 100f * through / _covered.Count, Bare = 100f * bare / _covered.Count, Deep = deep * 100f };
            }

            public void Dispose()
            {
                var field = typeof(FighterView).GetField("_animator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                (field.GetValue(View) as FighterAnimator)?.Dispose();
                Object.DestroyImmediate(View.gameObject);
                Object.DestroyImmediate(_target.gameObject);
                Object.DestroyImmediate(_cloth);
                Object.DestroyImmediate(_skin);
            }
        }
    }
}
