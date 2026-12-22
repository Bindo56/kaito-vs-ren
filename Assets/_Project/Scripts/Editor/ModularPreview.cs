using System.Collections.Generic;
using System.IO;
using System.Linq;
using ConceptHaus.Fighting.View.Outfit;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Review renders of the modular fighter, made in a scratch scene (nothing is saved):
    /// the outfit from four sides, the bare body with every piece off, the UV2 colour sweep part way through,
    /// and one frame of every clip under Art/Animations. PNGs go to $CH_OUT (default Temp/ModularPreview).
    /// Menu: Concept Haus > Modular > Render Review Shots. Batch: -executeMethod ...ModularPreview.RenderAll
    /// </summary>
    public static class ModularPreview
    {
        const int Width = 480, Height = 640;

        [MenuItem("Concept Haus/Modular/Render Review Shots")]
        public static void RenderAll()
        {
            var other = System.Environment.GetEnvironmentVariable("CH_PREFAB"); // compare with another model (e.g. the old Kaito.fbx)
            Render(string.IsNullOrEmpty(other) ? TestStageBuilder.KaitoModularPrefab : other);
        }

        public static void Render(string prefabPath)
        {
            var dir = System.Environment.GetEnvironmentVariable("CH_OUT");
            if (string.IsNullOrEmpty(dir)) dir = "Temp/ModularPreview";
            Directory.CreateDirectory(dir);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new System.Exception($"No prefab at {prefabPath}: run Concept Haus > Modular > Build Kaito");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool asyncShaders = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false; // or the first shots show placeholder shaders
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.36f, 0.35f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.15f);
            Light("Key", new Vector3(35f, 150f, 0f), 1.6f, new Color(1f, 0.96f, 0.9f), true);
            Light("Rim", new Vector3(20f, -20f, 0f), 1.0f, new Color(0.75f, 0.85f, 1f), false);

            var go = Object.Instantiate(prefab);
            var outfit = go.GetComponent<ModularOutfit>();
            var log = new List<string>();
            if (outfit != null)
            {
                outfit.Refresh(); // Awake does not run in edit mode
                log.Add($"pieces worn: {string.Join(", ", outfit.worn.Select(w => w.piece.name))}");
                log.Add($"body triangles drawn: {outfit.VisibleBodyTriangles}");
            }

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 24f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.21f, 0.23f);
            cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            void Shot(string name, float yaw, float focusY = 0.95f, float dist = 5.2f)
            {
                // no player loop runs here, so skinning must be recomputed on every render or the mesh follows Hips rigidly
                foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                    smr.forceMatrixRecalculationPerRender = true;
                var focus = new Vector3(0f, focusY, 0f);
                cam.transform.position = focus + Quaternion.Euler(4f, yaw, 0f) * new Vector3(0f, 0f, dist);
                cam.transform.LookAt(focus);
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            Shot("warmup", 0f);
            File.Delete(Path.Combine(dir, "warmup.png"));
            // the fighter faces +Z (Unity's Humanoid forward), so yaw 0 looks at the front
            // 1. outfit in the bind pose, four sides, and close-ups of the head and hands
            Shot("outfit_0", 0f); Shot("outfit_1", 45f); Shot("outfit_2", 135f); Shot("outfit_3", 180f);
            Shot("outfit_head", 20f, 1.62f, 1.6f);
            Shot("outfit_head_side", 100f, 1.62f, 1.6f); Shot("outfit_head_back", 170f, 1.58f, 1.6f);
            bool quick = System.Environment.GetEnvironmentVariable("CH_QUICK") == "1"; // outfit and head only
            if (!quick) {

            // 2. UV2 sweep, part way, both axes
            var tintMat = AssetDatabase.FindAssets("t:Material").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault(m => m != null && m.shader != null && m.shader.name == "ConceptHaus/VFX/BodyTint");
            if (tintMat != null)
            {
                var tint = go.AddComponent<FighterTint>();
                tint.Init(tintMat);
                tint.Preview(FighterTint.Look.SuperKaito, 1f);
                float[] fronts = { 0.25f, 0.55f, 0.85f };
                for (int i = 0; i < fronts.Length; i++)
                {
                    tint.PreviewSweep(fronts[i], FighterTint.FeetToHead);
                    Shot($"sweep_up_{i}", 30f);
                }
                tint.Preview(FighterTint.Look.Burnout, 1f);
                tint.PreviewSweep(0.45f, FighterTint.CoreToLimbs);
                Shot("sweep_out", 30f);
                tint.Preview(FighterTint.Look.None, 0f);
                Object.DestroyImmediate(tint);
            }
            else log.Add("no BodyTint material found: sweep shots skipped");

            // 3. one frame of every clip
            var animator = go.GetComponent<Animator>();
            log.Add($"animator human {animator.isHuman} avatar {(animator.avatar ? animator.avatar.name : "none")} valid {(animator.avatar && animator.avatar.isValid)} human {(animator.avatar && animator.avatar.isHuman)}");
            var clips = new List<(string, AnimationClip)>();
            foreach (var path in Directory.GetFiles("Assets/_Project/Art/Animations", "*.fbx", SearchOption.AllDirectories))
            {
                var p = path.Replace('\\', '/');
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview__"))
                        clips.Add(($"{Path.GetFileName(Path.GetDirectoryName(p))}_{Path.GetFileNameWithoutExtension(p)}", c));
            }
            var graph = PlayableGraph.Create("ModularPreview");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "pose", animator);
            foreach (var (name, clip) in clips)
            {
                var playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                output.SetSourcePlayable(playable);
                playable.SetTime(clip.length * 0.45f);
                graph.Evaluate(0f);
                log.Add($"{name}: L arm {animator.GetBoneTransform(HumanBodyBones.LeftUpperArm)?.localEulerAngles} R leg {animator.GetBoneTransform(HumanBodyBones.RightUpperLeg)?.localEulerAngles} human clip {clip.isHumanMotion}");
                Shot($"clip_{name}", 35f);
                playable.Destroy();
            }
            graph.Destroy();
            log.Add($"clips rendered: {clips.Count}");

            // 4. bare body: every piece off (clips have moved it, so back to the bind pose first)
            Object.DestroyImmediate(go);
            go = Object.Instantiate(prefab);
            outfit = go.GetComponent<ModularOutfit>();
            if (outfit != null)
            {
            foreach (var slot in outfit.worn.Select(w => w.piece.slot).Distinct().ToList())
                if (slot != "face" && slot != "hair" && slot != "underwear") outfit.Remove(slot);
            outfit.Refresh();
            log.Add($"bare body triangles drawn: {outfit.VisibleBodyTriangles}");
            Shot("bare_0", 20f); Shot("bare_1", 160f);
            }
            }

            File.WriteAllLines(Path.Combine(dir, "log.txt"), log);
            Object.DestroyImmediate(go);
            rt.Release();
            EditorSettings.asyncShaderCompilation = asyncShaders;
            Debug.Log("ModularPreview: " + string.Join(" | ", log));
        }

        static void Light(string name, Vector3 euler, float intensity, Color color, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Directional;
            l.transform.rotation = Quaternion.Euler(euler);
            l.intensity = intensity;
            l.color = color;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }
    }
}
