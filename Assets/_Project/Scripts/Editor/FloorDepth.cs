using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// How deep each part of a falling, lying and rising body is under the floor, frame by frame, on what is really drawn:
    /// skin hidden under clothes does not count, the clothes do. Every way of going down is played, from the hit that causes
    /// it until the fighter is back up, or for a while longer after a K.O.
    /// </summary>
    public static partial class StrikeSweep
    {
        public static readonly string[] BodyParts = { "Hips", "Chest", "Shoulders", "Head", "LArm", "RArm", "LHand", "RHand", "LThigh", "RThigh", "LShin", "RShin", "LFoot", "RFoot", "Tails" };

        const int TailPart = 14;

        /// <summary>The parts <see cref="DepthPicture.Slid"/> is about, and how close to the floor counts as touching it, in metres.</summary>
        static readonly int[] EndParts = { 12, 13, 6, 7 };
        const float Touching = 0.01f;

        public struct DepthPicture
        {
            public string Fighter, Fall, Clip;
            public ActionId Action;
            /// <summary>Counted from the start of the scene, and within the action on screen.</summary>
            public int Tick, Frame;
            public bool Airborne, Paused;
            /// <summary>Lowest point of every one of <see cref="BodyParts"/> above the floor, in metres.</summary>
            public float[] Low;
            /// <summary>The mesh that has it.</summary>
            public string[] Mesh;
            /// <summary>Both feet, both hands.</summary>
            public Vector3[] Ends;
            /// <summary>
            /// How far each of <see cref="Ends"/> slid over the floor since the picture before, in metres: the way of the
            /// stillest point that touched the floor in both. Rolling over the toes or turning on the ball of the foot is not
            /// sliding. Below zero: not on the floor.
            /// </summary>
            public float[] Slid;

            /// <summary>The lowest point of all, without the loose tails of belt, coat and headband.</summary>
            public float Lowest => Low.Take(TailPart).Min();
            public string LowestPart => BodyParts[System.Array.IndexOf(Low, Lowest)];
        }

        /// <summary>
        /// name, move of the other fighter (none: put straight into the action), action, zone, distance in cm (c: in the corner), knocks out.
        /// </summary>
        static readonly (string Name, string Move, ActionId Action, HitZone Zone, int Cm, bool Corner, bool Out)[] Ways =
        {
            ("Head", "", ActionId.Knockdown, HitZone.Head, 0, false, false),
            ("Body", "", ActionId.Knockdown, HitZone.Body, 0, false, false),
            ("Leg", "", ActionId.Knockdown, HitZone.Leg, 0, false, false),
            ("Land", "", ActionId.Knockdown, HitZone.Falling, 0, false, false),
            ("Crumple", "", ActionId.Crumple, HitZone.Body, 0, false, false),
            ("DriveImpact", "DI", 0, 0, 100, false, false),
            ("WallSplat", "DI", 0, 0, 100, true, false),
            ("Sweep", "2HK", 0, 0, 90, false, false),
            ("Throw", "Throw", 0, 0, 70, false, false),
            ("BackThrow", "BackThrow", 0, 0, 70, false, false),
            ("RisingFist", "623HP", 0, 0, 80, false, false),
            ("Cyclone", "214HK", 0, 0, 90, false, false),
            ("Super", "SA3", 0, 0, 90, false, false),
            ("KOHead", "5HP", 0, 0, 80, false, true),
            ("KOBody", "5MK", 0, 0, 80, false, true),
            ("KOLeg", "2HK", 0, 0, 90, false, true),
            ("KOThrow", "Throw", 0, 0, 70, false, true),
            ("KOBackThrow", "BackThrow", 0, 0, 70, false, true),
            ("KORisingFist", "623HP", 0, 0, 80, false, true),
        };

        public static IEnumerable<string> WaysDown => Ways.Select(w => w.Name);

        /// <summary>For batch mode: only=regex and every=frames from CH_SWEEP; writes CH_OUT/depth.csv, and pictures of the frames asked for with shots=from-to.</summary>
        public static void RunDepthBatch()
        {
            string dir = System.Environment.GetEnvironmentVariable("CH_OUT") ?? "Temp/FloorDepth", options = System.Environment.GetEnvironmentVariable("CH_SWEEP") ?? "";
            Directory.CreateDirectory(dir);
            if (options.Contains("refresh")) AnimationPhaseMarkers.RefreshSets();
            if (options.Contains("skin")) SkinPoints.Refresh();
            string N(float f) => (f * 100f).ToString("0.0", CultureInfo.InvariantCulture);
            var csv = new StringBuilder("fighter,fall,tick,action,frame,clip,airborne,paused,lowest,part," + string.Join(",", BodyParts) + "," + string.Join(",", BodyParts.Select(p => p + "Mesh")) + ",lfx,lfy,lfz,rfx,rfy,rfz,lhx,lhy,lhz,rhx,rhy,rhz,lfs,rfs,lhs,rhs\n");
            foreach (var p in Depths(options, options.Contains("shots") ? dir : null))
                csv.AppendLine(string.Join(",", p.Fighter, p.Fall, p.Tick, p.Action, p.Frame, p.Clip, p.Airborne ? 1 : 0, p.Paused ? 1 : 0, N(p.Lowest), p.LowestPart,
                    string.Join(",", p.Low.Select(N)), string.Join(",", p.Mesh), string.Join(",", p.Ends.Select(e => $"{N(e.x)},{N(e.y)},{N(e.z)}")), string.Join(",", p.Slid.Select(N))));
            File.WriteAllText(Path.Combine(dir, "depth.csv"), csv.ToString());
        }

        public static List<DepthPicture> Depths(string options, string pictures = null)
        {
            string Get(string key, string fallback) => Regex.Match(options, $@"(?:^|\s){key}=(\S+)") is { Success: true } m ? m.Groups[1].Value : fallback;
            var only = new Regex(Get("only", "."));
            var range = Get("shots", "0-0").Split('-').Select(int.Parse).ToArray();
            int every = int.Parse(Get("every", "1"));
            var all = new List<DepthPicture>();
            _crouches = _rushes = false;
            using var stage = new Stage(pictures != null);
            foreach (string fighter in new[] { "Kaito", "Ren" })
                foreach (var way in Ways.Where(w => only.IsMatch($"{fighter}_{w.Name}")))
                    stage.GoDown(fighter, way, all, pictures, range[0], range[1], every);
            return all;
        }

        sealed partial class Stage
        {
            readonly Dictionary<SkinnedMeshRenderer, (int[] Drawn, int[] Part)> _drawn = new Dictionary<SkinnedMeshRenderer, (int[], int[])>();
            /// <summary>The points of hands and feet that touched the floor in the picture before.</summary>
            Dictionary<(SkinnedMeshRenderer, int), Vector3> _touched = new Dictionary<(SkinnedMeshRenderer, int), Vector3>();

            public void GoDown(string fighter, (string Name, string Move, ActionId Action, HitZone Zone, int Cm, bool Corner, bool Out) way,
                               List<DepthPicture> all, string pictures, int from, int to, int every)
            {
                bool hit = way.Move != "";
                var s = new Scenario { Attacker = fighter == "Ren" ? "Kaito" : "Ren", Move = hit ? way.Move : "5LP", Range = "floor", DistanceCm = hit ? way.Cm : 380 };
                var view = _views[fighter];
                Reset(s);
                if (way.Corner)
                {
                    _s.P2.X = _data.Rules.Config.StageHalfWidth - Units.Cm(40);
                    _s.P1.X = _s.P2.X - Units.Cm(way.Cm);
                }
                if (way.Out) _s.P2.Health = 1;
                var ropes = view.GetComponentInChildren<SpringBoneChain>();
                if (ropes != null) ropes.Build();
                void Show() { Draw(s); if (ropes != null) ropes.Advance(1f / 60f); }
                for (int i = 0; i < 8; i++) { Tick(s, false); Show(); }
                if (hit) StartMove(s);
                else
                {
                    _s.P2.Start(way.Action);
                    _s.P2.HitZone = way.Zone;
                    _s.P2.Stun = (short)(way.Action == ActionId.Crumple ? _data.Rules.Config.CrumpleFrames : _data.Rules.Config.KnockdownFrames);
                }
                bool struck = false, down = false;
                int facing = _s.P2.Facing;
                _touched.Clear();
                int up = 0, lying = 0;
                for (int tick = 0; tick < 420 && up < 12 && lying < 70; tick++)
                {
                    if (hit || tick > 0) Tick(s, false);
                    if (_s.SuperFreeze > 0) continue;
                    Show();
                    var id = _s.P2.ActionId;
                    bool falls = id == ActionId.Knockdown || id == ActionId.KO || id == ActionId.Crumple || id == ActionId.WallSplat || id == ActionId.AirHit || id == ActionId.Thrown;
                    struck |= falls;
                    down |= id == ActionId.Knockdown || id == ActionId.KO;
                    if (!struck) { if (tick > 120) break; continue; }
                    if (down && !falls) up++;
                    if (id == ActionId.KO && !_s.P2.Airborne) lying++;
                    if (_s.P2.Facing != facing) _touched.Clear(); // the model is mirrored: left and right change places
                    facing = _s.P2.Facing;
                    var p = Deep(view);
                    p.Fighter = fighter; p.Fall = way.Name; p.Clip = view.CurrentClipKey; p.Action = id;
                    p.Tick = tick; p.Frame = _s.P2.ActionFrame; p.Airborne = _s.P2.Airborne || _s.P2.Y != 0; p.Paused = _s.P2.Hitstop > 0;
                    all.Add(p);
                    if (pictures == null || !(id == ActionId.Knockdown || id == ActionId.KO) || p.Frame < from || p.Frame > to || (p.Frame - from) % every != 0 || p.Paused) continue;
                    var shot = Photo(view);
                    File.WriteAllBytes(Path.Combine(pictures, $"{fighter}_{way.Name}_{p.Frame:000}.jpg"), shot.EncodeToJPG(92));
                    Object.DestroyImmediate(shot);
                }
            }

            /// <summary>The body close up from just above the floor, large enough to see where skin meets it.</summary>
            Texture2D Photo(FighterView view)
            {
                const int w = 1280, h = 640;
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
                var hips = view.Model.GetBoneTransform(HumanBodyBones.Hips).position;
                _cam.fieldOfView = 24f;
                _cam.transform.SetPositionAndRotation(new Vector3(hips.x, 0.75f, -4.2f), Quaternion.Euler(6f, 0f, 0f));
                _cam.targetTexture = rt;
                _cam.aspect = w / (float)h;
                _cam.Render();
                var before = RenderTexture.active;
                RenderTexture.active = rt;
                var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                shot.Apply();
                RenderTexture.active = before;
                _cam.targetTexture = _rt;
                _cam.ResetAspect();
                RenderTexture.ReleaseTemporary(rt);
                return shot;
            }

            static int PartOf(Transform bone)
            {
                for (var t = bone; t != null; t = t.parent)
                {
                    string n = t.name;
                    if (n.StartsWith(SpringBoneChain.Prefix)) return TailPart;
                    int side = n.StartsWith("Right") ? 1 : 0;
                    if (n == "Hips" || n == "Spine") return 0;
                    if (n == "Chest") return 1;
                    if (n == "UpperChest" || n.EndsWith("Shoulder")) return 2;
                    if (n == "Neck" || n == "Head") return 3;
                    if (n.EndsWith("Hand")) return 6 + side;
                    if (n.EndsWith("Arm")) return 4 + side;
                    if (n.EndsWith("UpperLeg")) return 8 + side;
                    if (n.EndsWith("Foot")) return 12 + side;
                    if (n.EndsWith("LowerLeg")) return 10 + side;
                }
                return 0;
            }

            DepthPicture Deep(FighterView view)
            {
                var low = Enumerable.Repeat(9f, BodyParts.Length).ToArray();
                var mesh = new string[BodyParts.Length];
                var touching = new Dictionary<(SkinnedMeshRenderer, int), Vector3>();
                var slid = Enumerable.Repeat(-1f, EndParts.Length).ToArray();
                foreach (var smr in view.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled || smr.sharedMesh == null) continue;
                    if (!_drawn.TryGetValue(smr, out var points))
                    {
                        var weights = smr.sharedMesh.boneWeights;
                        var parts = smr.bones.Select(PartOf).ToArray();
                        var used = smr.sharedMesh.triangles.Distinct().ToArray();
                        _drawn[smr] = points = (used, used.Select(i => weights.Length > 0 ? parts[weights[i].boneIndex0] : 3).ToArray());
                    }
                    smr.BakeMesh(_baked, true);
                    _baked.GetVertices(_verts);
                    var m = smr.transform.localToWorldMatrix;
                    for (int i = 0; i < points.Drawn.Length; i++)
                    {
                        Vector3 at = m.MultiplyPoint3x4(_verts[points.Drawn[i]]);
                        float y = at.y;
                        int part = points.Part[i], end = y < Touching ? System.Array.IndexOf(EndParts, part) : -1;
                        if (end >= 0)
                        {
                            touching[(smr, i)] = at;
                            if (_touched.TryGetValue((smr, i), out var was))
                            {
                                float way = new Vector2(at.x - was.x, at.z - was.z).magnitude;
                                if (slid[end] < 0f || way < slid[end]) slid[end] = way;
                            }
                        }
                        if (y >= low[part]) continue;
                        low[part] = y;
                        mesh[part] = smr.name;
                    }
                }
                _touched = touching;
                Vector3 At(HumanBodyBones b) => view.Model.GetBoneTransform(b).position;
                return new DepthPicture { Low = low, Mesh = mesh, Slid = slid, Ends = new[] { At(HumanBodyBones.LeftFoot), At(HumanBodyBones.RightFoot), At(HumanBodyBones.LeftHand), At(HumanBodyBones.RightHand) } };
            }
        }
    }
}
