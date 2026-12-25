using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Review renders of the fighters the game really uses (the roster's models), written to $CH_OUT
    /// (default Temp/FighterReview) as numbered frames:
    ///   stand/   each fighter in its idle stance from four sides, and the head
    ///   solo/    each fighter's walk-in and entrance clip, full body, plain lighting
    ///   match/   the walk-in as it plays before round 1 in the Main scene, with its cameras and cards
    /// and, from Render Animation Viewer Review, both fighters in the AnimationViewer scene:
    ///   viewer/demo/   the viewer's demo sequence
    ///   viewer/clips/  one frame part way through every clip
    /// Runs in Play Mode so ropes, effects and the HUD behave as in the game.
    /// Menu: Concept Haus > Modular > Render Fighter Review.
    /// Batch: -executeMethod ConceptHaus.Fighting.Editor.FighterReviewRenders.Render (without -quit).
    /// </summary>
    [InitializeOnLoad]
    public static class FighterReviewRenders
    {
        const string Pending = "ConceptHaus.FighterReview";
        const string ViewerPending = "ConceptHaus.ViewerReview";

        static FighterReviewRenders()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode) return;
                bool viewer = SessionState.GetBool(ViewerPending, false);
                if (!viewer && !SessionState.GetBool(Pending, false)) return;
                SessionState.EraseBool(Pending);
                SessionState.EraseBool(ViewerPending);
                new FighterReviewCapture().Begin(viewer);
            };
        }

        [MenuItem("Concept Haus/Modular/Render Fighter Review")]
        public static void Render() => Run(TestStageBuilder.MainScenePath, Pending);

        [MenuItem("Concept Haus/Modular/Render Animation Viewer Review")]
        public static void RenderViewer() => Run(AnimationViewerBuilder.ScenePath, ViewerPending);

        static void Run(string scene, string pending)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scene);
            SessionState.SetBool(pending, true);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Points the roster and the animation viewer at the current fighter models.</summary>
        [MenuItem("Concept Haus/Modular/Use Modular Fighters In Game")]
        public static void UseModularFighters()
        {
            TestStageBuilder.GetOrCreateRoster(true);
            AnimationViewerBuilder.BuildScene(false);
            Debug.Log($"Fighters in the game: {TestStageBuilder.KaitoModel}, {TestStageBuilder.RenModel}");
        }
    }

    /// <summary>
    /// Steps the review shots one frame at a time. Editor scripts cannot be components, so it hooks the player loop:
    /// each step is set up before the scripts' Update and photographed after their LateUpdate.
    /// </summary>
    sealed class FighterReviewCapture
    {
        const int Fps = 30;
        string _dir;
        MatchRunner _runner;
        FieldInfo _introElapsed;
        IEnumerator<bool> _steps;
        Camera _cam;
        string _file;
        int _width, _height;

        struct BeforeScripts { }
        struct AfterScripts { }

        /// <summary>Saves what the camera sees, once every script has moved its things for this frame.</summary>
        void Photograph()
        {
            if (_file == null) return;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                // overlay canvases are only drawn to a screen, so show them through the camera
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = _cam;
                c.planeDistance = _cam.nearClipPlane + 0.02f;
            }
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                smr.forceMatrixRecalculationPerRender = true;
            var rt = _cam.targetTexture;
            if (rt == null || rt.width != _width || rt.height != _height)
                _cam.targetTexture = rt = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(_width, _height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(_file));
            File.WriteAllBytes(_file, tex.EncodeToJPG(95));
            Object.Destroy(tex);
            _file = null;
        }

        /// <summary>Runs a callback at the start or end of one of the player loop's phases.</summary>
        static void Hook<TPhase, TName>(ref PlayerLoopSystem loop, PlayerLoopSystem.UpdateFunction call, bool first)
        {
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(TPhase)) continue;
                var list = new List<PlayerLoopSystem>(loop.subSystemList[i].subSystemList);
                list.Insert(first ? 0 : list.Count, new PlayerLoopSystem { type = typeof(TName), updateDelegate = call });
                loop.subSystemList[i].subSystemList = list.ToArray();
            }
        }

        public void Begin(bool viewer)
        {
            _dir = System.Environment.GetEnvironmentVariable("CH_OUT");
            if (string.IsNullOrEmpty(_dir)) _dir = "Temp/FighterReview";
            Time.captureFramerate = Fps;
            EditorSettings.asyncShaderCompilation = false; // or the first frames show placeholder shaders
            _cam = Camera.main;
            _cam.enabled = false; // rendered by hand
            _runner = Object.FindFirstObjectByType<MatchRunner>();
            _introElapsed = typeof(MatchRunner).GetField("_introElapsed", BindingFlags.NonPublic | BindingFlags.Instance);
            _steps = viewer ? ViewerSteps() : Steps();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Hook<UnityEngine.PlayerLoop.Update, BeforeScripts>(ref loop, Step, true);
            Hook<UnityEngine.PlayerLoop.PreLateUpdate, AfterScripts>(ref loop, Photograph, false);
            PlayerLoop.SetPlayerLoop(loop);
        }

        void Step()
        {
            if (_steps == null) return;
            bool more = false;
            try { more = _steps.MoveNext(); }
            catch (System.Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); }
            if (more) return;
            Debug.Log($"Fighter review written to {_dir}");
            EditorSettings.asyncShaderCompilation = true;
            _steps = null;
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }

        void Shoot(string file, int width, int height)
        {
            _file = Path.Combine(_dir, file);
            _width = width;
            _height = height;
        }

        IEnumerator<bool> ViewerSteps()
        {
            var viewer = Object.FindFirstObjectByType<AnimationViewer>();
            for (int i = 0; i < Fps; i++)
            {
                Shoot("viewer/warmup.jpg", 960, 640); // the first renders miss textures; the tails settle meanwhile
                yield return true;
            }
            File.Delete(Path.Combine(_dir, "viewer/warmup.jpg"));
            foreach (var key in new List<string>(viewer.Keys))
            {
                viewer.Play(key);
                for (int i = 0; i < 10; i++) yield return true;
                Shoot($"viewer/clips/{key}.jpg", 960, 640);
                yield return true;
            }
            viewer.PlayDemo();
            for (int i = 0; i < 15 * Fps; i++)
            {
                Shoot($"viewer/demo/{i:0000}.jpg", 1280, 720);
                yield return true;
            }
        }

        IEnumerator<bool> Steps()
        {
            // 1. the walk-in as the game plays it
            var hud = Object.FindFirstObjectByType<FightHud>(FindObjectsInactive.Include);
            Object.FindFirstObjectByType<GameFlow>().gameObject.SetActive(false); // the title screen
            if (hud != null)
            {
                hud.enabled = true;
                var a = _runner.Roster.Get(0);
                var b = _runner.Roster.Get(1);
                hud.SetNames(a.displayName.ToUpperInvariant(), b.displayName.ToUpperInvariant(), a.tagline, b.tagline);
                hud.SetProfiles(a.profile, b.profile);
            }
            yield return true;
            _runner.Configure(new MatchSetup { Mode = GameMode.VsCpu, P1Character = 0, P2Character = 1, CpuLevel = 3 });
            int frames = Mathf.CeilToInt(MatchIntro.First.Length * Fps) - 1;
            for (int i = 0; i < frames; i++)
            {
                // the runner adds real time to its clock; pin it to the captured frame instead
                _introElapsed.SetValue(_runner, i / (float)Fps - Time.unscaledDeltaTime);
                Shoot($"match/{i:0000}.jpg", 1280, 720);
                yield return true;
            }

            // 2. each fighter alone on a plain set
            foreach (var root in _cam.gameObject.scene.GetRootGameObjects())
                if (root != _cam.gameObject) root.SetActive(false);
            foreach (var behaviour in _cam.GetComponents<FightCamera>()) behaviour.enabled = false;
            BuildSet();
            foreach (var entry in new[] { _runner.Roster.Get(0), _runner.Roster.Get(1) })
            {
                var go = new GameObject(entry.displayName);
                var view = go.AddComponent<FighterView>();
                view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                var keys = entry.animations;

                // idle stance, four sides; a second of settling first so the tails hang
                for (int i = 0; i < Fps; i++) { Pose(view, FighterAnimationSet.Keys.Idle, i / (float)Fps); yield return true; }
                string[] sides = { "front", "three_quarter", "side", "back" };
                float[] yaws = { 0f, 40f, 90f, 180f };
                for (int s = 0; s < sides.Length; s++)
                {
                    Pose(view, FighterAnimationSet.Keys.Idle, 1f);
                    Frame(yaws[s], 0.92f, 5.6f, 24f);
                    Shoot($"stand/{entry.displayName}_{s}_{sides[s]}.jpg", 900, 1200);
                    yield return true;
                }
                Pose(view, FighterAnimationSet.Keys.Idle, 1f);
                Frame(25f, 1.45f, 2.1f, 24f);
                Shoot($"stand/{entry.displayName}_4_head.jpg", 900, 1200);
                yield return true;

                // walk-in on the spot, then the entrance clip and a short hold
                const float walk = WalkInIntro.SplitTime;
                float length = walk + IntroLength(keys) + 0.6f;
                for (int i = 0; i < length * Fps; i++)
                {
                    float t = i / (float)Fps;
                    if (t < walk) Pose(view, FighterAnimationSet.Keys.WalkIn, t);
                    else Pose(view, FighterAnimationSet.Keys.Intro, t - walk);
                    Frame(18f, 0.98f, 5.6f, 25f);
                    Shoot($"solo/{entry.displayName}/{i:0000}.jpg", 720, 960);
                    yield return true;
                }
                Object.Destroy(go);
                yield return true;
            }
        }

        static float IntroLength(FighterAnimationSet set)
        {
            foreach (var path in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(set)))
                if (path.EndsWith("/Intro.fbx"))
                    foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                        if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip.length;
            return 2f;
        }

        static void Pose(FighterView view, string key, float seconds) =>
            view.RenderStaged(Vector3.zero, 180f, key, FighterAnimationSet.Keys.Idle, seconds);

        /// <summary>Camera on the fighter; yaw 0 looks at the front.</summary>
        void Frame(float yaw, float focusHeight, float distance, float fov)
        {
            var focus = new Vector3(0f, focusHeight, 0f);
            _cam.fieldOfView = fov;
            _cam.transform.position = focus + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.15f, -distance);
            _cam.transform.LookAt(focus);
        }

        static void BuildSet()
        {
            Light("Key", new Vector3(38f, 25f, 0f), 1.3f, new Color(1f, 0.96f, 0.9f), true);
            Light("Rim", new Vector3(20f, 200f, 0f), 0.8f, new Color(0.75f, 0.85f, 1f), false);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.18f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            floor.GetComponent<Renderer>().sharedMaterial =
                new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.3f, 0.31f, 0.34f) };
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
