using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Stage;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Writes down what is in each picture of a <see cref="StrikeFilm"/>, for placing sound against it: the simulation's events,
    /// both fighters with their hands and feet, every painted effect, the words, the balls and the screen effects.
    ///   log.jsonl      one line per picture; places on the screen go from 0 to 1, from the left and from the bottom
    ///   moves.jsonl    the frame data of every move of both fighters
    /// It only reads. Switched on with CH_LOG=1.
    /// </summary>
    sealed class FilmLog
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static readonly HumanBodyBones[] Limbs = { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Hips, HumanBodyBones.Head };
        static readonly string[] LimbNames = { "lh", "rh", "lf", "rf", "hips", "head" };

        readonly StreamWriter _to, _moves;
        readonly StringBuilder _s = new StringBuilder(4096);
        readonly HashSet<string> _known = new HashSet<string>();
        readonly MatchRunner _runner;

        public FilmLog(string folder, MatchRunner runner)
        {
            _runner = runner;
            _to = new StreamWriter(Path.Combine(folder, "log.jsonl"));
            _moves = new StreamWriter(Path.Combine(folder, "moves.jsonl"));
        }

        public void Close() { _to.Dispose(); _moves.Dispose(); }

        static string N(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        static string Q(string v) => "\"" + (v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ") + "\"";
        static int B(bool v) => v ? 1 : 0;

        /// <summary>One picture, as the camera is about to take it.</summary>
        public void Picture(string scene, int tick, Camera cam)
        {
            ref readonly var g = ref _runner.State;
            var data = _runner.Data;
            Moves(0, data.P1);
            Moves(1, data.P2);
            _s.Clear();
            _s.Append($"{{\"scene\":{Q(scene)},\"tick\":{tick},\"frame\":{g.Frame},\"held\":{B(g.Slow.Held)},\"speed\":{N(FightClock.Speed)},\"slow\":{Q(g.Slow.Active ? g.Slow.Kind.ToString() : "")},\"freeze\":{g.SuperFreeze},");
            _s.Append($"\"phase\":\"{g.Round.Phase}\",\"phaseFrame\":{g.Round.PhaseFrame},\"round\":{g.Round.Round},\"fighters\":[");
            Fighter(0, g.P1, data.P1, cam);
            _s.Append(',');
            Fighter(1, g.P2, data.P2, cam);
            _s.Append("],\"events\":[");
            for (int i = 0; i < _runner.FrameEventCount; i++)
            {
                var e = _runner.FrameEvent(i);
                Vector3 at = cam.WorldToViewportPoint(SimSpace.ToWorld(e.X, e.Y));
                bool placed = e.X != 0 || e.Y != 0;
                _s.Append($"{(i > 0 ? "," : "")}{{\"type\":\"{e.Type}\",\"player\":{e.Player},\"frame\":{e.Frame},\"value\":{e.Value},\"x\":{(placed ? N(at.x) : "null")}}}");
            }
            _s.Append("],\"effects\":[");
            Effects(cam);
            _s.Append("],\"words\":[");
            Words();
            _s.Append("],\"balls\":[");
            Balls(g, cam);
            _s.Append("],");
            Screen();
            _s.Append('}');
            _to.WriteLine(_s.ToString());
        }

        void Fighter(int player, in FighterState f, CharacterTable table, Camera cam)
        {
            string id = f.InMove && table.IsMove(f.Action) ? table.Moves[f.MoveIndex].Id : f.ActionId.ToString();
            var body = _runner.Fighter(player);
            Vector3 at = body != null ? cam.WorldToViewportPoint(body.position + Vector3.up) : Vector3.zero;
            _s.Append($"{{\"name\":{Q(table.Name)},\"action\":{Q(id)},\"move\":{B(f.InMove)},\"actionFrame\":{f.ActionFrame},\"hitstop\":{f.Hitstop},\"stun\":{f.Stun},\"facing\":{f.Facing},\"x\":{N(at.x)},");
            _s.Append($"\"health\":{f.Health},\"drive\":{f.Drive},\"super\":{f.Super},\"burnout\":{B(f.Burnout)},\"air\":{B(f.Airborne)},\"hits\":{f.ComboHits}");
            if (body != null && body.TryGetComponent<FighterView>(out var view) && view.Model != null && view.Model.isHuman)
            {
                for (int i = 0; i < Limbs.Length; i++)
                {
                    Vector3 p = view.Model.GetBoneTransform(Limbs[i]).position;
                    _s.Append($",\"{LimbNames[i]}\":[{N(p.x)},{N(p.y)},{N(p.z)}]");
                }
                if (view.StrikingLimb(out _, out var tip)) _s.Append($",\"tip\":[{N(tip.x)},{N(tip.y)},{N(tip.z)}]");
            }
            _s.Append('}');
        }

        /// <summary>Effects are drawn once out of sight at the start of a match, for the graphics card: those are left out.</summary>
        void Effects(Camera cam)
        {
            bool first = true;
            foreach (var fx in Object.FindObjectsByType<VfxEffect>(FindObjectsSortMode.InstanceID))
            {
                Vector3 p = fx.transform.position;
                if (!fx.IsPlaying || p.z > 20f || p.y < -4f) continue;
                Vector3 at = cam.WorldToViewportPoint(p);
                bool left = fx.Mirror ? fx.transform.localScale.x < 0f : fx.transform.right.x < 0f;
                _s.Append($"{(first ? "" : ",")}{{\"key\":{fx.GetInstanceID()},\"id\":{Q(fx.Id)},\"running\":{N(fx.Running)},\"loop\":{B(fx.Loop)},\"left\":{B(left)},\"x\":{N(at.x)},\"y\":{N(at.y)}}}");
                first = false;
            }
        }

        static readonly FieldInfo Started = typeof(PaintWord).GetField("_started", Private);

        void Words()
        {
            var board = Object.FindFirstObjectByType<FightTextBoard>();
            if (board == null) return;
            bool first = true;
            foreach (var w in board.Words)
            {
                if (!w.Visible) continue;
                _s.Append($"{(first ? "" : ",")}{{\"slot\":{Q(w.name)},\"text\":{Q(w.Text)},\"holding\":{B(w.Holding)},\"start\":{N((float)Started.GetValue(w))},\"x\":{N(w.Covers.center.x)},\"y\":{N(w.Covers.center.y)}}}");
                first = false;
            }
        }

        void Balls(in GameState g, Camera cam)
        {
            var set = g.Projectiles;
            bool first = true;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var p = ProjectileSet.At(ref set, i);
                if (!p.Active) continue;
                _s.Append($"{(first ? "" : ",")}{{\"slot\":{i},\"owner\":{p.Owner},\"hitsLeft\":{p.HitsLeft},\"x\":{N(cam.WorldToViewportPoint(SimSpace.ToWorld(p.X, p.Y)).x)}}}");
                first = false;
            }
        }

        static float Clock(ScreenFx fx, string field)
        {
            float v = (float)typeof(ScreenFx).GetField(field, Private).GetValue(fx);
            return float.IsInfinity(v) ? -1f : v;
        }

        void Screen()
        {
            var fx = Object.FindFirstObjectByType<ScreenFx>();
            float ko = -1f, back = -1f, cut = -1f, cutLength = 0f, flash = 0f, ink = -1f, lines = 0f;
            if (fx != null)
            {
                ko = Clock(fx, "_koStart"); back = Clock(fx, "_superStart"); cut = Clock(fx, "_cutStart"); cutLength = Clock(fx, "_cutLength");
                flash = Clock(fx, "_flash"); ink = Clock(fx, "_ink"); lines = Clock(fx, "_lines");
            }
            var street = InkStreet.Current;
            _s.Append($"\"screen\":{{\"now\":{N(FightClock.Now)},\"ko\":{N(ko)},\"flash\":{N(flash)},\"backdrop\":{N(back)},\"lines\":{N(lines)},\"wipe\":{N(cut)},\"wipeLength\":{N(cutLength)},\"ink\":{N(ink)},");
            _s.Append($"\"negative\":{B(street != null && street.IsNegative)},\"burst\":{N(street != null ? street.SinceBurst : -1f)},\"cheer\":{N(street != null ? street.Cheer : 0f)}}}");
        }

        void Moves(int player, CharacterTable table)
        {
            if (!_known.Add(table.Name)) return;
            for (int i = 0; i < table.Moves.Length; i++)
            {
                var m = table.Moves[i];
                _moves.WriteLine($"{{\"fighter\":{Q(table.Name)},\"row\":{i},\"id\":{Q(m.Id)},\"name\":{Q(_runner.MoveName(player, i))},\"kind\":\"{m.Kind}\",\"startup\":{m.Startup},\"active\":{m.Active},\"recovery\":{m.Recovery},\"total\":{m.Total},\"hits\":{m.Hits.Length},\"ball\":{(m.Projectile != null ? m.Projectile.SpawnFrame : 0)},\"ballHits\":{(m.Projectile != null ? m.Projectile.Hits : 0)}}}");
            }
        }
    }
}
