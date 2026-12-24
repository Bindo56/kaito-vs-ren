using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// The paint that a striking fist or foot draws, measured against that fist or foot on the real models, without play mode:
    /// every special and super with a trail, and every grounded normal out of a Drive Rush.
    /// Options as for <see cref="Run"/>: only=regex sides=1|2 fighters=Kaito,Ren.
    /// </summary>
    public static partial class StrikeSweep
    {
        /// <summary>One picture of a strike whose trail is on screen.</summary>
        public struct TrailPicture
        {
            public string Name;
            /// <summary>Drawing: the limb has not let go of the trail yet.</summary>
            public bool Kick, Drawing;
            /// <summary>The frame of the move, and that of the effect, whose contact is at the effect's own contact frame.</summary>
            public int Frame, EffectFrame;
            public Vector3 Hips, Joint, Middle, Tip;
            /// <summary>Metres of trail behind the limb, and the points it is laid along.</summary>
            public float Length, Step;
            public Vector4[] Path;
        }

        /// <summary>For batch mode: the options come from CH_SWEEP; writes CH_OUT/trails.csv.</summary>
        public static void RunTrailsBatch()
        {
            string options = System.Environment.GetEnvironmentVariable("CH_SWEEP") ?? "";
            string dir = System.Environment.GetEnvironmentVariable("CH_OUT") ?? "Temp/TrailSweep";
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("name,frame,effect,hipsX,hipsY,hipsZ,jointX,jointY,jointZ,tipX,tipY,tipZ,length,step,path\n");
            string N(float f) => f.ToString("0.000", CultureInfo.InvariantCulture);
            string V(Vector3 v) => $"{N(v.x)},{N(v.y)},{N(v.z)}";
            foreach (var p in Trails(options))
                csv.AppendLine($"{p.Name},{p.Frame},{p.EffectFrame},{V(p.Hips)},{V(p.Joint)},{V(p.Tip)},{N(p.Length)},{N(p.Step)},{string.Join(" ", p.Path.Select(q => $"{N(q.x)}:{N(q.y)}:{N(q.z)}"))}");
            File.WriteAllText(Path.Combine(dir, "trails.csv"), csv.ToString());
            Debug.Log($"trails: {dir}");
        }

        public static List<TrailPicture> Trails(string options)
        {
            string Get(string key, string fallback) => Regex.Match(options, $@"(?:^|\s){key}=(\S+)") is { Success: true } m ? m.Groups[1].Value : fallback;
            var only = new Regex(Get("only", "."));
            int sides = int.Parse(Get("sides", "1"));
            var pictures = new List<TrailPicture>();
            _crouches = false;
            using var stage = new Stage(false);
            // after the scene change, which unloads what nothing refers to
            var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));
            foreach (string fighter in Get("fighters", "Kaito,Ren").Split(','))
                foreach (string move in stage.MoveIds().Where(id => only.IsMatch(id)))
                {
                    string id = EventPlayer.TrailOf(fighter == "Kaito", move);
                    _rushes = id == null;
                    if (_rushes && !Regex.IsMatch(move, "^[25][LMH][PK]$")) continue;
                    for (int side = 0; side < sides; side++)
                        stage.PlayTrail(fighter, move, library.Get(id ?? VfxIds.DriveRushFist), side == 1, pictures);
                }
            _rushes = false;
            return pictures;
        }

        sealed partial class Stage
        {
            public void PlayTrail(string fighter, string move, VfxEffect effect, bool fromRight, List<TrailPicture> pictures)
            {
                if (DataFor(fighter).P1.IndexOf(move) < 0) return;
                var m = Move(fighter, move);
                var s = new Scenario { Attacker = fighter, Move = move, Range = _rushes ? "rush" : "normal", Guard = Guarding.None, FromRight = fromRight };
                s.DistanceCm = (Nearest(move) + Furthest(fighter, move, Guarding.None) * 2) / 3;
                var fx = Object.Instantiate(effect);
                try
                {
                    fx.TryGetComponent<VfxTrail>(out var trail);
                    Reset(s);
                    for (int i = 0; i < 6; i++) { Tick(s, false); Draw(s); }
                    StartMove(s);
                    if (trail != null) trail.Begin(_s.P1.Facing, 1f, move.EndsWith("K"));
                    var view = _views[fighter];
                    var victim = _views[fighter == "Ren" ? "Kaito" : "Ren"];
                    bool touched = false;
                    for (int tick = 0; tick < 150; tick++)
                    {
                        Tick(s, false);
                        if (_s.SuperFreeze > 0) continue;
                        if (!_s.P1.InMove) break;
                        Draw(s);
                        if (!view.StrikingLimb(out var joint, out var middle, out var tip)) continue;
                        int contact = _rushes ? EventPlayer.SmearContactFrame : EventPlayer.TrailContactFrame;
                        int frame = Mathf.Max(0, _s.P1.ActionFrame - m.Startup + contact);
                        if (trail != null)
                        {
                            trail.Follow(joint, middle, tip, frame, victim.transform.position.x, 1f / Simulation.TicksPerSecond);
                            if (!touched && Touched(s)) { touched = true; trail.Contact(); }
                        }
                        pictures.Add(new TrailPicture
                        {
                            Name = $"{s.Attacker}_{s.Move}_{(fromRight ? "right" : "left")}", Kick = move.EndsWith("K") || move == "SA1", Frame = _s.P1.ActionFrame, EffectFrame = frame,
                            Hips = view.Model.GetBoneTransform(HumanBodyBones.Hips).position, Joint = joint, Middle = middle, Tip = tip,
                            Drawing = trail != null && trail.Drawing, Length = trail != null ? trail.Length : 0f, Step = trail != null ? trail.step : 0f,
                            Path = trail != null ? (Vector4[])trail.Path.Clone() : new Vector4[0],
                        });
                    }
                }
                finally { Object.DestroyImmediate(fx.gameObject); }
            }
        }
    }
}
