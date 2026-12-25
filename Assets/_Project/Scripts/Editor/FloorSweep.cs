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
    /// Every way of ending on the floor and getting up again, on the real models, without play mode: whether the body stays on
    /// top of the floor, whether its weight is over what touches it, and whether planted feet stay where they are.
    /// </summary>
    public static partial class StrikeSweep
    {
        public struct FloorPicture
        {
            public string Fighter, Clip;
            /// <summary>The bone nearest to the lowest point.</summary>
            public string LowestPart;
            public int Frame;
            /// <summary>Lowest point of the body, and how far the weight is outside of what touches the floor, in metres.</summary>
            public float Lowest, OffBalance;
            public Vector3 LeftFoot, RightFoot, LeftHand, RightHand, Hips;
        }

        public static readonly HitZone[] Falls = { HitZone.Head, HitZone.Body, HitZone.Leg, HitZone.Falling, HitZone.Slumped, HitZone.Walled, HitZone.Turned };

        /// <summary>For batch mode: only=regex and every=frames from CH_SWEEP; writes CH_OUT/floor.csv and a sheet of pictures per fall.</summary>
        public static void RunFloorBatch()
        {
            string dir = System.Environment.GetEnvironmentVariable("CH_OUT") ?? "Temp/FloorSweep", options = System.Environment.GetEnvironmentVariable("CH_SWEEP") ?? "";
            Directory.CreateDirectory(dir);
            if (options.Contains("refresh")) AnimationPhaseMarkers.RefreshSets(); // right after building clips
            string N(float f) => f.ToString("0.000", CultureInfo.InvariantCulture);
            string V(Vector3 v) => $"{N(v.x)},{N(v.y)},{N(v.z)}";
            var csv = new StringBuilder("fighter,clip,frame,lowest,offBalance,lfx,lfy,lfz,rfx,rfy,rfz,lhx,lhy,lhz,rhx,rhy,rhz,hx,hy,hz,part\n");
            foreach (var p in Floors(options, dir))
                csv.AppendLine($"{p.Fighter},{p.Clip},{p.Frame},{N(p.Lowest)},{N(p.OffBalance)},{V(p.LeftFoot)},{V(p.RightFoot)},{V(p.LeftHand)},{V(p.RightHand)},{V(p.Hips)},{p.LowestPart}");
            File.WriteAllText(Path.Combine(dir, "floor.csv"), csv.ToString());

            // how far each arm is wound up against the stance at the end of a fall: 4 is a whole turn
            var turns = new StringBuilder("fighter,clip,arm,turn,jumps\n");
            foreach (string fighter in new[] { "Kaito", "Ren" })
            {
                var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
                set.TryGet(FighterAnimationSet.Keys.Idle, out var idle);
                foreach (var e in set.entries.Where(e => e.clip != null && e.key.StartsWith("Knockdown")))
                foreach (string arm in new[] { "Left Arm", "Left Forearm", "Right Arm", "Right Forearm" })
                {
                    var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), arm + " Twist In-Out");
                    var curve = AnimationUtility.GetEditorCurve(e.clip, binding);
                    float from = AnimationUtility.GetEditorCurve(idle.clip, binding).Evaluate(0f);
                    var jumps = Enumerable.Range(1, Mathf.RoundToInt(e.clip.length * 60f)).Where(f => Mathf.Abs(curve.Evaluate(f / 60f) - curve.Evaluate((f - 1) / 60f)) > 0.5f);
                    turns.AppendLine($"{fighter},{e.key},{arm},{N(curve.Evaluate(e.clip.length) - from)},{string.Join(" ", jumps)}");
                }
            }
            File.WriteAllText(Path.Combine(dir, "turns.csv"), turns.ToString());
        }

        public static List<FloorPicture> Floors(string options, string pictures = null)
        {
            string Get(string key, string fallback) => Regex.Match(options, $@"(?:^|\s){key}=(\S+)") is { Success: true } m ? m.Groups[1].Value : fallback;
            var only = new Regex(Get("only", "."));
            int every = int.Parse(Get("every", "3"));
            var all = new List<FloorPicture>();
            _crouches = _rushes = false;
            using var stage = new Stage(pictures != null);
            foreach (string fighter in new[] { "Kaito", "Ren" })
                foreach (var fall in Falls.Where(f => only.IsMatch($"{fighter}_{f}")))
                    stage.Fall(fighter, fall, all, pictures != null ? Path.Combine(pictures, $"floor_{fighter}_{fall}.jpg") : null, every);
            return all;
        }

        sealed partial class Stage
        {
            /// <summary>Lays the second player down and lets them get up, with the other one out of the way.</summary>
            public void Fall(string fighter, HitZone fall, List<FloorPicture> all, string path, int every)
            {
                var s = new Scenario { Attacker = fighter == "Ren" ? "Kaito" : "Ren", Move = "5LP", Range = "floor", DistanceCm = 380 };
                Reset(s);
                for (int i = 0; i < 6; i++) { Tick(s, false); Draw(s); }
                _s.P2.Start(ActionId.Knockdown);
                _s.P2.HitZone = fall;
                _s.P2.Stun = (short)_data.Rules.Config.KnockdownFrames;
                var view = _views[fighter];
                var shots = new List<Texture2D>();
                for (int frame = 1; frame <= _data.Rules.Config.KnockdownFrames + 6; frame++)
                {
                    Draw(s);
                    all.Add(Measure(fighter, view, frame));
                    if (path != null && (frame - 1) % every == 0) shots.Add(ShootFloor(view, fall == HitZone.Slumped ? 0.1f : 0.45f));
                    Tick(s, false);
                }
                if (path != null) Film(shots, path);
            }

            FloorPicture Measure(string fighter, FighterView view, int frame)
            {
                var low = new Bounds();
                float lowest = float.MaxValue;
                Vector3 lowestAt = Vector3.zero;
                bool any = false;
                foreach (var smr in view.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled || Regex.IsMatch(smr.name, "Coat|Belt|Hair|Band", RegexOptions.IgnoreCase)) continue;
                    smr.BakeMesh(_baked, true);
                    _baked.GetVertices(_verts);
                    var m = smr.transform.localToWorldMatrix;
                    foreach (var v in _verts)
                    {
                        var p = m.MultiplyPoint3x4(v);
                        if (p.y < lowest) { lowest = p.y; lowestAt = p; }
                        if (p.y > 0.05f) continue;
                        if (any) low.Encapsulate(p); else low = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                }
                Vector3 At(HumanBodyBones b) => view.Model.GetBoneTransform(b).position;
                // about where the weight of a body is: trunk and head, arms, legs
                Vector3 trunk = Vector3.Lerp(At(HumanBodyBones.Hips), At(HumanBodyBones.Neck), 0.55f), legs = Vector3.zero, arms = Vector3.zero;
                foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }) legs += At(b) / 8f;
                foreach (var b in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) arms += At(b) / 2f;
                var weight = trunk * 0.5f + At(HumanBodyBones.Head) * 0.08f + legs * 0.32f + arms * 0.1f;
                float off = !any ? 9f : Mathf.Max(0f, Mathf.Max(low.min.x - weight.x, weight.x - low.max.x), Mathf.Max(low.min.z - weight.z, weight.z - low.max.z));
                return new FloorPicture
                {
                    Fighter = fighter, Clip = view.CurrentClipKey, Frame = frame, Lowest = lowest, OffBalance = off,
                    LowestPart = Enumerable.Range(0, (int)HumanBodyBones.LastBone).Select(b => view.Model.GetBoneTransform((HumanBodyBones)b)).Where(t => t != null)
                        .OrderBy(t => (t.position - lowestAt).sqrMagnitude).First().name,
                    LeftFoot = At(HumanBodyBones.LeftFoot), RightFoot = At(HumanBodyBones.RightFoot),
                    LeftHand = At(HumanBodyBones.LeftHand), RightHand = At(HumanBodyBones.RightHand), Hips = At(HumanBodyBones.Hips),
                };
            }

            Texture2D ShootFloor(FighterView view, float behind)
            {
                _cam.fieldOfView = 27f;
                _cam.transform.SetPositionAndRotation(new Vector3(view.transform.position.x + behind * Mathf.Sign(view.transform.position.x), 0.98f, -5f), Quaternion.Euler(3f, 0f, 0f));
                _cam.Render();
                var before = RenderTexture.active;
                RenderTexture.active = _rt;
                var shot = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
                shot.Apply();
                RenderTexture.active = before;
                return shot;
            }
        }
    }
}
