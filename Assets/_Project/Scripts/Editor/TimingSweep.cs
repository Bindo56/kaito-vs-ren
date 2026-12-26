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
    /// How long each part of every attack can be seen, counted in ticks of a fight drawn with the real models, without play
    /// mode: wind-up, contact, freeze, how long the limb stays out, and the way back to the guard, on a standing opponent.
    /// </summary>
    public static partial class StrikeSweep
    {
        /// <summary>The limb counts as out while it is this much of its reach on contact away from the hips.</summary>
        public const float OutShare = 0.9f;

        public struct Timing
        {
            public string Fighter, Move;
            /// <summary>Ticks before the first contact, frozen on it, with the limb out around it, from contact until free again, and altogether.</summary>
            public int WindUp, Freeze, Out, Back, All;
            /// <summary>Ticks the opponent is in the reaction to it, floor included.</summary>
            public int Victim;
        }

        /// <summary>For batch mode: only=regex from CH_SWEEP; writes CH_OUT/timing.csv.</summary>
        public static void RunTimingBatch()
        {
            string dir = System.Environment.GetEnvironmentVariable("CH_OUT") ?? "Temp/TimingSweep";
            if ((System.Environment.GetEnvironmentVariable("CH_SWEEP") ?? "").Contains("generate")) // writes the moves from code first
            {
                MoveSets.MoveSetGenerator.GenerateKaito(overwrite: true);
                MoveSets.MoveSetGenerator.GenerateRen(overwrite: true);
            }
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("fighter,move,windUp,freeze,limbOut,contactToGuard,all,victim\n");
            foreach (var t in Timings(System.Environment.GetEnvironmentVariable("CH_SWEEP") ?? ""))
                csv.AppendLine($"{t.Fighter},{t.Move},{t.WindUp},{t.Freeze},{t.Out},{t.Back},{t.All},{t.Victim}");
            File.WriteAllText(Path.Combine(dir, "timing.csv"), csv.ToString());
            Debug.Log($"timing: {dir}");
        }

        public static List<Timing> Timings(string options)
        {
            var only = new Regex(Regex.Match(options, @"(?:^|\s)only=(\S+)") is { Success: true } m ? m.Groups[1].Value : ".");
            var all = new List<Timing>();
            _crouches = _rushes = false;
            using var stage = new Stage(false);
            foreach (string fighter in new[] { "Kaito", "Ren" })
                foreach (string move in stage.MoveIds().Where(id => only.IsMatch(id)))
                    if (stage.Time(fighter, move) is { } t) all.Add(t);
            return all;
        }

        sealed partial class Stage
        {
            public Timing? Time(string fighter, string move)
            {
                if (DataFor(fighter).P1.IndexOf(move) < 0) return null;
                var s = new Scenario { Attacker = fighter, Move = move, Range = "normal", Guard = Guarding.None };
                s.DistanceCm = (Nearest(move) + Furthest(fighter, move, Guarding.None) * 2) / 3;
                Reset(s);
                for (int i = 0; i < 6; i++) { Tick(s, false); Draw(s); }
                StartMove(s);
                var view = _views[fighter];
                var reach = new List<float>();
                int contact = -1, freeze = 0, back = -1, victim = 0;
                for (int tick = 0; tick < 420; tick++)
                {
                    Tick(s, false);
                    if (_s.SuperFreeze > 0) continue;
                    Draw(s);
                    bool free = !_s.P1.InMove && !_s.P1.Airborne && _s.P1.ActionId != ActionId.Landing && _s.P1.ActionId != ActionId.ThrowHold;
                    if (back < 0)
                    {
                        if (free) back = reach.Count;
                        else
                        {
                            bool named = view.StrikingLimb(out _, out _, out var tip);
                            reach.Add(named ? Vector3.Distance(tip, view.Model.GetBoneTransform(HumanBodyBones.Hips).position) : 0f);
                            if (contact < 0 && Touched(s)) contact = reach.Count - 1;
                            if (contact >= 0 && _s.P1.Hitstop > 0) freeze++;
                        }
                    }
                    if (_s.P2.ActionId.IsReaction()) victim++;
                    else if (back >= 0) break;
                }
                if (contact < 0) return new Timing { Fighter = fighter, Move = move, WindUp = -1, All = reach.Count };
                float need = reach[contact] * OutShare;
                int from = contact, to = contact;
                while (from > 0 && reach[from - 1] >= need) from--;
                while (to + 1 < reach.Count && reach[to + 1] >= need) to++;
                return new Timing { Fighter = fighter, Move = move, WindUp = contact, Freeze = freeze, Out = to - from + 1, Back = back - contact, All = reach.Count, Victim = victim };
            }
        }
    }
}
