using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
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
    ///   track.csv                 depth, joint angle and positions on every tick of the strike and what follows
    /// Batch: -executeMethod ConceptHaus.Fighting.Editor.StrikeReviewRenders.Render (without -quit).
    /// CH_MEASURE=1 skips the pictures except the contact frame, CH_PICTURES=regex takes them for those names only; CH_ONLY=regex keeps the scenarios whose name matches.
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
            public bool Foot, RenAttacks, FromRight, Crouch, Pictures, Low, Cancel;
            public int DistanceCm;
        }

        sealed class Script : IInputSource
        {
            public InputFrame Now;
            public InputFrame Sample() => Now;
        }

        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const int Lead = 12, Tracked = 42, Width = 960, Height = 1200;

        string _dir;
        bool _measureOnly;
        string _pictures;
        MatchRunner _runner;
        FieldInfo _state, _accumulator;
        Camera _cam;
        RenderTexture _rt, _probe;
        IEnumerator<bool> _steps;
        string _file;
        readonly List<string> _measure = new List<string>();
        readonly StringBuilder _csv = new StringBuilder(), _track = new StringBuilder();
        readonly Script _p1 = new Script(), _p2 = new Script();
        Scenario _now;

        struct BeforeScripts { }
        struct AfterScripts { }

        static List<Scenario> Scenarios()
        {
            var list = new List<Scenario>();
            var moves = new[]
            {
                // pushboxes touching, close, normal, furthest that hits
                ("5MP", InputBits.MP, false, new[] { 60, 80, 110, 124 }),
                ("5HP", InputBits.HP, false, new[] { 60, 80, 115, 129 }),
                ("5HK", InputBits.HK, true, new[] { 60, 85, 125, 144 }),
            };
            foreach (var (id, button, foot, distances) in moves)
            {
                foreach (int distance in distances)
                foreach (bool ren in new[] { false, true })
                foreach (bool right in new[] { false, true })
                    list.Add(new Scenario
                    {
                        Name = $"{id}_{(ren ? "ren_" : "")}{(right ? "right" : "left")}_{distance}", Move = id, Button = button, Foot = foot,
                        DistanceCm = distance, RenAttacks = ren, FromRight = right, Pictures = true,
                    });
                list.Add(new Scenario { Name = $"{id}_crouch_{distances[0]}", Move = id, Button = button, Foot = foot, DistanceCm = distances[0], Crouch = true, Pictures = true });
                list.Add(new Scenario { Name = $"{id}_crouch_{distances[2]}", Move = id, Button = button, Foot = foot, DistanceCm = distances[2], Crouch = true, Pictures = true });
                if (foot) continue;
                foreach (int distance in new[] { distances[0], distances[2] })
                    list.Add(new Scenario { Name = $"{id}_cancel_{distance}", Move = id, Button = button, DistanceCm = distance, Cancel = true, Pictures = true });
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
            _pictures = System.Environment.GetEnvironmentVariable("CH_PICTURES");
            if (string.IsNullOrEmpty(_pictures)) _pictures = null;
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
            _track.AppendLine("scenario,tick,action,attackerFrame,hitstop,depthCm,jointDeg,viewCm,hipsCm,limbCm,limbHeightCm");
            _steps = Steps();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Hook<UnityEngine.PlayerLoop.Update, BeforeScripts>(ref loop, Step, null);
            // after LateUpdate, particles and skinning: what the game's own cameras draw
            Hook<UnityEngine.PlayerLoop.PostLateUpdate, AfterScripts>(ref loop, Photograph, "FinishFrameRendering");
            PlayerLoop.SetPlayerLoop(loop);
        }

        internal static void Hook<TPhase, TName>(ref PlayerLoopSystem loop, PlayerLoopSystem.UpdateFunction call, string before)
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
            File.WriteAllText(Path.Combine(_dir, "track.csv"), _track.ToString());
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
            _baked = new Mesh();
            _p1Name = ((FighterView)typeof(MatchRunner).GetField("p1View", Private).GetValue(_runner)).name;
            _p2Name = ((FighterView)typeof(MatchRunner).GetField("p2View", Private).GetValue(_runner)).name;
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                smr.forceMatrixRecalculationPerRender = true;
            for (int i = 0; i < 20; i++) { OneTick(); _file = "warmup.jpg"; yield return true; }
            string only = System.Environment.GetEnvironmentVariable("CH_ONLY");
            foreach (var s in Scenarios())
            {
                if (!string.IsNullOrEmpty(only) && !Regex.IsMatch(s.Name, only)) continue;
                _now = s;
                Place(s);
                // let the spring chains and last effects settle
                for (int i = 0; i < (_measureOnly ? 8 : 45); i++) { Hold(s, false); OneTick(); yield return true; }
                bool pictures = _pictures != null ? Regex.IsMatch(s.Name, _pictures) : s.Pictures && !_measureOnly;
                bool touched = false;
                int tick = 0;
                int since = 0;
                _tick = 0;
                for (int i = 0; i < Lead + (_measureOnly && !pictures ? Tracked : 60); i++)
                {
                    Hold(s, i == Lead);
                    if (s.Cancel && touched) Motion(s, since++);
                    OneTick();
                    if (pictures) _file = $"{s.Name}/{tick:0000}.jpg";
                    // the runner ticks after this hook, so what was photographed last is the state now
                    yield return true;
                    var a = Attacker(s, _runner.State);
                    if (a.Hitstop > 0) touched = true;
                    tick++;
                    _tick = tick;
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

        /// <summary>Down, down-forward, forward and medium punch, one per tick: the fireball cancel.</summary>
        void Motion(in Scenario s, int step)
        {
            if (step > 5) return;
            var forward = Attacker(s, _runner.State).Facing > 0 ? InputBits.Right : InputBits.Left;
            var bits = step < 2 ? InputBits.Down : step < 4 ? InputBits.Down | forward : step == 4 ? forward : forward | InputBits.MP;
            if (s.RenAttacks) _p2.Now = new InputFrame(bits); else _p1.Now = new InputFrame(bits);
        }

        int _tick;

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
            bool track = _now.Move != null && _tick >= Lead && _tick < Lead + Tracked;
            if (track)
            {
                Draw(true); // skinning only refreshes when it is drawn
                Track(a, v);
            }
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

        void Track(in FighterState a, in FighterState v)
        {
            var g = Look(a, v);
            var m = g.Attacker.Model;
            var upper = m.GetBoneTransform(_now.Foot ? HumanBodyBones.RightUpperLeg : HumanBodyBones.RightUpperArm).position;
            var joint = m.GetBoneTransform(_now.Foot ? HumanBodyBones.RightLowerLeg : HumanBodyBones.RightLowerArm).position;
            var end = m.GetBoneTransform(_now.Foot ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand).position;
            float dir = a.Facing, root = SimSpace.ToMeters(a.X) * dir;
            _track.AppendLine($"{_now.Name},{_tick},{g.Attacker.CurrentClipKey},{a.ActionFrame},{a.Hitstop},{F(g.Tip - g.Front)}," +
                              $"{Vector3.Angle(upper - joint, end - joint).ToString("0", CultureInfo.InvariantCulture)},{F(g.Attacker.transform.position.x * dir - root)}," +
                              $"{F(m.GetBoneTransform(HumanBodyBones.Hips).position.x * dir - root)},{F(g.Tip - root)},{F(g.TipPoint.y)}");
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

        void Draw(bool probe = false)
        {
            if (_probe == null) _probe = new RenderTexture(96, 120, 24, RenderTextureFormat.ARGB32);
            if (_rt == null) _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _cam.targetTexture = probe ? _probe : _rt;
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
            var g = Look(a, v);
            float root = SimSpace.ToMeters(a.X) * a.Facing;
            _csv.AppendLine($"{_now.Name},{_runner.State.Frame},{a.ActionFrame},{a.Hitstop},{v.ActionFrame},{F(g.Front - g.Tip)},{F(g.TipPoint.y)},{F(g.Tip - root)},{F(g.Front - root)},{F(g.TipPoint.z)},{F(g.Near)}..{F(g.Far)},{g.Victim.CurrentClipKey}");
        }

        static string F(float m) => (m * 100f).ToString("0.0", CultureInfo.InvariantCulture);

        struct Contact
        {
            public FighterView Attacker, Victim;
            /// <summary>Along the attacker's facing: the front of the limb and the front of the body at its height.</summary>
            public float Tip, Front;
            public float Near, Far;
            public Vector3 TipPoint;
        }

        Contact Look(in FighterState a, in FighterState v)
        {
            var views = Object.FindObjectsByType<FighterView>(FindObjectsSortMode.None);
            var g = new Contact { Tip = float.MinValue, Front = float.MaxValue };
            foreach (var view in views)
                if (view.name == (_now.RenAttacks ? _p2Name : _p1Name)) g.Attacker = view; else g.Victim = view;
            var limb = Skinned(g.Attacker.Model, _now.Foot ? "foot" : "hand", _now.Foot ? IsRightFoot : IsRightHand);
            var body = Skinned(g.Victim.Model, "body", IsBody);
            float dir = a.Facing;
            foreach (var p in limb) if (p.x * dir > g.Tip) { g.Tip = p.x * dir; g.TipPoint = p; }
            foreach (var p in body)
            {
                if (Mathf.Abs(p.y - g.TipPoint.y) > 0.05f) continue;
                if (p.x * dir < g.Front) g.Front = p.x * dir;
                g.Near = Mathf.Min(g.Near, p.z);
                g.Far = Mathf.Max(g.Far, p.z);
            }
            if (limb.Count == 0 || body.Count == 0) Debug.LogWarning($"{_now.Name}: no limb or body vertices found");
            return g;
        }

        string _p1Name, _p2Name;

        static bool IsRightFoot(string b) => b == "RightFoot" || b == "RightToes";
        static bool IsBody(string b) => b == "Hips" || b == "Spine" || b == "Chest" || b == "UpperChest" || b == "Neck" || b == "Head";

        static bool IsRightHand(string b) =>
            b == "RightHand" || b.StartsWith("RightIndex") || b.StartsWith("RightMiddle") || b.StartsWith("RightRing") || b.StartsWith("RightLittle");

        /// <summary>World positions of every drawn vertex that mostly follows one of the chosen bones.</summary>
        List<Vector3> Skinned(Animator model, string part, System.Func<string, bool> pick)
        {
            var points = new List<Vector3>();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null || !smr.enabled) continue;
                var key = (smr, part);
                if (!_picked.TryGetValue(key, out var chosen))
                {
                    var bones = smr.bones;
                    var weights = smr.sharedMesh.boneWeights;
                    chosen = new List<int>();
                    for (int i = 0; i < weights.Length; i++)
                    {
                        int b = weights[i].boneIndex0;
                        if (b < bones.Length && bones[b] != null && pick(bones[b].name)) chosen.Add(i);
                    }
                    _picked[key] = chosen;
                }
                if (chosen.Count == 0) continue;
                smr.forceMatrixRecalculationPerRender = true; // or it bakes the last rendered pose
                smr.BakeMesh(_baked, true); // the drawn shape, even when the mesh itself is not readable
                _baked.GetVertices(_verts);
                if (_verts.Count <= chosen[chosen.Count - 1]) { Debug.LogWarning($"Strike review: {smr.name} baked short, skipped"); continue; }
                var toWorld = smr.transform.localToWorldMatrix;
                foreach (int i in chosen) points.Add(toWorld.MultiplyPoint3x4(_verts[i]));
            }
            return points;
        }

        readonly Dictionary<(SkinnedMeshRenderer, string), List<int>> _picked = new Dictionary<(SkinnedMeshRenderer, string), List<int>>();
        readonly List<Vector3> _verts = new List<Vector3>();
        Mesh _baked;
    }
}
