using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Plays single strikes in the Main scene, one sim tick per picture, and measures how close the striking limb
    /// gets to the victim's body. Written to $CH_OUT (default Temp/StrikeReview):
    ///   {scenario}/0000.jpg ...   every tick of the exchange
    ///   contact.csv               the gap on the contact frame and through the freeze, per scenario
    /// Batch: -executeMethod ConceptHaus.Fighting.Editor.StrikeReviewRenders.Render (without -quit).
    /// CH_MEASURE=1 skips the pictures except the contact frame; CH_ONLY=text keeps the scenarios with it in their name.
    /// </summary>
    [InitializeOnLoad]
    public static class StrikeReviewRenders
    {
        const string Pending = "ConceptHaus.StrikeReview";

        static StrikeReviewRenders()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
                SessionState.EraseBool(Pending);
                new StrikeReviewCapture().Begin();
            };
        }

        [MenuItem("Concept Haus/Animation/Render Strike Review")]
        public static void Render()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(TestStageBuilder.MainScenePath);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }
    }

    sealed class StrikeReviewCapture
    {
        struct Scenario
        {
            public string Name, Move;
            public InputBits Button;
            public bool Foot, RenAttacks, FromRight, Crouch, Pictures, Low;
            public int DistanceCm;
        }

        sealed class Script : IInputSource
        {
            public InputFrame Now;
            public InputFrame Sample() => Now;
        }

        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const int Lead = 12, Width = 960, Height = 1200;

        string _dir;
        bool _measureOnly;
        MatchRunner _runner;
        FieldInfo _state, _accumulator;
        Camera _cam;
        RenderTexture _rt;
        IEnumerator<bool> _steps;
        string _file;
        readonly List<string> _measure = new List<string>();
        readonly StringBuilder _csv = new StringBuilder();
        readonly Script _p1 = new Script(), _p2 = new Script();
        Scenario _now;

        struct BeforeScripts { }
        struct AfterScripts { }

        static List<Scenario> Scenarios()
        {
            var list = new List<Scenario>();
            var moves = new[]
            {
                ("5MP", InputBits.MP, false, new[] { 95, 110, 124 }),
                ("5HP", InputBits.HP, false, new[] { 95, 115, 129 }),
                ("5HK", InputBits.HK, true, new[] { 100, 125, 149 }),
            };
            foreach (var (id, button, foot, distances) in moves)
            {
                for (int i = 0; i < distances.Length; i++)
                {
                    var s = new Scenario { Name = $"{id}_left_{distances[i]}", Move = id, Button = button, Foot = foot, DistanceCm = distances[i], Pictures = i == 1 };
                    list.Add(s);
                    s.Name = $"{id}_right_{distances[i]}"; s.FromRight = true;
                    list.Add(s);
                }
                list.Add(new Scenario { Name = $"{id}_ren_{distances[1]}", Move = id, Button = button, Foot = foot, DistanceCm = distances[1], RenAttacks = true });
                list.Add(new Scenario { Name = $"{id}_crouch_{distances[1]}", Move = id, Button = button, Foot = foot, DistanceCm = distances[1], Crouch = true });
            }
            // the other reactions, from moves that keep their old clips
            foreach (var (id, button, low, crouch, distance) in new[]
            {
                ("5LP", InputBits.LP, false, false, 80), ("5MK", InputBits.MK, false, false, 100),
                ("2LK", InputBits.LK, true, false, 80), ("2MK", InputBits.MK, true, false, 100), ("2LP", InputBits.LP, true, true, 80),
            })
                list.Add(new Scenario
                {
                    Name = $"react_{id}{(crouch ? "_crouch" : "")}", Move = id, Button = button, Foot = id[1] != 'L' || id[2] == 'K',
                    Low = low, Crouch = crouch, DistanceCm = distance, Pictures = true,
                });
            return list;
        }

        public void Begin()
        {
            _dir = System.Environment.GetEnvironmentVariable("CH_OUT");
            if (string.IsNullOrEmpty(_dir)) _dir = "Temp/StrikeReview";
            _measureOnly = System.Environment.GetEnvironmentVariable("CH_MEASURE") == "1";
            Directory.CreateDirectory(_dir);
            Time.captureFramerate = Simulation.TicksPerSecond;
            EditorSettings.asyncShaderCompilation = false;
            _runner = Object.FindFirstObjectByType<MatchRunner>();
            _state = typeof(MatchRunner).GetField("_state", Private);
            _accumulator = typeof(MatchRunner).GetField("_accumulator", Private);
            _cam = Camera.main;
            _cam.enabled = false;
            _cam.GetComponent<FightCamera>().enabled = false;
            Object.FindFirstObjectByType<GameFlow>().gameObject.SetActive(false);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
            _csv.AppendLine("scenario,tick,attackerFrame,hitstop,victimFrame,gapCm,limbHeightCm,limbTipCm,bodyFrontCm,limbSideCm,bodySideCm,action");
            _steps = Steps();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Hook<UnityEngine.PlayerLoop.Update, BeforeScripts>(ref loop, Step, null);
            // after LateUpdate, particles and skinning: what the game's own cameras draw
            Hook<UnityEngine.PlayerLoop.PostLateUpdate, AfterScripts>(ref loop, Photograph, "FinishFrameRendering");
            PlayerLoop.SetPlayerLoop(loop);
        }

        static void Hook<TPhase, TName>(ref PlayerLoopSystem loop, PlayerLoopSystem.UpdateFunction call, string before)
        {
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(TPhase)) continue;
                var list = new List<PlayerLoopSystem>(loop.subSystemList[i].subSystemList);
                int at = before == null ? 0 : Mathf.Max(0, list.FindIndex(x => x.type != null && x.type.Name == before));
                list.Insert(at, new PlayerLoopSystem { type = typeof(TName), updateDelegate = call });
                loop.subSystemList[i].subSystemList = list.ToArray();
            }
        }

        void Step()
        {
            if (_steps == null) return;
            bool more = false;
            try { more = _steps.MoveNext(); }
            catch (System.Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); }
            if (more) return;
            File.WriteAllText(Path.Combine(_dir, "contact.csv"), _csv.ToString());
            Debug.Log($"Strike review written to {_dir}");
            EditorSettings.asyncShaderCompilation = true;
            _steps = null;
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }

        IEnumerator<bool> Steps()
        {
            yield return true;
            _runner.Configure(new MatchSetup { Mode = GameMode.Training, P1Character = 0, P2Character = 1 });
            _runner.SetInputSources(_p1, _p2);
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                smr.forceMatrixRecalculationPerRender = true;
            for (int i = 0; i < 20; i++) { OneTick(); _file = "warmup.jpg"; yield return true; }
            string only = System.Environment.GetEnvironmentVariable("CH_ONLY");
            foreach (var s in Scenarios())
            {
                if (!string.IsNullOrEmpty(only) && !s.Name.Contains(only)) continue;
                _now = s;
                Place(s);
                // let the spring chains and last effects settle
                for (int i = 0; i < (_measureOnly ? 8 : 45); i++) { Hold(s, false); OneTick(); yield return true; }
                bool pictures = s.Pictures && !_measureOnly;
                bool touched = false;
                int tick = 0;
                for (int i = 0; i < Lead + (_measureOnly ? 30 : 60); i++)
                {
                    Hold(s, i == Lead);
                    OneTick();
                    if (pictures) _file = $"{s.Name}/{tick:0000}.jpg";
                    // the runner ticks after this hook, so what was photographed last is the state now
                    yield return true;
                    var a = Attacker(s, _runner.State);
                    if (a.Hitstop > 0) touched = true;
                    tick++;
                    if (_measureOnly && touched && a.Hitstop == 0) break;
                }
                if (!touched) _csv.AppendLine($"{s.Name},-,,,,WHIFF");
            }
            File.Delete(Path.Combine(_dir, "warmup.jpg"));
        }

        static FighterState Attacker(in Scenario s, in GameState g) => s.RenAttacks ? g.P2 : g.P1;
        static FighterState Victim(in Scenario s, in GameState g) => s.RenAttacks ? g.P1 : g.P2;

        void Hold(in Scenario s, bool press)
        {
            var hit = new InputFrame((press ? s.Button : InputBits.None) | (s.Low ? InputBits.Down : InputBits.None));
            var idle = new InputFrame(s.Crouch ? InputBits.Down : InputBits.None);
            _p1.Now = s.RenAttacks ? idle : hit;
            _p2.Now = s.RenAttacks ? hit : idle;
        }

        /// <summary>The runner adds real time to its clock; pin it so exactly one tick runs per picture.</summary>
        void OneTick() => _accumulator.SetValue(_runner, 1.002 / Simulation.TicksPerSecond - Time.unscaledDeltaTime);

        void Place(in Scenario s)
        {
            _runner.ResetMatch();
            var g = (GameState)_state.GetValue(_runner);
            int half = Units.Cm(s.DistanceCm) / 2;
            bool p1Left = s.RenAttacks == s.FromRight;
            g.P1.X = p1Left ? -half : half;
            g.P2.X = -g.P1.X;
            g.P1.Facing = (sbyte)(p1Left ? 1 : -1);
            g.P2.Facing = (sbyte)-g.P1.Facing;
            _state.SetValue(_runner, g);
            // every scenario restarts the frame count, so the effects would take its hits for replayed ones
            var player = Object.FindFirstObjectByType<EventPlayer>();
            var played = player != null ? typeof(EventPlayer).GetField("_played", Private)?.GetValue(player) as long[] : null;
            if (played != null) for (int i = 0; i < played.Length; i++) played[i] = long.MinValue;
        }

        void Photograph()
        {
            if (_steps == null || _runner == null || _runner.Data == null) return;
            ref readonly var g = ref _runner.State;
            var a = Attacker(_now, g);
            var v = Victim(_now, g);
            bool contactFrame = _now.Move != null && a.InMove && a.Hitstop > 0;
            string file = _file;
            _file = null;
            if (_now.Move != null && a.InMove && file == null) Draw(); // keep the skinning fresh for the measurements
            if (contactFrame)
            {
                string key = $"{_now.Name}@{a.Hitstop}";
                bool first = _measure.Count == 0 || !_measure[_measure.Count - 1].StartsWith(_now.Name + "@");
                bool wanted = first || a.Hitstop == 8 || a.Hitstop == 1;
                if (!_measure.Contains(key))
                {
                    _measure.Add(key);
                    if (first) Shoot($"contact/{_now.Name}.jpg");
                    else if (wanted) Shoot("warmup.jpg"); // skinning only refreshes when it is drawn
                    if (wanted) Measure(a, v);
                }
            }
            if (file != null) Shoot(file);
        }

        void Shoot(string file)
        {
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                smr.forceMatrixRecalculationPerRender = true;
            Draw();
            RenderTexture.active = _rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            string path = Path.Combine(_dir, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToJPG(95));
            Object.Destroy(tex);
        }

        void Draw()
        {
            if (_rt == null) _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _cam.targetTexture = _rt;
            _cam.fieldOfView = 30f;
            // square on to the fight plane like the fight camera, closer in, between the fighters
            ref readonly var g = ref _runner.State;
            float middle = SimSpace.ToMeters((g.P1.X + g.P2.X) / 2);
            _cam.transform.SetPositionAndRotation(new Vector3(middle, 1.0f, -6f), Quaternion.identity);
            _cam.Render();
        }

        // ------------------------------------------------------------------ measuring

        /// <summary>
        /// The gap seen from the side: from the front-most point of the hand (or foot) to the nearest point of the
        /// victim's torso, neck and head at that height, along the attacker's facing. Negative is overlap.
        /// </summary>
        void Measure(in FighterState a, in FighterState v)
        {
            var views = Object.FindObjectsByType<FighterView>(FindObjectsSortMode.None);
            var attacker = Nearest(views, SimSpace.ToMeters(a.X));
            var victim = Nearest(views, SimSpace.ToMeters(v.X));
            string limbKey = _now.Foot ? "RightFoot" : "RightHand";
            var limb = Skinned(attacker.Model, b => _now.Foot ? b == "RightFoot" || b == "RightToes" : IsRightHand(b));
            var body = Skinned(victim.Model, b => b == "Hips" || b == "Spine" || b == "Chest" || b == "UpperChest" || b == "Neck" || b == "Head");
            float dir = a.Facing;
            float tip = float.MinValue;
            Vector3 tipPoint = default;
            foreach (var p in limb) if (p.x * dir > tip) { tip = p.x * dir; tipPoint = p; }
            float front = float.MaxValue, near = 0f, far = 0f;
            foreach (var p in body)
            {
                if (Mathf.Abs(p.y - tipPoint.y) > 0.05f) continue;
                if (p.x * dir < front) front = p.x * dir;
                near = Mathf.Min(near, p.z);
                far = Mathf.Max(far, p.z);
            }
            float root = SimSpace.ToMeters(a.X) * dir;
            string F(float m) => (m * 100f).ToString("0.0", CultureInfo.InvariantCulture);
            _csv.AppendLine($"{_now.Name},{_runner.State.Frame},{a.ActionFrame},{a.Hitstop},{v.ActionFrame},{F(front - tip)},{F(tipPoint.y)},{F(tip - root)},{F(front - root)},{F(tipPoint.z)},{F(near)}..{F(far)},{victim.CurrentClipKey}");
            if (limb.Count == 0 || body.Count == 0) Debug.LogWarning($"{_now.Name}: no {limbKey} or body vertices found");
        }

        static bool IsRightHand(string b) =>
            b == "RightHand" || b.StartsWith("RightIndex") || b.StartsWith("RightMiddle") || b.StartsWith("RightRing") || b.StartsWith("RightLittle");

        static FighterView Nearest(FighterView[] views, float x)
        {
            FighterView best = null;
            foreach (var v in views)
                if (best == null || Mathf.Abs(v.transform.position.x - x) < Mathf.Abs(best.transform.position.x - x)) best = v;
            return best;
        }

        /// <summary>World positions of every drawn vertex that mostly follows one of the chosen bones.</summary>
        static List<Vector3> Skinned(Animator model, System.Func<string, bool> pick)
        {
            var points = new List<Vector3>();
            var baked = new Mesh();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null || !smr.enabled) continue;
                var bones = smr.bones;
                var weights = smr.sharedMesh.boneWeights;
                smr.forceMatrixRecalculationPerRender = true; // or it bakes the last rendered pose
                smr.BakeMesh(baked, true); // the drawn shape, even when the mesh itself is not readable
                var verts = baked.vertices;
                if (verts.Length != weights.Length)
                {
                    Debug.LogWarning($"Strike review: {smr.name} has {verts.Length} vertices and {weights.Length} weights, skipped");
                    continue;
                }
                var toWorld = smr.transform.localToWorldMatrix;
                for (int i = 0; i < weights.Length; i++)
                {
                    int b = weights[i].boneIndex0;
                    if (b < bones.Length && bones[b] != null && pick(bones[b].name)) points.Add(toWorld.MultiplyPoint3x4(verts[i]));
                }
            }
            Object.Destroy(baked);
            return points;
        }
    }
}
