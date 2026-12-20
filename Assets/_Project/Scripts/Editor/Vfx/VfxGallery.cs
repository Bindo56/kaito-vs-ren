using System.IO;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Renders every effect in the VFX library to PNG strips (three moments each) in an empty preview scene
    /// with a stand-in fighter, so effects can be reviewed without entering Play Mode.
    /// Menu: Concept Haus > VFX > Capture VFX Gallery (writes to Library/VfxGallery).
    /// </summary>
    public static class VfxGallery
    {
        const int TileW = 400, TileH = 300;

        [MenuItem("Concept Haus/VFX/Capture VFX Gallery")]
        public static void CaptureMenu() => Capture(Path.GetFullPath("Library/VfxGallery"));

        public static string Capture(string outDir)
        {
            Directory.CreateDirectory(outDir);
            // new scene first: opening it unloads unused assets, which would drop an already loaded library
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(VfxLibraryBuilder.LibraryPath);
            if (lib == null) return "No VFX library; build it first.";
            var cam = BuildStage();
            var rt = new RenderTexture(TileW, TileH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tile = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);

            int count = 0;
            foreach (var entry in lib.Entries)
            {
                if (entry.prefab == null) continue;
                var fx = (VfxEffect)PrefabUtility.InstantiatePrefab(entry.prefab);
                fx.transform.position = fx.PreviewOffset;
                float d = entry.prefab.Duration;
                float[] times = entry.prefab.Loop ? new[] { 0.25f, 0.55f, 0.85f } : new[] { 0.04f, d * 0.22f, d * 0.5f };

                var strip = new Texture2D(TileW * times.Length, TileH, TextureFormat.RGB24, false);
                for (int i = 0; i < times.Length; i++)
                {
                    fx.EvaluateAt(times[i]);
                    cam.Render();
                    RenderTexture.active = rt;
                    tile.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
                    tile.Apply();
                    strip.SetPixels(i * TileW, 0, TileW, TileH, tile.GetPixels());
                }
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(outDir, $"{count:00}_{entry.id}.png"), strip.EncodeToPNG());
                Object.DestroyImmediate(strip);
                Object.DestroyImmediate(fx.gameObject);
                count++;
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tile);
            return $"Captured {count} effects to {outDir}";
        }

        static Camera BuildStage()
        {
            var camGo = new GameObject("GalleryCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(0.6f, 1.15f, -6f);
            cam.fieldOfView = 36f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            cam.allowHDR = true;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var vol = new GameObject("GalleryVolume").AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            var sun = new GameObject("Key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.5f;
            sun.color = new Color(0.7f, 0.75f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.16f);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(3f, 1f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.16f, 0.15f, 0.14f) };

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.position = new Vector3(0f, 0.875f, 0.1f);
            body.transform.localScale = new Vector3(0.45f, 0.875f, 0.35f);
            body.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.3f, 0.3f, 0.32f) };
            return cam;
        }
    }
}
