using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Editor.MoveSets;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// The strike review for the whole move list, without entering play mode: every attack of both fighters at
    /// point-blank, normal and furthest range, on both sides, on hit and on block. The sim is stepped directly and drawn
    /// with the real models through the same calls as a match; the drawn meshes are then measured.
    /// Options (string, space separated): out=dir only=regex sides=1|2 air=frames crouch=1 rush=1 fighters=Kaito,Ren pictures=1 strip=regex step=cm
    /// Throws are measured frame by frame by <see cref="RunThrows"/>.
    /// With step, every so many centimetres from point-blank to furthest instead of the three ranges.
    ///   sweep.csv     one line per scenario: depth and gap on contact, through the freeze and after; the attacker's sharpest wrist
    ///                 (own: how deep the attacker's hands and arms get into its own head, trunk or thighs, at which frame of the
    ///                 move, negative for the left arm)
    ///   sheet_*.jpg   the middle of the freeze: columns point-blank/normal/far for hit, then block; one row per fighter
    ///   strip_*.jpg   every second tick of one scenario, for judging the motion
    /// </summary>
    public static partial class StrikeSweep
    {
        enum Guarding { None, Block }

        struct Scenario
        {
            public string Attacker, Move, Range;
            public int DistanceCm;
            public Guarding Guard;
            public bool FromRight;
            public string Name => $"{Attacker}_{Move}_{Range}_{(Guard == Guarding.Block ? "block" : "hit")}{(FromRight ? "_right" : "")}";
        }

        /// <summary>Frames before landing at which a jump attack becomes active.</summary>
        static int _airLead = 9;
        /// <summary>The defender crouches instead of standing.</summary>
        static bool _crouches;
        /// <summary>Grounded normals come out of a Drive Rush instead of from standing.</summary>
        static bool _rushes;
        const int TileW = 300, TileH = 330;
        static readonly string[] Ranges = { "blank", "normal", "far" };

        [MenuItem("Concept Haus/Animation/Sweep Every Strike")]
        public static void RunAll()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Run("sides=2 pictures=1");
        }

        /// <summary>For batch mode: runs the options in CH_SWEEP.</summary>
        public static void RunBatch() => Debug.Log("review: " + Run(System.Environment.GetEnvironmentVariable("CH_SWEEP")));

        public static string Run(string options)
        {
            var o = options.Split(' ').Where(x => x.Contains('=')).ToDictionary(x => x.Substring(0, x.IndexOf('=')), x => x.Substring(x.IndexOf('=') + 1));
            string Get(string key, string fallback) => o.TryGetValue(key, out var v) ? v : fallback;
            string dir = Get("out", "Temp/StrikeSweep");
            Directory.CreateDirectory(dir);
            var only = new Regex(Get("only", "."));
            string strip = Get("strip", null);
            bool pictures = Get("pictures", "0") == "1";
            int sides = int.Parse(Get("sides", "1"));
            _airLead = int.Parse(Get("air", "9"));
            _crouches = Get("crouch", "0") == "1";
            _rushes = Get("rush", "0") == "1";
            int every = int.Parse(Get("step", "0"));

            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var stage = new Stage(pictures || strip != null);
            var csv = new StringBuilder("scenario,cm,result,zone,action,frame,contactDepth,freezeMax,freezeMin,afterMax,joint,limbHeight,stepBack,wide,wrist,own,ownAt\n");
            int done = 0;
            foreach (var moveId in stage.MoveIds().Where(id => only.IsMatch(id)))
            {
                var rows = new List<Texture2D[]>();
                foreach (var fighter in Get("fighters", "Kaito,Ren").Split(','))
                {
                    var row = new List<Texture2D>();
                    foreach (var guard in new[] { Guarding.None, Guarding.Block })
                    {
                        var far = stage.Furthest(fighter, moveId, guard);
                        int near = stage.Nearest(moveId);
                        var distances = every > 0
                            ? Enumerable.Range(0, (far - near) / every + 1).Select(i => near + i * every).Append(far).Distinct().ToArray()
                            : new[] { near, (near + far * 2) / 3, far };
                        for (int r = 0; r < distances.Length; r++)
                        for (int side = 0; side < sides; side++)
                        {
                            var s = new Scenario
                            {
                                Attacker = fighter, Move = moveId, Range = every > 0 ? distances[r].ToString() : Ranges[r], Guard = guard, FromRight = side == 1,
                                DistanceCm = distances[r],
                            };
                            bool film = strip != null && Regex.IsMatch(s.Name, strip);
                            var shot = stage.Play(s, csv, pictures && side == 0, film ? Path.Combine(dir, $"strip_{s.Name.Replace('.', '_')}.jpg") : null);
                            if (side == 0) row.Add(shot);
                            done++;
                        }
                    }
                    rows.Add(row.ToArray());
                }
                if (pictures) Save(rows, Path.Combine(dir, $"sheet_{moveId.Replace('.', '_')}.jpg"));
            }
            File.WriteAllText(Path.Combine(dir, "sweep.csv"), csv.ToString());
            return $"{done} scenarios in {clock.Elapsed.TotalSeconds:0} s, {dir}";
        }

        static void Save(List<Texture2D[]> rows, string path)
        {
            int cols = rows.Max(r => r.Length);
            var sheet = new Texture2D(TileW * cols, TileH * rows.Count, TextureFormat.RGB24, false);
            for (int y = 0; y < rows.Count; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] == null) continue;
                sheet.SetPixels32(x * TileW, (rows.Count - 1 - y) * TileH, TileW, TileH, rows[y][x].GetPixels32());
                Object.DestroyImmediate(rows[y][x]);
            }
            File.WriteAllBytes(path, sheet.EncodeToJPG(88));
            Object.DestroyImmediate(sheet);
        }

        /// <summary>The two fighters, drawn from a sim that is stepped by hand.</summary>
        sealed partial class Stage : System.IDisposable
        {
            readonly SimData _asKaito, _asRen;
            readonly Dictionary<string, FighterView> _views = new Dictionary<string, FighterView>();
            readonly SimEvents _events = new SimEvents();
            readonly Camera _cam;
            readonly RenderTexture _rt;
            readonly Mesh _baked;
            readonly List<Vector3> _verts = new List<Vector3>();
            readonly Dictionary<(SkinnedMeshRenderer, string), int[]> _picked = new Dictionary<(SkinnedMeshRenderer, string), int[]>();
            readonly bool _asyncShaders = EditorSettings.asyncShaderCompilation;
            GameState _s;
            SimData _data;

            public Stage(bool draws)
            {
                var kaito = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSetGenerator.KaitoCharacterPath).Bake();
                var ren = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSetGenerator.RenCharacterPath).Bake();
                var rules = RulesTable.CreateDefault();
                _asKaito = new SimData(rules, kaito, ren);
                _asRen = new SimData(rules, ren, kaito);

                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                _baked = new Mesh(); // after the scene change, which clears loose objects
                EditorSettings.asyncShaderCompilation = false;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.6f, 0.62f, 0.68f);
                RenderSettings.ambientEquatorColor = new Color(0.42f, 0.4f, 0.4f);
                RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.17f);
                var key = new GameObject("Key").AddComponent<Light>();
                key.type = LightType.Directional; key.intensity = 1.5f; key.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.localScale = new Vector3(20f, 0.02f, 6f);
                floor.transform.position = new Vector3(0f, -0.01f, 0f);

                foreach (var name in new[] { "Kaito", "Ren" })
                {
                    var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == name);
                    var view = new GameObject(name).AddComponent<FighterView>();
                    view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                    view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var outfit = view.Model.GetComponent<ModularOutfit>();
                    if (outfit != null) outfit.Refresh(); // Awake does not run in edit mode
                    foreach (var smr in view.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    _views[name] = view;
                }
                if (!draws) return;
                _cam = new GameObject("Camera").AddComponent<Camera>();
                _cam.fieldOfView = 24f;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
                _rt = new RenderTexture(TileW, TileH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                _cam.targetTexture = _rt;
            }

            public void Dispose()
            {
                foreach (var v in _views.Values)
                {
                    var field = typeof(FighterView).GetField("_animator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    (field.GetValue(v) as FighterAnimator)?.Dispose();
                    Object.DestroyImmediate(v.gameObject);
                }
                EditorSettings.asyncShaderCompilation = _asyncShaders;
                Object.DestroyImmediate(_baked);
                if (_rt != null) { _cam.targetTexture = null; Object.DestroyImmediate(_rt); }
            }

            /// <summary>Every attack either fighter has.</summary>
            public IEnumerable<string> MoveIds() => _asKaito.P1.Moves.Concat(_asKaito.P2.Moves).Select(m => m.Id).Distinct();

            SimData DataFor(string attacker) => attacker == "Ren" ? _asRen : _asKaito;

            MoveDef Move(string attacker, string id)
            {
                var t = DataFor(attacker).P1;
                return t.Moves[t.IndexOf(id)];
            }

            public int Nearest(string id) => id.StartsWith("j.") ? 45 : 60;

            // ------------------------------------------------------------------ driving the sim

            void Reset(in Scenario s)
            {
                _data = DataFor(s.Attacker);
                _s = GameState.CreateFighting(_data.Rules);
                int half = Units.Cm(s.DistanceCm) / 2 * (s.FromRight ? -1 : 1);
                _s.P1.X = -half; _s.P2.X = half;
                _s.P1.Facing = (sbyte)(s.FromRight ? -1 : 1);
                _s.P2.Facing = (sbyte)-_s.P1.Facing;
                _s.P1.Super = _data.Rules.Config.SuperBar * _data.Rules.Config.SuperBars;
                if (s.Move == "CA") _s.P1.Health = _data.Rules.Config.CriticalArtHealth;
            }

            /// <summary>
            /// Starts the move straight away, as the buffer would: a jump attack on the way down, timed so that it is
            /// active at the height it would land at.
            /// </summary>
            void StartMove(in Scenario s)
            {
                var m = Move(s.Attacker, s.Move);
                int index = _data.P1.IndexOf(s.Move);
                _s.P1.Input.Push(default);
                if (m.Posture == Posture.Airborne)
                {
                    var rules = _data.Rules;
                    _s.P1.Start(ActionId.Jump);
                    _s.P1.Flags |= FighterFlags.Airborne;
                    _s.P1.JumpDir = 1;
                    _s.P1.VelY = rules.JumpVelocity;
                    _s.P1.VelX = 0;
                    int lead = rules.Config.JumpAirFrames - m.Startup - _airLead;
                    for (int i = 0; i < lead; i++) Tick(s, false);
                }
                bool rush = _rushes && m.Kind == MoveKind.Normal && m.Posture != Posture.Airborne;
                if (rush)
                {
                    // run in from further out, and strike once the scenario's distance is reached
                    _s.P1.X -= _s.P1.Facing * Units.Cm(120);
                    FighterLogic.StartDriveRush(ref _s.P1, false, 0, _s.Frame, _data.Rules.Config, _events);
                    for (int i = 0; i < 60 && _s.P1.ActionId == ActionId.DriveRush && Units.Abs(_s.P2.X - _s.P1.X) > Units.Cm(s.DistanceCm); i++) Tick(s, false);
                }
                FighterLogic.StartMove(ref _s.P1, index, 0, _s.Frame, _data.P1, _data.Rules.Config, _events);
                if (rush) _s.P1.Flags |= FighterFlags.DriveRushBonus;
            }

            void Tick(in Scenario s, bool guards)
            {
                var m = Move(s.Attacker, s.Move);
                var height = m.Projectile != null ? m.Projectile.Hit.Height : m.Hits.Length > 0 ? m.Hits[0].Height : HitHeight.Mid;
                InputFrame p2 = _crouches ? InputFrame.FromNumpad(2, _s.P2.Facing, InputBits.None) : default;
                if (s.Guard == Guarding.Block && guards)
                    p2 = InputFrame.FromNumpad(height == HitHeight.Low || _crouches && height == HitHeight.Mid ? 1 : 4, _s.P2.Facing, InputBits.None);
                _events.Clear();
                Simulation.Step(ref _s, default, p2, _data, _events);
            }

            /// <summary>Holds back just before the contact, so the defender does not walk off first.</summary>
            bool Guards(in Scenario s)
            {
                if (_s.P2.ActionId.IsBlockstun()) return true;
                var m = Move(s.Attacker, s.Move);
                return !_s.P1.InMove || _s.P1.ActionFrame >= m.Startup - 1;
            }

            bool Lands(in Scenario s)
            {
                Reset(s);
                Tick(s, false);
                StartMove(s);
                for (int i = 0; i < 90; i++)
                {
                    Tick(s, Guards(s));
                    if (Touched(s)) return true;
                    if (!_s.P1.InMove) return false;
                }
                return false;
            }

            bool Touched(in Scenario s) => s.Guard == Guarding.Block
                ? _s.P2.ActionId.IsBlockstun() : _s.P2.ComboHits > 0 || _s.P2.ActionId == ActionId.Thrown;

            /// <summary>Furthest distance in cm this move still lands from, a little inside the limit.</summary>
            public int Furthest(string attacker, string move, Guarding guard)
            {
                if (Move(attacker, move).Projectile != null) return 220;
                var s = new Scenario { Attacker = attacker, Move = move, Guard = guard };
                int lo = Nearest(move), hi = 300;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) / 2;
                    s.DistanceCm = mid;
                    if (Lands(s)) lo = mid; else hi = mid;
                }
                return Mathf.Max(Nearest(move), lo - 1);
            }

            // ------------------------------------------------------------------ drawing and measuring

            void Draw(in Scenario s)
            {
                var a = _views[s.Attacker];
                var v = _views[s.Attacker == "Ren" ? "Kaito" : "Ren"];
                FighterView.Pair(a, v, _s);
                a.Render(_s.P1, _data.P1, _data.Rules.Config);
                v.Render(_s.P2, _data.P2, _data.Rules.Config);
                FighterView.Interact(a, v, _s, _data);
                // measured without the shake of a hit, which goes to and fro by a few centimetres
                v.transform.position -= FighterView.HitstopShake(_s.P2, FighterView.DefaultHitstopShake);
            }

            public Texture2D Play(Scenario s, StringBuilder csv, bool picture, string film)
            {
                if (DataFor(s.Attacker).P1.IndexOf(s.Move) < 0) return null;
                var m = Move(s.Attacker, s.Move);
                Reset(s);
                for (int i = 0; i < 6; i++) { Tick(s, false); Draw(s); }
                StartMove(s);

                bool throws = m.Kind == MoveKind.Throw;
                Texture2D shot = null;
                var frames = new List<Texture2D>();
                bool touched = false;
                int freeze = 0, after = 0, hits = 0, tick = 0, pauseLeft = 0, pauseFull = 0;
                float first = float.NaN, most = float.MinValue, least = float.MaxValue, late = float.MinValue, step = 0f, height = 0f, joint = 180f, wide = 0f, wrist = 0f;
                string action = "", zone = "";
                int at = 0, ownAt = 0;
                float own = 0f;
                for (; tick < 150; tick++)
                {
                    Tick(s, Guards(s));
                    if (_s.SuperFreeze > 0) continue;
                    Draw(s);
                    if (_s.P1.InMove)
                    {
                        var arms = BodyClearance.ArmsInside(_views[s.Attacker].Model);
                        float deep = Mathf.Max(arms.x, arms.y);
                        if (deep > own) { own = deep; ownAt = _s.P1.ActionFrame * (arms.x > arms.y ? -1 : 1); }
                    }
                    if (film != null && tick % 2 == 0 && frames.Count < 40) frames.Add(Shoot(s));
                    bool frozen = _s.P1.Hitstop > 0 && _s.P1.HitsLanded != 0;
                    if (!frozen || _s.P1.Hitstop > pauseLeft) pauseFull = frozen ? _s.P1.Hitstop : 0;
                    pauseLeft = frozen ? _s.P1.Hitstop : 0;
                    if (!touched && Touched(s))
                    {
                        touched = true;
                        at = _s.P1.ActionFrame;
                        action = _views[s.Attacker == "Ren" ? "Kaito" : "Ren"].CurrentClipKey;
                        zone = _s.P2.HitZone.ToString();
                        if (m.Projectile != null || throws) { if (picture) shot = Shoot(s); }
                    }
                    if (touched && frozen)
                    {
                        freeze++;
                        int left = _s.P1.Hitstop;
                        int full = pauseFull;
                        bool start = left == full, middle = left == Mathf.Max(1, full / 2);
                        if (start) hits++;
                        if (start || middle || left == 1)
                        {
                            var c = Look(s);
                            if (start && hits == 1) { first = c.Depth; height = c.Height; }
                            else { most = Mathf.Max(most, c.Depth); least = Mathf.Min(least, c.Depth); }
                            joint = Mathf.Min(joint, c.Joint);
                            wide = c.Wide;
                            for (int hand = 0; hand < 2; hand++)
                                wrist = Mathf.Max(wrist, HandReview.Measure(_views[s.Attacker].Model, _views[s.Attacker].transform, hand == 0).Bend);
                            step = Mathf.Abs(_views[s.Attacker].transform.position.x - SimSpace.ToMeters(_s.P1.X));
                            if (middle && picture && shot == null) shot = Shoot(s);
                        }
                    }
                    else if (touched && after < 6 && !throws)
                    {
                        after++;
                        late = Mathf.Max(late, Look(s).Depth);
                    }
                    if (touched && !_s.P1.InMove && !throws || tick > (m.Projectile != null ? 110 : 40) && !touched && !_s.P1.InMove) break;
                    if (throws && tick > 75) break;
                }
                if (picture && shot == null) shot = Shoot(s);
                csv.AppendLine(string.Join(",", s.Name, s.DistanceCm, touched ? s.Guard == Guarding.Block ? "block" : "hit" + _s.P2.ComboHits + "/" + hits : "WHIFF",
                    zone, action, at, Cm(first), Cm(most), Cm(least), Cm(late), joint.ToString("0"), Cm(height), Cm(step), Cm(wide), wrist.ToString("0"), Cm(own), ownAt));
                if (film != null) Film(frames, film);
                return shot;
            }

            static string Cm(float m) => float.IsNaN(m) || Mathf.Abs(m) > 10f ? "" : (m * 100f).ToString("0.0", CultureInfo.InvariantCulture);

            static void Film(List<Texture2D> frames, string path)
            {
                const int cols = 8;
                var rows = new List<Texture2D[]>();
                for (int i = 0; i < frames.Count; i += cols) rows.Add(frames.Skip(i).Take(cols).ToArray());
                Save(rows, path);
            }

            Texture2D Shoot(in Scenario s)
            {
                float middle = _views.Values.Average(v => v.transform.position.x);
                float lift = Mathf.Max(0f, SimSpace.ToMeters(Mathf.Max(_s.P1.Y, _s.P2.Y)) - 0.35f) * 0.5f;
                float far = Mathf.Max(5.2f, 2.6f + 2f * SimSpace.ToMeters(Mathf.Abs(_s.P1.X - _s.P2.X)));
                _cam.transform.SetPositionAndRotation(new Vector3(middle, 0.98f + lift, -far), Quaternion.identity);
                _cam.Render();
                var before = RenderTexture.active;
                RenderTexture.active = _rt;
                var tex = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
                tex.Apply();
                RenderTexture.active = before;
                return tex;
            }

            struct Contact { public float Depth, Height, Joint, Wide; }

            /// <summary>
            /// Depth of the limb's front-most point past the front of what it meets at that height: the body for a hit,
            /// the nearer of guard and body for a block. Negative is a gap: no more than the distance the camera sees between them,
            /// since a fist coming down on top of a guard meets it below its front-most point.
            /// </summary>
            Contact Look(in Scenario s)
            {
                var a = _views[s.Attacker];
                var v = _views[s.Attacker == "Ren" ? "Kaito" : "Ren"];
                var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(s.Attacker));
                set.TryGet(s.Move, out var entry);
                var limb = entry.contactLimb;
                bool kick = ContactCorrection.IsKick(limb), left = limb == FighterAnimationSet.ContactLimb.LeftFoot || limb == FighterAnimationSet.ContactLimb.LeftHand;
                string side = left ? "Left" : "Right";
                float dir = _s.P1.Facing;
                float tip = float.MinValue, front = float.MaxValue;
                Vector3 at = default;
                var limbAt = new List<Vector3>();
                foreach (var p in Skinned(a.Model, side + kick, b => kick ? b == side + "Foot" || b == side + "Toes" : b.StartsWith(side) && IsHand(b)))
                {
                    limbAt.Add(p);
                    if (p.x * dir > tip) { tip = p.x * dir; at = p; }
                }
                bool guard = _s.P2.ActionId.IsBlockstun();
                float near = float.MaxValue, far = float.MinValue;
                var metAt = new List<Vector3>();
                foreach (var p in Skinned(v.Model, guard ? "guard" : "body", b => IsBody(b) || IsLeg(b) || guard && IsArm(b)))
                {
                    metAt.Add(p);
                    if (Mathf.Abs(p.y - at.y) > 0.05f) continue;
                    if (p.x * dir < front) front = p.x * dir;
                    near = Mathf.Min(near, p.z); far = Mathf.Max(far, p.z);
                }
                float depth = front == float.MaxValue ? -9f : tip - front;
                if (depth < 0f)
                {
                    depth = Mathf.Max(depth, -Between(limbAt, metAt));
                }
                Vector3 Bone(HumanBodyBones r, HumanBodyBones l) => a.Model.GetBoneTransform(left ? l : r).position;
                Vector3 up = kick ? Bone(HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftUpperLeg) : Bone(HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm);
                Vector3 mid = kick ? Bone(HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftLowerLeg) : Bone(HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm);
                Vector3 end = kick ? Bone(HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot) : Bone(HumanBodyBones.RightHand, HumanBodyBones.LeftHand);
                return new Contact
                {
                    Depth = depth, Height = at.y, Joint = Vector3.Angle(up - mid, end - mid),
                    Wide = Mathf.Max(0f, near - at.z, at.z - far),
                };
            }

            /// <summary>Distance between two meshes as seen from the fight camera, to a few millimetres (every few points of each); large when over 20 cm.</summary>
            static float Between(List<Vector3> a, List<Vector3> b)
            {
                var box = new Bounds(a[0], Vector3.zero);
                foreach (var p in a) box.Encapsulate(p);
                box.Expand(0.4f);
                b.RemoveAll(q => !box.Contains(q));
                int stepA = Mathf.Max(1, a.Count / 300), stepB = Mathf.Max(1, b.Count / 1500);
                float closest = 81f;
                for (int i = 0; i < a.Count; i += stepA)
                for (int j = 0; j < b.Count; j += stepB) closest = Mathf.Min(closest, ((Vector2)(a[i] - b[j])).sqrMagnitude);
                return Mathf.Sqrt(closest);
            }

            static bool IsHand(string b) => b.EndsWith("Hand") || b.Contains("Index") || b.Contains("Middle") || b.Contains("Ring") || b.Contains("Little");
            static bool IsBody(string b) => b == "Hips" || b == "Spine" || b == "Chest" || b == "UpperChest" || b == "Neck" || b == "Head";
            static bool IsLeg(string b) => b.EndsWith("UpperLeg") || b.EndsWith("LowerLeg") || b.EndsWith("Foot");
            static bool IsArm(string b) => b.EndsWith("LowerArm") || b.EndsWith("UpperArm") || IsHand(b);

            /// <summary>Points of the drawn meshes on the picked bones; for the face, without hair and eyes.</summary>
            IEnumerable<Vector3> Skinned(Animator model, string part, System.Func<string, bool> pick, bool face = false)
            {
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.sharedMesh == null || !smr.enabled || face && (smr.name.ToLowerInvariant().Contains("hair") || smr.name.ToLowerInvariant().Contains("eye"))) continue;
                    if (!_picked.TryGetValue((smr, part), out var chosen))
                    {
                        var bones = smr.bones;
                        var weights = smr.sharedMesh.boneWeights;
                        var list = new List<int>();
                        for (int i = 0; i < weights.Length; i++)
                        {
                            int b = weights[i].boneIndex0;
                            if (b < bones.Length && bones[b] != null && pick(bones[b].name)) list.Add(i);
                        }
                        _picked[(smr, part)] = chosen = list.ToArray();
                    }
                    if (chosen.Length == 0) continue;
                    smr.BakeMesh(_baked, true);
                    _baked.GetVertices(_verts);
                    if (_verts.Count <= chosen[chosen.Length - 1]) continue;
                    var toWorld = smr.transform.localToWorldMatrix;
                    foreach (int i in chosen) yield return toWorld.MultiplyPoint3x4(_verts[i]);
                }
            }
        }
    }
}
