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

        public static string Capture(string outDir) => Capture(outDir, null);

        /// <summary>Captures every effect whose id contains <paramref name="filter"/> (all when empty), plus
        /// one strip per body tint look on the fighter models.</summary>
        public static string Capture(string outDir, string filter)
        {
            Directory.CreateDirectory(outDir);
            // new scene first: opening it unloads unused assets, which would drop an already loaded library
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(VfxLibraryBuilder.LibraryPath);
            if (lib == null) return "No VFX library; build it first.";
            var cam = BuildStage();
            var kaito = Fighter("Kaito", lib.BodyTint);
            var ren = Fighter("Ren", lib.BodyTint);
            var rt = new RenderTexture(TileW, TileH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tile = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);

            int count = 0;
            foreach (var entry in lib.Entries)
            {
                if (entry.prefab == null) continue;
                if (!string.IsNullOrEmpty(filter) && !entry.id.Contains(filter)) continue;
                bool isRen = entry.id.StartsWith("Ren_") || entry.id == VfxIds.WinRen;
                ShowOnly(isRen ? ren : kaito, kaito, ren);
                var look = entry.id == VfxIds.KaitoSuperAura ? FighterTint.Look.SuperKaito
                    : entry.id == VfxIds.RenSuperAura ? FighterTint.Look.SuperRen : FighterTint.Look.None;
                SetLook(isRen ? ren : kaito, look);

                var fx = (VfxEffect)PrefabUtility.InstantiatePrefab(entry.prefab);
                fx.transform.position = fx.PreviewOffset;
                float d = entry.prefab.Duration;
                float[] times = entry.prefab.Loop ? new[] { 0.25f, 0.55f, 0.85f } : new[] { 0.04f, d * 0.22f, d * 0.5f };
                SaveStrip(outDir, $"{count:00}_{entry.id}", cam, rt, tile, times, t => fx.EvaluateAt(t));
                Object.DestroyImmediate(fx.gameObject);
                SetLook(isRen ? ren : kaito, FighterTint.Look.None);
                count++;
            }

            if (string.IsNullOrEmpty(filter) || "Tint".Contains(filter))
            {
                foreach (var (name, look, body) in new[]
                {
                    ("Tint_Burnout", FighterTint.Look.Burnout, kaito), ("Tint_Burn", FighterTint.Look.Burn, kaito),
                    ("Tint_SuperKaito", FighterTint.Look.SuperKaito, kaito), ("Tint_SuperRen", FighterTint.Look.SuperRen, ren),
                })
                {
                    ShowOnly(body, kaito, ren);
                    SetLook(body, look);
                    SaveStrip(outDir, $"{count:00}_{name}", cam, rt, tile, new[] { 0f, 0.4f, 0.8f }, _ => { });
                    SetLook(body, FighterTint.Look.None);
                    count++;
                }
            }

            if (string.IsNullOrEmpty(filter) || "Screen".Contains(filter))
            {
                var screen = ScreenFx.Ensure(lib);
                var shots = new (string name, System.Action start, float length, GameObject body)[]
                {
                    ("Screen_RoundStartWipe", () => screen.RoundStartWipe(0.9f), 0.9f, kaito),
                    ("Screen_SuperKaito", () => screen.SuperBackdrop(ScreenFx.Backdrop.Kaito, 0.6f), 0.6f, kaito),
                    ("Screen_SuperRen", () => screen.SuperBackdrop(ScreenFx.Backdrop.Ren, 0.6f), 0.6f, ren),
                    ("Screen_KoFlash", () => screen.KoFlash(1.6f), 1.6f, kaito),
                };
                foreach (var shot in shots)
                {
                    ShowOnly(shot.body, kaito, ren);
                    screen.StopAll();
                    screen.SetClock(0f);
                    shot.start();
                    float[] times = shot.name.Contains("Wipe") ? new[] { 0.2f, 0.5f, 0.75f } : new[] { 0.04f, 0.3f, 0.6f };
                    SaveStrip(outDir, $"{count:00}_{shot.name}", cam, rt, tile, times, t => screen.SetClock(t * shot.length), screen);
                    count++;
                }
                screen.StopAll();
                screen.SetClock(null);
                Object.DestroyImmediate(screen.gameObject);
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tile);
            return $"Captured {count} strips to {outDir}";
        }

        static void SaveStrip(string outDir, string name, Camera cam, RenderTexture rt, Texture2D tile, float[] times, System.Action<float> pose, ScreenFx overlay = null)
        {
            var strip = new Texture2D(TileW * times.Length, TileH, TextureFormat.RGB24, false);
            for (int i = 0; i < times.Length; i++)
            {
                pose(times[i]);
                Shader.SetGlobalVector("_Time", new Vector4(times[i] / 20f, times[i], times[i] * 2f, times[i] * 3f));
                cam.Render();
                RenderTexture.active = rt;
                if (overlay != null)
                {
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0f, TileW, TileH, 0f);
                    overlay.Draw(new Rect(0f, 0f, TileW, TileH));
                    GL.PopMatrix();
                }
                tile.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
                tile.Apply();
                strip.SetPixels(i * TileW, 0, TileW, TileH, tile.GetPixels());
            }
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), strip.EncodeToPNG());
            Object.DestroyImmediate(strip);
        }

        /// <summary>The character model facing +X at the origin, or a capsule stand-in if it is missing.</summary>
        static GameObject Fighter(string name, Material tint)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(name == "Ren" ? TestStageBuilder.RenModel : TestStageBuilder.KaitoModel);
            GameObject go;
            if (model != null)
            {
                go = (GameObject)Object.Instantiate(model);
                go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var b = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                if (b.size.y > 0.01f) go.transform.localScale *= 1.75f / b.size.y;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.position = new Vector3(0f, 0.875f, 0.1f);
                go.transform.localScale = new Vector3(0.45f, 0.875f, 0.35f);
                go.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.3f, 0.3f, 0.32f) };
            }
            go.name = name;
            go.AddComponent<FighterTint>().Init(tint);
            return go;
        }

        static void ShowOnly(GameObject on, params GameObject[] all)
        {
            foreach (var g in all) g.SetActive(g == on);
        }

        static void SetLook(GameObject body, FighterTint.Look look)
        {
            var t = body.GetComponent<FighterTint>();
            if (t != null) t.Preview(look, look == FighterTint.Look.None ? 0f : 1f);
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

            return cam;
        }
    }
}
