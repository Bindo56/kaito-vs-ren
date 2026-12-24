using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// The throw part of the sweep: both throws and the tech of both fighters, every frame, measured between the drawn meshes.
    /// throws.csv has one line per frame, in centimetres:
    ///   gripL, gripR     distance from each of the thrower's hands to the victim's body or upper arms
    ///   armHead, armBody how deep the thrower's hands and arms are inside the victim's head and trunk
    ///   hisHead, hisBody how deep the victim's hands and arms are inside the thrower's head and trunk
    ///   heads            how deep the head of either is inside the other's head or trunk
    ///   sole, victimSole lowest point of either fighter's feet above the floor
    ///   held             1 while the hands are meant to hold
    ///   feet             how deep the victim's feet are inside the thrower's hips and thighs
    ///   jump, jumpAt     the sharpest change of speed from frame to frame, and the joint that has it
    ///   move, moveAt     the furthest a hand or a foot goes from one picture to the next, and which
    /// </summary>
    public static partial class StrikeSweep
    {
        [MenuItem("Concept Haus/Animation/Sweep Every Throw")]
        public static void RunAllThrows()
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) RunThrows("Temp/ThrowSweep", 2, true);
        }

        /// <summary>Runs the throws from <paramref name="sides"/> sides, at point-blank and at the furthest range; with pictures also three views per third frame.</summary>
        public static string RunThrows(string dir, int sides = 1, bool pictures = false, string fighters = "Kaito,Ren", string moves = AllThrows)
        {
            Directory.CreateDirectory(dir);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var stage = new Stage(pictures);
            var csv = new StringBuilder("scenario,frame,victimFrame,gripL,gripR,armHead,armBody,hisHead,hisBody,heads,sole,victimSole,held,feet,jump,jumpAt,move,moveAt\n");
            foreach (var fighter in fighters.Split(','))
            foreach (var move in moves.Split(','))
            foreach (bool far in new[] { false, true })
            for (int side = 0; side < sides; side++)
                stage.PlayThrow(fighter, move, far, side == 1, csv, pictures && side == 0 ? dir : null);
            File.WriteAllText(Path.Combine(dir, "throws.csv"), csv.ToString());
            return $"throws in {clock.Elapsed.TotalSeconds:0} s, {dir}";
        }

        /// <summary>For batch mode: every throw into CH_OUT, with pictures when CH_PICTURES is 1, or only the CH_MOVES.</summary>
        public static void RunThrowsBatch() => Debug.Log(RunThrows(System.Environment.GetEnvironmentVariable("CH_OUT"), 2,
            System.Environment.GetEnvironmentVariable("CH_PICTURES") == "1", moves: System.Environment.GetEnvironmentVariable("CH_MOVES") ?? AllThrows));

        const string AllThrows = "Throw,BackThrow,Tech,LateTech";

        sealed partial class Stage
        {
            const int ViewW = 400, ViewH = 440;
            /// <summary>Frame of the hold in which a late escape is pressed.</summary>
            const int LateFrame = 7;

            public void PlayThrow(string attacker, string what, bool far, bool fromRight, StringBuilder csv, string pictures)
            {
                bool tech = what.EndsWith("Tech"), late = what == "LateTech";
                var s = new Scenario { Attacker = attacker, Move = tech ? "Throw" : what, FromRight = fromRight };
                s.DistanceCm = far ? Furthest(attacker, s.Move, Guarding.None) : Nearest(s.Move);
                s.Range = far ? "far" : "blank";
                string name = $"{attacker}_{what}_{s.Range}{(fromRight ? "_right" : "")}";
                Reset(s);
                for (int i = 0; i < 6; i++) { Tick(s, false); Draw(s); }
                StartMove(s);
                var a = _views[attacker];
                var v = _views[attacker == "Ren" ? "Kaito" : "Ren"];
                var shots = new List<Texture2D[]>();
                var joints = new[] { a, v }.SelectMany(x => new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                    HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }.Select(b => (name: (x == a ? "own" : "his") + b, at: x.Model.GetBoneTransform(b)))).ToArray();
                Vector3[] last = null, older = null;
                int since = -1;
                for (int tick = 0; tick < 90; tick++)
                {
                    bool presses = tech && _s.P2.ActionId == ActionId.Thrown && (!late || _s.P2.ActionFrame >= LateFrame);
                    _events.Clear();
                    Simulation.Step(ref _s, default, presses ? new InputFrame(InputBits.LP | InputBits.LK) : default, _data, _events);
                    Draw(s);
                    if (since < 0 && _s.P2.ActionId != ActionId.Thrown && _s.P2.ActionId != ActionId.ThrowTech) continue;
                    since++;
                    if (since > (tech ? 22 : 40)) break;

                    bool holding = _s.P2.ActionId == ActionId.Thrown && _s.P1.ActionId == ActionId.ThrowHold;
                    var held = BodyClearance.Shape.Of(v.Model);
                    var own = BodyClearance.Shape.Of(a.Model);
                    float Grip(string side) => holding ? Gap(Points(a.Model, side + "hand", b => b.StartsWith(side) && IsHand(b)),
                        Points(v.Model, "held", b => IsBody(b) || b.EndsWith("UpperArm") || b.EndsWith("Shoulder"))) : float.NaN;
                    var arms = Points(a.Model, "arms", b => IsHand(b) || b.EndsWith("LowerArm"));
                    var his = Points(v.Model, "arms", b => IsHand(b) || b.EndsWith("LowerArm"));
                    var ownHead = Points(a.Model, "face", b => b == "Head");
                    var hisHead = Points(v.Model, "face", b => b == "Head");
                    float heads = Mathf.Max(Deep(hisHead, own.OutOfHead), Deep(hisHead, own.OutOfTrunk), Deep(ownHead, held.OutOfTrunk));
                    float Sole(Animator m) => Points(m, "feet", b => b.EndsWith("Foot") || b.EndsWith("Toes")).Min(p => p.y);
                    float hold = holding ? ThrowPose.HoldShare(_s.P2) : 0f;
                    var now = joints.Select(x => x.at.position).ToArray();
                    float jump = 0f;
                    string jumpAt = "";
                    for (int i = 0; older != null && i < now.Length; i++)
                    {
                        float change = (now[i] - 2f * last[i] + older[i]).magnitude;
                        if (change > jump) { jump = change; jumpAt = joints[i].name; }
                    }
                    float move = 0f;
                    string moveAt = "";
                    for (int i = 0; last != null && i < now.Length; i++)
                    {
                        if (!joints[i].name.EndsWith("Hand") && !joints[i].name.EndsWith("Foot")) continue;
                        float went = (now[i] - last[i]).magnitude;
                        if (went > move) { move = went; moveAt = joints[i].name; }
                    }
                    older = last;
                    last = now;
                    var feet = Points(v.Model, "feet", b => b.EndsWith("Foot") || b.EndsWith("Toes"));
                    csv.AppendLine(string.Join(",", name, since, _s.P2.ActionFrame, Cm(Grip("Left")), Cm(Grip("Right")), Cm(Deep(arms, held.OutOfHead)), Cm(Deep(arms, held.OutOfTrunk)),
                        Cm(Deep(his, own.OutOfHead)), Cm(Deep(his, own.OutOfTrunk)), Cm(heads), Cm(Sole(a.Model)), Cm(Sole(v.Model)),
                        hold.ToString("0.00", CultureInfo.InvariantCulture), Cm(Mathf.Max(Deep(feet, own.OutOfTrunk), Deep(feet, own.OutOfThighs))), Cm(jump), jumpAt, Cm(move), moveAt));
                    if (pictures != null && since % 3 == 0 && since <= 33)
                        shots.Add(new[] { View(0f, 0f), View(38f, 12f), View(-38f, 12f) });
                }
                if (pictures == null) return;
                int cols = shots.Count;
                var sheet = new Texture2D(ViewW * cols, ViewH * 3, TextureFormat.RGB24, false);
                for (int x = 0; x < cols; x++)
                for (int y = 0; y < 3; y++)
                {
                    sheet.SetPixels32(x * ViewW, (2 - y) * ViewH, ViewW, ViewH, shots[x][y].GetPixels32());
                    Object.DestroyImmediate(shots[x][y]);
                }
                File.WriteAllBytes(Path.Combine(pictures, name + ".jpg"), sheet.EncodeToJPG(88));
                Object.DestroyImmediate(sheet);
            }

            /// <summary>The pair from the fight camera's side, turned by <paramref name="yaw"/> around them.</summary>
            Texture2D View(float yaw, float pitch)
            {
                Vector3 middle = new Vector3(_views.Values.Average(x => x.Model.GetBoneTransform(HumanBodyBones.Hips).position.x), 1.1f, 0f);
                var turn = Quaternion.Euler(pitch, yaw, 0f);
                _cam.transform.SetPositionAndRotation(middle - turn * Vector3.forward * 6.2f, turn);
                var rt = new RenderTexture(ViewW, ViewH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                _cam.targetTexture = rt;
                _cam.Render();
                var before = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(ViewW, ViewH, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, ViewW, ViewH), 0, 0);
                tex.Apply();
                RenderTexture.active = before;
                _cam.targetTexture = _rt;
                Object.DestroyImmediate(rt);
                return tex;
            }

            List<Vector3> Points(Animator model, string part, System.Func<string, bool> pick) => Skinned(model, part, pick, face: part == "face").ToList();

            /// <summary>Depth of the points inside a shape, without the deepest one in a hundred.</summary>
            static float Deep(List<Vector3> points, System.Func<Vector3, float, Vector3> wayOut)
            {
                var deep = points.Select(p => wayOut(p, 0f).magnitude).OrderByDescending(d => d).ToList();
                return deep.Count == 0 ? 0f : deep[deep.Count / 100];
            }

            /// <summary>Distance between the nearest points of two meshes, to a few millimetres.</summary>
            static float Gap(List<Vector3> a, List<Vector3> b)
            {
                int stepA = Mathf.Max(1, a.Count / 300), stepB = Mathf.Max(1, b.Count / 3000);
                float closest = 0.64f;
                for (int i = 0; i < a.Count; i += stepA)
                for (int j = 0; j < b.Count; j += stepB) closest = Mathf.Min(closest, (a[i] - b[j]).sqrMagnitude);
                return Mathf.Sqrt(closest);
            }
        }
    }
}
