using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Films the Drive Impact in the Main scene through the fight camera, one picture per tick: real inputs, both
    /// fighters, both facings, against a standing, blocking or punished opponent. Pictures go to
    /// $CH_OUT/{attacker}_{facing}_{none|block|punish}/0000.jpg, done.txt ends the run.
    /// $CH_SCENES picks scenes ("Kaito_R_none,Ren_L_punish"), $CH_SIZE the picture height (720).
    /// Batch: -executeMethod ConceptHaus.Fighting.Editor.Vfx.DriveImpactFilm.Render (without -quit); add
    /// $CH_BUILD=1 to rebuild the Drive Impact effects first.
    /// </summary>
    [InitializeOnLoad]
    public static class DriveImpactFilm
    {
        const string Pending = "ConceptHaus.DriveImpactFilm";

        static DriveImpactFilm()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
                SessionState.EraseBool(Pending);
                new DriveImpactFilmCapture().Begin();
            };
        }

        [MenuItem("Concept Haus/VFX/Film Drive Impact")]
        public static void Render()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (System.Environment.GetEnvironmentVariable("CH_BUILD") == "1") VfxLibraryBuilder.BuildDriveImpact();
            EditorSceneManager.OpenScene(TestStageBuilder.MainScenePath);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }
    }

    sealed class DriveImpactFilmCapture
    {
        sealed class Script : IInputSource
        {
            public InputFrame Now;
            public InputFrame Sample() => Now;
        }

        struct BeforeScripts { }
        struct AfterScripts { }

        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const int Settle = 45, LeadIn = 6, Length = 130, DistanceCm = 150;

        readonly Script _p1 = new Script(), _p2 = new Script();
        readonly SemaphoreSlim _writers = new SemaphoreSlim(4);
        string _dir, _shot;
        MatchRunner _runner;
        FieldInfo _state, _accumulator;
        Camera _cam;
        RenderTexture _rt;
        Texture2D _tex;
        IEnumerator<bool> _steps;

        public void Begin()
        {
            _dir = System.Environment.GetEnvironmentVariable("CH_OUT");
            if (string.IsNullOrEmpty(_dir)) _dir = "Temp/DriveImpactFilm";
            Directory.CreateDirectory(_dir);
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("CH_SIZE"), out int height)) height = 720;
            Time.captureFramerate = Simulation.TicksPerSecond;
            EditorSettings.asyncShaderCompilation = false; // or the first frames show placeholder shaders
            _runner = Object.FindFirstObjectByType<MatchRunner>();
            _state = typeof(MatchRunner).GetField("_state", Private);
            _accumulator = typeof(MatchRunner).GetField("_accumulator", Private);
            _cam = Camera.main;
            _rt = new RenderTexture(height * 16 / 9, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            _cam.targetTexture = _rt; // also gives the fight camera the right aspect
            _cam.enabled = false; // rendered by hand
            Object.FindFirstObjectByType<GameFlow>().gameObject.SetActive(false); // the title screen
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
            _steps = Steps();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Hook<UnityEngine.PlayerLoop.Update, BeforeScripts>(ref loop, Step, true);
            Hook<UnityEngine.PlayerLoop.PreLateUpdate, AfterScripts>(ref loop, Photograph, false);
            PlayerLoop.SetPlayerLoop(loop);
        }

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

        void Step()
        {
            if (_steps == null) return;
            string end = "done";
            try { if (_steps.MoveNext()) return; }
            catch (System.Exception e) { Debug.LogException(e); end = e.ToString(); }
            _steps = null;
            for (int i = 0; i < 4; i++) _writers.Wait();
            File.WriteAllText(Path.Combine(_dir, "done.txt"), end);
            EditorSettings.asyncShaderCompilation = true;
            if (Application.isBatchMode) EditorApplication.Exit(end == "done" ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }

        static IEnumerable<string> Scenes()
        {
            string wanted = System.Environment.GetEnvironmentVariable("CH_SCENES");
            if (!string.IsNullOrEmpty(wanted)) return wanted.Split(',');
            var all = new List<string>();
            foreach (var who in new[] { "Kaito", "Ren" })
                foreach (var facing in new[] { "R", "L" })
                    foreach (var how in new[] { "none", "block", "punish" }) all.Add($"{who}_{facing}_{how}");
            return all;
        }

        IEnumerator<bool> Steps()
        {
            yield return true;
            foreach (var scene in Scenes())
            {
                var part = scene.Split('_');
                int me = part[0] == "Ren" ? 1 : 0;
                bool left = part[1] == "L";
                _runner.Configure(new MatchSetup { Mode = GameMode.Training, P1Character = me, P2Character = 1 - me });
                _runner.SetInputSources(_p1, _p2);
                foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                    smr.forceMatrixRecalculationPerRender = true;
                Place(left);
                for (int i = 0; i < Settle; i++) { _p1.Now = _p2.Now = default; OneTick(); yield return true; }

                Directory.CreateDirectory(Path.Combine(_dir, scene));
                for (int i = 0; i < Length; i++)
                {
                    var g = _runner.State;
                    _p1.Now = i == LeadIn ? new InputFrame(InputBits.HP | InputBits.HK) : default;
                    _p2.Now = part[2] switch
                    {
                        // presses a slow button into the armor and is caught in its recovery
                        "punish" when i == LeadIn + 6 => new InputFrame(InputBits.HP),
                        "block" when i > LeadIn + 18 && i < LeadIn + 60 => InputFrame.FromNumpad(4, g.P2.Facing, InputBits.None),
                        _ => default,
                    };
                    OneTick();
                    _shot = $"{scene}/{i:0000}.jpg";
                    yield return true;
                }
            }
        }

        /// <summary>The runner adds real time to its clock; pin it so exactly one tick runs per picture.</summary>
        void OneTick() => _accumulator.SetValue(_runner, 1.002 / Simulation.TicksPerSecond - Time.unscaledDeltaTime);

        void Place(bool left)
        {
            _runner.ResetMatch();
            var g = (GameState)_state.GetValue(_runner);
            int side = left ? 1 : -1;
            g.P1.X = side * Units.Cm(DistanceCm) / 2;
            g.P2.X = -g.P1.X;
            g.P1.Facing = (sbyte)-side;
            g.P2.Facing = (sbyte)side;
            _state.SetValue(_runner, g);
            // every scene restarts the frame count, so the effects would take its hits for replayed ones
            var player = Object.FindFirstObjectByType<EventPlayer>();
            if (typeof(EventPlayer).GetField("_played", Private)?.GetValue(player) is long[] played)
                for (int i = 0; i < played.Length; i++) played[i] = long.MinValue;
        }

        void Photograph()
        {
            if (_steps == null || _shot == null) return;
            string path = Path.Combine(_dir, _shot);
            _shot = null;
            _cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            RenderTexture.active = null;
            byte[] raw = _tex.GetRawTextureData();
            var format = _tex.graphicsFormat;
            uint w = (uint)_rt.width, h = (uint)_rt.height;
            _writers.Wait();
            Task.Run(() =>
            {
                try { File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(raw, format, w, h, 0, 93)); }
                finally { _writers.Release(); }
            });
        }
    }
}
