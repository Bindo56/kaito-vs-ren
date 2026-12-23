using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Films the Drive Impact in the Main scene through the fight camera, one picture per tick: real inputs, both
    /// fighters, both facings, against a standing, blocking or punished opponent. Pictures go to
    /// $CH_OUT/{attacker}_{facing}_{none|block|punish}[_{place}]/0000.jpg, done.txt ends the run. Places: centre, edge
    /// (the opponent against the wall), back (the attacker's back to the wall), reach (the longest distance that still
    /// connects), far (the longest distance there is) and air (the opponent jumps into it).
    /// The Drive Rush is filmed as {rush|rushhit|cancel|rushcut}: a plain rush out of a parry, one into a punch, one
    /// cancelled from a normal and followed by a punch, and one the opponent stops; "rushes" is the whole grid.
    /// $CH_SCENES picks scenes ("Kaito_R_none,Ren_L_punish_edge") or "positions" for the whole grid, $CH_SIZE the
    /// picture height (720), $CH_EVERY takes a picture only every so many ticks,
    /// $CH_LENGTH the ticks per scene (130). measures.csv says for every paint part
    /// how much of it the camera sees and where it stands, and how much of the wall behind the fight is painted,
    /// and the gap on the screen between a fighter and the paint attached to them.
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
            if (System.Environment.GetEnvironmentVariable("CH_BUILD") == "1") { VfxLibraryBuilder.BuildDriveImpact(); VfxLibraryBuilder.BuildDriveRush(); }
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
        const int Settle = 45, LeadIn = 6, DistanceCm = 150;

        readonly Script _p1 = new Script(), _p2 = new Script();
        readonly SemaphoreSlim _writers = new SemaphoreSlim(4);
        readonly System.Text.StringBuilder _csv = new System.Text.StringBuilder("scene,tick,effect,frame,part,seen,minX,maxX,minY,minZ,camX,camZ,painted,paintedLeft,paintedRight,gap,renderMs\n");
        readonly Dictionary<Mesh, (Vector3[] v, int[] t)> _meshes = new Dictionary<Mesh, (Vector3[], int[])>();
        string _dir, _shot, _scene;
        int _tick, _every = 1, _length = 130;
        RenderTexture _small;
        Texture2D _smallTex;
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
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("CH_EVERY"), out _every) || _every < 1) _every = 1;
            if (int.TryParse(System.Environment.GetEnvironmentVariable("CH_LENGTH"), out int length) && length > 0) _length = length;
            _small = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32);
            _smallTex = new Texture2D(320, 180, TextureFormat.RGB24, false);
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
            File.WriteAllText(Path.Combine(_dir, "measures.csv"), _csv.ToString());
            File.WriteAllText(Path.Combine(_dir, "done.txt"), end);
            EditorSettings.asyncShaderCompilation = true;
            if (Application.isBatchMode) EditorApplication.Exit(end == "done" ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }

        static IEnumerable<string> Scenes()
        {
            string wanted = System.Environment.GetEnvironmentVariable("CH_SCENES");
            var all = new List<string>();
            if (wanted == "positions")
            {
                foreach (var where in new[] { "centre", "edge", "back" })
                    foreach (var who in new[] { "Kaito", "Ren" })
                        foreach (var facing in new[] { "R", "L" })
                            foreach (var how in new[] { "none", "block", "punish" }) all.Add($"{who}_{facing}_{how}_{where}");
                foreach (var where in new[] { "reach", "far", "air" })
                {
                    all.Add($"Kaito_R_none_{where}");
                    all.Add($"Ren_L_none_{where}");
                }
                return all;
            }
            if (wanted == "rushes")
            {
                foreach (var where in new[] { "centre", "edge", "back" })
                    foreach (var who in new[] { "Kaito", "Ren" })
                        foreach (var facing in new[] { "R", "L" })
                            foreach (var how in new[] { "rush", "rushhit", "cancel" }) all.Add($"{who}_{facing}_{how}_{where}");
                all.Add("Kaito_R_rushcut_centre");
                all.Add("Ren_L_rushcut_centre");
                return all;
            }
            if (!string.IsNullOrEmpty(wanted)) return wanted.Split(',');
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
                string where = part.Length > 3 ? part[3] : "centre";
                bool rush = part[2].StartsWith("rush"), cancel = part[2] == "cancel";
                Place(left, where, rush ? (part[2] == "rush" ? 330 : part[2] == "rushhit" ? 280 : 250) : cancel ? 105 : 0);
                for (int i = 0; i < Settle; i++) { _p1.Now = _p2.Now = default; OneTick(); yield return true; }

                Directory.CreateDirectory(Path.Combine(_dir, scene));
                for (int i = 0; i < _length; i++)
                {
                    var g = _runner.State;
                    if (rush || cancel) _p1.Now = Rush(i - LeadIn, cancel, part[2], g.P1.Facing);
                    else _p1.Now = i == LeadIn ? new InputFrame(InputBits.HP | InputBits.HK) : default;
                    _p2.Now = part[2] switch
                    {
                        // presses a slow button into the armor and is caught in its recovery
                        "rushcut" when i == LeadIn + 17 => new InputFrame(InputBits.HP),
                        "punish" when i == LeadIn + 6 => new InputFrame(InputBits.HP),
                        _ when where == "air" && i >= LeadIn + 17 && i < LeadIn + 20 => InputFrame.FromNumpad(8, g.P2.Facing, InputBits.None),
                        "block" when i > LeadIn + 18 && i < LeadIn + 60 => InputFrame.FromNumpad(4, g.P2.Facing, InputBits.None),
                        _ => default,
                    };
                    OneTick();
                    _scene = scene;
                    _tick = i;
                    _shot = $"{scene}/{i:0000}.jpg";
                    yield return true;
                }
            }
        }

        /// <summary>The rusher's buttons: parry or a normal first, then two taps forward, then perhaps a punch.</summary>
        static InputFrame Rush(int i, bool cancel, string how, sbyte facing)
        {
            var buttons = InputBits.None;
            int dash = cancel ? 9 : 5;
            if (cancel && i == 0) buttons = InputBits.MP;
            if (!cancel && i >= 0 && i <= dash + 4) buttons = InputBits.MP | InputBits.MK;
            if (i == dash + (cancel ? 14 : 22) && (cancel || how == "rushhit")) buttons = InputBits.HP;
            return i == dash || i == dash + 1 || i == dash + 3 || i == dash + 4 ? InputFrame.FromNumpad(6, facing, buttons) : new InputFrame(buttons);
        }

        /// <summary>The runner adds real time to its clock; pin it so exactly one tick runs per picture.</summary>
        void OneTick() => _accumulator.SetValue(_runner, 1.002 / Simulation.TicksPerSecond - Time.unscaledDeltaTime);

        void Place(bool left, string where, int cm)
        {
            _runner.ResetMatch();
            var g = (GameState)_state.GetValue(_runner);
            int side = left ? 1 : -1;
            var rules = _runner.Rules.Config;
            int apart = where == "reach" ? Units.Cm(165) : where == "far" ? rules.MaxSeparation : Units.Cm(cm > 0 ? cm : DistanceCm);
            int wall = rules.StageHalfWidth - rules.StandPushHalfWidth;
            g.P1.X = where == "back" ? side * wall : where == "edge" ? side * (apart - wall) : side * apart / 2;
            g.P2.X = g.P1.X - side * apart;
            g.P1.Facing = (sbyte)-side;
            g.P2.Facing = (sbyte)side;
            _state.SetValue(_runner, g);
            foreach (var fx in Object.FindObjectsByType<VfxEffect>(FindObjectsSortMode.None)) fx.Cut(); // paint of the last scene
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
            if (_tick % 4 == 0) Measure();
            if (_tick % _every != 0) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            RenderTexture.active = null;
            _renderMs = clock.Elapsed.TotalMilliseconds;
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

        /// <summary>One line per paint part on the screen: how much of it is inside the picture, and where it stands.</summary>
        void Measure()
        {
            var parts = new List<VfxPaintPart>();
            foreach (var p in Object.FindObjectsByType<VfxPaintPart>(FindObjectsSortMode.None))
                if (p.GetComponent<MeshRenderer>().enabled) parts.Add(p);
            string painted = ",,";
            if (parts.Exists(p => p.name == "BackWash")) painted = Painted(parts);
            Vector3 cam = _cam.transform.position;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (parts.Count == 0) _csv.AppendFormat(inv, "{0},{1},,,,,,,,,{2:0.000},{3:0.000},,,,,{4:0.0}\n", _scene, _tick, cam.x, cam.z, _renderMs);
            foreach (var p in parts)
            {
                var fx = p.GetComponentInParent<VfxEffect>();
                var (seen, box) = Seen(p);
                _csv.AppendFormat(inv, "{0},{1},{2},{3:0},{4},{5:0.000},{6:0.00},{7:0.00},{8:0.000},{9:0.00},{10:0.000},{11:0.000},{12},{13},{14:0.0}\n", _scene, _tick, fx.Id,
                    fx.Running * 60f, p.name, seen, box.min.x, box.max.x, box.min.y, box.min.z, cam.x, cam.z, painted, Gap(fx, p), _renderMs);
            }
        }

        RenderTexture _mask;
        Texture2D _maskTex;
        double _renderMs; // the last picture, drawn and read back
        Material _solid;

        /// <summary>One thing on its own against an empty picture: true where it is.</summary>
        bool[] Mask(System.Action<UnityEngine.Rendering.CommandBuffer> draw)
        {
            if (_mask == null)
            {
                _mask = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                _maskTex = new Texture2D(640, 360, TextureFormat.RGB24, false, true);
                _solid = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            }
            using var cmd = new UnityEngine.Rendering.CommandBuffer();
            cmd.SetRenderTarget(_mask);
            cmd.ClearRenderTarget(true, true, Color.magenta);
            cmd.SetViewProjectionMatrices(_cam.worldToCameraMatrix, _cam.projectionMatrix);
            cmd.SetGlobalVector("_WorldSpaceCameraPos", _cam.transform.position);
            draw(cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = _mask;
            _maskTex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
            RenderTexture.active = null;
            var px = _maskTex.GetPixels32();
            var on = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) on[i] = px[i].r < 250 || px[i].g > 5 || px[i].b < 250;
            return on;
        }

        /// <summary>
        /// The empty strip on the screen between a fighter and the paint that should grow out of them, in metres at the
        /// fighters' depth: the middle value over rays from the chest through the paint. Empty for other parts.
        /// </summary>
        string Gap(VfxEffect fx, VfxPaintPart part)
        {
            bool back = fx.Id == VfxIds.DriveRush && part.name != "DR_Wraps" || fx.Id == VfxIds.DriveImpactAura && (part.name.StartsWith("Splash") || part.name.EndsWith("Ribbons") || part.name.EndsWith("Ribbon"));
            bool splash = (fx.Id == VfxIds.DriveImpactSplash || fx.Id == VfxIds.DriveImpactBlock) && part.name.StartsWith("Splash");
            if (!back && !splash) return "";
            FighterView who = null;
            foreach (var f in Object.FindObjectsByType<FighterView>(FindObjectsSortMode.None))
                if (who == null || (back == Behind(f, who))) who = f;
            bool Behind(FighterView a, FighterView b) => (a.transform.position.x - b.transform.position.x) * Mathf.Sign(fx.transform.localScale.x) < 0f;
            var body = Mask(cmd =>
            {
                foreach (var r in who.GetComponentsInChildren<Renderer>())
                    if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer) && r.GetComponentInParent<VfxEffect>() == null)
                        for (int i = 0; i < r.sharedMaterials.Length; i++) cmd.DrawRenderer(r, _solid, i, 0);
            });
            var paint = Mask(cmd => cmd.DrawRenderer(part.GetComponent<Renderer>(), part.GetComponent<Renderer>().sharedMaterial, 0, 0));
            var hips = who.Model != null && who.Model.isHuman ? who.Model.GetBoneTransform(HumanBodyBones.Chest) : null;
            Vector3 chest = _cam.WorldToViewportPoint(hips != null ? hips.position : who.transform.position + Vector3.up * 1.2f);
            var from = new Vector2(chest.x * 640f, chest.y * 360f);
            Vector2 middle = Vector2.zero;
            int count = 0;
            for (int i = 0; i < paint.Length; i++)
                if (paint[i] && !body[i]) { middle += new Vector2(i % 640, i / 640); count++; }
            if (count < 40) return "";
            float aim = Mathf.Atan2(middle.y / count - from.y, middle.x / count - from.x);
            var gaps = new List<float>();
            for (int k = -12; k <= 12; k++)
            {
                float a = aim + k * 2.5f * Mathf.Deg2Rad;
                int skin = 0, found = -1;
                for (int s = 0; s < 500; s++)
                {
                    int x = Mathf.RoundToInt(from.x + Mathf.Cos(a) * s), y = Mathf.RoundToInt(from.y + Mathf.Sin(a) * s);
                    if (x < 0 || y < 0 || x >= 640 || y >= 360) break;
                    if (body[y * 640 + x]) skin = s;
                    else if (paint[y * 640 + x]) { found = s; break; }
                }
                if (found >= 0) gaps.Add(Mathf.Max(0, found - skin - 1));
            }
            if (gaps.Count < 4) return "";
            gaps.Sort();
            float metre = 360f / (2f * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * -_cam.transform.position.z);
            return (gaps[gaps.Count / 2] / metre).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The share of a mesh, by its area on the screen, that is inside the picture.</summary>
        (float, Bounds) Seen(VfxPaintPart part)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            if (!_meshes.TryGetValue(mesh, out var m)) _meshes[mesh] = m = Read(mesh);
            var toWorld = part.transform.localToWorldMatrix;
            Vector3 At(int k) => part.AsDrawn(toWorld.MultiplyPoint3x4(m.v[k]), _cam.transform.position);
            int step = 3 * Mathf.Max(1, m.t.Length / 3 / 1500);
            float all = 0f, inside = 0f;
            var box = new Bounds(At(0), Vector3.zero);
            for (int i = 0; i + 2 < m.t.Length; i += step)
            {
                Vector3 a = At(m.t[i]), b = At(m.t[i + 1]), c = At(m.t[i + 2]);
                box.Encapsulate(a);
                Vector3 mid = _cam.WorldToViewportPoint((a + b + c) / 3f);
                float area = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y));
                all += area;
                if (mid.x >= 0f && mid.x <= 1f && mid.y >= 0f && mid.y <= 1f) inside += area;
            }
            return (all > 0f ? inside / all : 0f, box);
        }

        /// <summary>The paint meshes are not readable at run time, so this goes through the editor.</summary>
        static (Vector3[], int[]) Read(Mesh mesh)
        {
            using var all = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var v = new NativeArray<Vector3>(all[0].vertexCount, Allocator.Temp);
            using var t = new NativeArray<int>((int)mesh.GetIndexCount(0), Allocator.Temp);
            all[0].GetVertices(v);
            all[0].GetIndices(t, 0);
            return (v.ToArray(), t.ToArray());
        }

        /// <summary>How much of the picture above the floor the paint changes: all of it, the left and the right sixth.</summary>
        string Painted(List<VfxPaintPart> parts)
        {
            Color32[] Picture()
            {
                _cam.targetTexture = _small;
                _cam.Render();
                RenderTexture.active = _small;
                _smallTex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
                RenderTexture.active = null;
                _cam.targetTexture = _rt;
                return _smallTex.GetPixels32();
            }
            var fighters = new List<Renderer>(); // they stand in front of the paint, so they are left out
            foreach (var f in Object.FindObjectsByType<FighterView>(FindObjectsSortMode.None))
                foreach (var part in f.GetComponentsInChildren<Renderer>())
                    if (part.enabled) fighters.Add(part);
            foreach (var part in fighters) part.enabled = false;
            var with = Picture();
            foreach (var p in parts) p.GetComponent<MeshRenderer>().enabled = false;
            var without = Picture();
            foreach (var p in parts) p.GetComponent<MeshRenderer>().enabled = true;
            foreach (var part in fighters) part.enabled = true;
            int floor = Mathf.Clamp((int)(_cam.WorldToViewportPoint(new Vector3(_cam.transform.position.x, 0f, 3f)).y * 180f) + 2, 0, 179);
            int hit = 0, left = 0, right = 0, edge = 320 / 6;
            for (int y = floor; y < 180; y++)
                for (int x = 0; x < 320; x++)
                {
                    Color32 a = with[y * 320 + x], b = without[y * 320 + x];
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 12) continue;
                    hit++;
                    if (x < edge) left++;
                    if (x >= 320 - edge) right++;
                }
            float rows = 180 - floor;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000}", hit / (rows * 320f), left / (rows * edge), right / (rows * edge));
        }
    }
}
