using System;
using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>When a shot is shown.</summary>
    public enum ShotMoment : byte { None, WindUp, Contact, Last, RoundEnd }

    /// <summary>
    /// One camera shot of a hit. Its angles are for an attacker on the left and turn over with them, so that whoever stands
    /// left stays left. A positive yaw goes round to where the attacker's face is seen, a negative one looks over their
    /// back; a negative pitch looks up from below. The fist or foot on the body is the middle of the picture.
    /// </summary>
    public readonly struct HitShot
    {
        /// <summary>Whose move, and how its id begins; null and "" fit all.</summary>
        public readonly string Fighter, Move;
        public readonly ShotMoment Moment;
        public readonly float Yaw, Pitch, Distance, Lens, Roll;
        /// <summary>How far yaw, pitch and distance have moved by the end of the shot.</summary>
        public readonly float YawMove, PitchMove, DistanceMove;
        /// <summary>Metres that the middle is above the contact.</summary>
        public readonly float Up;
        /// <summary>Ticks of the way in, 0 for a cut, and of the way back to the fight view.</summary>
        public readonly int In, Out;

        public HitShot(string fighter, string move, ShotMoment moment, float yaw, float pitch, float distance, float lens, float roll,
            float yawMove, float pitchMove, float distanceMove, int @in, int @out, float up = 0f)
        {
            Fighter = fighter; Move = move; Moment = moment; Yaw = yaw; Pitch = pitch; Distance = distance; Lens = lens; Roll = roll;
            YawMove = yawMove; PitchMove = pitchMove; DistanceMove = distanceMove; In = @in; Out = @out; Up = up;
        }
    }

    /// <summary>The list of shots, and which of them a state of the fight asks for.</summary>
    public static class HitShots
    {
        // The first line that fits is taken.
        public static readonly HitShot[] Table =
        {
            //          fighter  move     moment               yaw   pitch  dist   lens  roll   moves by: yaw, pitch, dist   in  out  up
            new HitShot("Kaito", "SA3",   ShotMoment.WindUp,    10f,  -10f,  2.60f,  34f,   4f,   -4f,  3f, -0.40f,           0,  10, 0.06f),
            new HitShot("Kaito", "SA3",   ShotMoment.Contact,  -32f,   -5f,  2.90f,  36f,  -5f,    8f,  0f, -0.25f,           0,  12),
            new HitShot("Kaito", "SA3",   ShotMoment.Last,      27f,  -15f,  3.10f,  41f,   7f,   -9f,  5f,  0.60f,           0,  16),
            new HitShot("Kaito", "CA", ShotMoment.WindUp, 11f, -11f, 3.0f, 32f, 5f, -7f, 6f, -0.15f, 0, 10, 0.1f),
            new HitShot("Kaito", "CA", ShotMoment.Contact, -34f, -4f, 2.6f, 36f, -7f, 10f, 0f, -0.25f, 0, 12),
            new HitShot("Kaito", "CA", ShotMoment.Last, 25f, -18f, 2.9f, 42f, 9f, -12f, 8f, 0.8f, 0, 18),
            new HitShot("Kaito", "SA1", ShotMoment.WindUp, 16f, -6f, 2.5f, 34f, 3f, -8f, 2f, -0.4f, 0, 8, 0.02f),
            new HitShot("Kaito", "SA1", ShotMoment.Contact, -22f, 4f, 5.2f, 36f, -4f, 6f, 0f, -0.3f, 0, 14),
            new HitShot("Kaito", "SA1", ShotMoment.Last, 24f, -10f, 3.6f, 40f, 6f, -8f, 3f, 0.4f, 0, 16),
            new HitShot("Ren", "SA1", ShotMoment.WindUp, -12f, -5f, 2.6f, 34f, -4f, 2f, 3f, -0.1f, 0, 10, 0.05f),
            new HitShot("Ren", "SA1", ShotMoment.Contact, 26f, -6f, 3.0f, 37f, 5f, -8f, 0f, -0.2f, 0, 12),
            new HitShot("Ren", "SA1", ShotMoment.Last, -27f, -14f, 3.2f, 42f, -7f, 9f, 4f, 0.5f, 0, 16),
            new HitShot("Ren", "SA3", ShotMoment.WindUp, 18f, -10f, 2.8f, 34f, -4f, -4f, 4f, -0.1f, 0, 10, 0.08f),
            new HitShot("Ren", "SA3", ShotMoment.Contact, -30f, -3f, 2.9f, 36f, 6f, 8f, -2f, -0.25f, 0, 12),
            new HitShot("Ren", "SA3", ShotMoment.Last, 26f, -16f, 3.1f, 42f, 6f, -9f, 5f, 0.6f, 0, 16),
            new HitShot("Ren", "CA", ShotMoment.WindUp, -16f, -11f, 2.6f, 34f, -5f, 1f, 6f, -0.1f, 0, 10, 0.1f),
            new HitShot("Ren", "CA", ShotMoment.Contact, 30f, -5f, 2.6f, 36f, 7f, -10f, 0f, -0.2f, 0, 12),
            new HitShot("Ren", "CA", ShotMoment.Last, -25f, -18f, 2.9f, 42f, -9f, 12f, 8f, 0.8f, 0, 18),
            new HitShot(null,    "623",   ShotMoment.Contact,   24f,  -11f,  3.70f,  38f,   5f,   -6f, -4f, -0.25f,           7,  12),
            new HitShot(null, "214", ShotMoment.Contact, 28f, 9f, 3.9f, 38f, -5f, -10f, -3f, -0.2f, 7, 12),
            new HitShot("Kaito", "236LK", ShotMoment.Contact, -22f, -5f, 3.7f, 36f, -4f, 6f, 0f, -0.3f, 7, 12),
            new HitShot("Kaito", "236MK", ShotMoment.Contact, -22f, -5f, 3.7f, 36f, -4f, 6f, 0f, -0.3f, 7, 12),
            new HitShot("Kaito", "236HK", ShotMoment.Contact, -22f, -5f, 3.7f, 36f, -4f, 6f, 0f, -0.3f, 7, 12),
            new HitShot("Kaito", "236KK", ShotMoment.Contact, -22f, -5f, 3.7f, 36f, -4f, 6f, 0f, -0.3f, 7, 12),
            new HitShot("Ren", "236LK", ShotMoment.Contact, 22f, 13f, 3.8f, 37f, 6f, -4f, -5f, -0.2f, 7, 12),
            new HitShot("Ren", "236MK", ShotMoment.Contact, 22f, 13f, 3.8f, 37f, 6f, -4f, -5f, -0.2f, 7, 12),
            new HitShot("Ren", "236HK", ShotMoment.Contact, 22f, 13f, 3.8f, 37f, 6f, -4f, -5f, -0.2f, 7, 12),
            new HitShot("Ren", "236KK", ShotMoment.Contact, 22f, 13f, 3.8f, 37f, 6f, -4f, -5f, -0.2f, 7, 12),
            new HitShot(null, "236", ShotMoment.Contact, -18f, 3f, 5.2f, 38f, -3f, 5f, 0f, -0.2f, 6, 9),
            new HitShot(null, "DI", ShotMoment.Contact, 26f, -6f, 3.5f, 40f, 6f, -8f, 0f, -0.2f, 7, 14),
            new HitShot(null, "", ShotMoment.RoundEnd, -24f, -7f, 3.3f, 38f, -5f, 10f, 2f, 0.2f, 8, 18),
        };

        public static int Find(string fighter, string move, ShotMoment moment)
        {
            for (int i = 0; i < Table.Length; i++)
                if (Table[i].Moment == moment && (Table[i].Fighter == null || Table[i].Fighter == fighter) && move.StartsWith(Table[i].Move, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>What the fight asks the camera for: a line of the table, whose move it is, and how far in it is (0 the fight view, 1 the shot).</summary>
        public struct Request
        {
            public int Shot, Player;
            public float Weight;
        }

        /// <summary>
        /// Worked out from the state alone, so a rollback that takes a hit back takes its shot back as well. Null for the fight view.
        /// </summary>
        public static Request? For(in GameState s, SimData data)
        {
            if (s.Slow.Active)
            {
                int player = s.Slow.Player;
                var table = data.Character(player);
                string id = s.Slow.Move >= 0 && s.Slow.Move < table.Moves.Length ? table.Moves[s.Slow.Move].Id : "";
                var kind = s.Slow.Kind;
                if (kind == SlowKind.Heavy) return null; // a heavy stays in the fight view
                if (kind == SlowKind.SpecialFar) return null; // whoever threw it can act again and must stay in the picture
                int shot = -1;
                if (kind == SlowKind.RoundEnd)
                {
                    shot = Find(table.Name, id, ShotMoment.Last); // a super that ends the round keeps its own
                    if (shot < 0) shot = Find(table.Name, id, ShotMoment.RoundEnd);
                }
                else shot = Find(table.Name, id, kind == SlowKind.SuperLast || kind == SlowKind.CriticalLast ? ShotMoment.Last : ShotMoment.Contact);
                if (shot < 0) return null;
                var look = Table[shot];
                float into = look.In <= 0 ? 1f : Smooth((s.Slow.Since + 1f) / look.In);
                // the first hit of a super is followed by more of them
                float back = kind == SlowKind.SuperFirst ? 1f : Smooth(s.Slow.Left / (float)Mathf.Max(1, look.Out));
                if (kind != SlowKind.RoundEnd)
                {
                    // a ball may land when its thrower is about to act again: the fight view is back by then
                    var by = player == 0 ? s.P1 : s.P2;
                    if (by.ActionId.IsNeutral()) return null;
                    if (table.IsMove(by.Action)) back = Mathf.Min(back, Smooth((table.MoveFor(by.Action).Total - by.ActionFrame) / (0.5f * Mathf.Max(1, look.Out))));
                }
                return new Request { Shot = shot, Player = player, Weight = Mathf.Min(into, back) };
            }
            for (int player = 0; player < 2; player++)
            {
                var f = player == 0 ? s.P1 : s.P2;
                var table = data.Character(player);
                if (!table.IsMove(f.Action)) continue;
                var move = table.MoveFor(f.Action);
                if (move.Kind != MoveKind.Super) continue;
                int strikes = move.Startup + move.Active - 1;
                bool hit = (f.Move & MoveFlags.Hit) != 0;
                ShotMoment moment = f.ActionFrame <= move.Startup && f.Move == MoveFlags.None ? ShotMoment.WindUp : hit && f.ActionFrame <= strikes ? ShotMoment.Contact : ShotMoment.None;
                if (moment == ShotMoment.None) continue;
                int shot = Find(table.Name, move.Id, moment);
                if (shot >= 0) return new Request { Shot = shot, Player = player, Weight = 1f };
            }
            return null;
        }

        public static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }

    /// <summary>
    /// Points the fight camera at the hits that have a shot of their own. It keeps nothing that the fight depends on: when the
    /// state no longer asks for a shot, the camera goes back to both fighters from wherever it is.
    /// </summary>
    public sealed class HitShotCamera
    {
        /// <summary>Seconds in which a shot makes the move it has in the table.</summary>
        const float MoveSeconds = 1.1f;
        /// <summary>Lowest the camera goes, and how close to a wall it still looks out over it, in metres.</summary>
        public const float LowestEye = 0.18f, WallRoom = 5.5f;
        /// <summary>How much of a flying victim's way the middle of the picture goes along with.</summary>
        const float Along = 0.75f;

        int _shot = -1, _player;
        float _time, _weight, _side;
        Vector3 _contact, _victimAt;
        ShotFit _fit;
        readonly System.Collections.Generic.List<Vector3> _opponent = new System.Collections.Generic.List<Vector3>();
        bool _touched, _ends;
        /// <summary>In the shot that ends a round the fighters are lower in the picture, clear of the K.O. sign, in metres.</summary>
        const float UnderTheSign = 0.42f;
        /// <summary>A sweep that ends the round still shows both bodies.</summary>
        const float LowestEnd = 1.15f;

        /// <summary>Line of the table on screen, or -1.</summary>
        public int Shot => _shot;
        public float Weight => _weight;

        public void Clear(FightCamera cam)
        {
            _shot = -1;
            _weight = 0f;
            if (cam != null) cam.ClearShot();
        }

        /// <summary>Called for every picture, after both fighters are drawn.</summary>
        public void Follow(FightCamera cam, in GameState s, SimData data, FighterView p1, FighterView p2, float seconds)
        {
            var ask = HitShots.For(s, data);
            if (ask is HitShots.Request r)
            {
                FighterView attacker = r.Player == 0 ? p1 : p2, victim = r.Player == 0 ? p2 : p1;
                if (r.Shot != _shot || r.Player != _player)
                {
                    _shot = r.Shot;
                    _player = r.Player;
                    _time = 0f;
                    _touched = false;
                    _ends = s.Slow.Active && s.Slow.Kind == SlowKind.RoundEnd;
                    bool windUp = HitShots.Table[_shot].Moment == ShotMoment.WindUp;
                    _contact = windUp ? Middle(attacker, 0.62f) : Middle(victim);
                    _victimAt = Middle(victim);
                    _side = SideFor(HitShots.Table[_shot], (r.Player == 0 ? s.P1 : s.P2).Facing, _contact.x, cam.Walls);
                    _fit = windUp && victim.HeadAndShoulders(_opponent)
                        ? ShotFit.For(HitShots.Table[_shot], _contact, _side, (r.Player == 0 ? s.P1 : s.P2).Facing, _opponent, cam.Aspect) : default;
                }
                // a wind-up keeps the aim of its first picture: the attacker dips and lunges in it, and the opponent does not slide out
                if (HitShots.Table[_shot].Moment != ShotMoment.WindUp)
                {
                    if (attacker.ContactPoint is Vector3 at) { _contact = at; _victimAt = Middle(victim); _touched = true; }
                    else if (!_touched) { _contact = Middle(victim); _victimAt = _contact; }
                }
                _weight = r.Weight;
            }
            else if (_shot >= 0)
            {
                _weight = Mathf.MoveTowards(_weight, 0f, seconds * Simulation.TicksPerSecond / Mathf.Max(1, HitShots.Table[_shot].Out));
                if (_weight <= 0f) { Clear(cam); return; }
            }
            if (_shot < 0) return;
            _time += seconds;
            FighterView hit = _player == 0 ? p2 : p1;
            Vector3 middle = _contact;
            if (HitShots.Table[_shot].Moment != ShotMoment.WindUp) middle += (Middle(hit) - _victimAt) * Along;
            if (_ends) middle.y = Mathf.Max(middle.y, LowestEnd) + UnderTheSign;
            Place(HitShots.Table[_shot], middle, _side, _time / MoveSeconds, out var eye, out var turn, out float lens, _fit);
            cam.SetShot(eye, turn, lens, ask.HasValue ? _weight : HitShots.Smooth(_weight));
        }

        /// <summary>1 with the attacker on the left, -1 on the right; turned over again where the shot would look out over a wall close by.</summary>
        public static float SideFor(in HitShot shot, int facing, float x, Vector2 walls)
        {
            float looks = shot.Yaw * facing; // positive: towards the left
            bool outside = looks > 0f ? x - walls.x < WallRoom : walls.y - x < WallRoom;
            return outside ? -facing : facing;
        }

        /// <summary>Where the camera stands for a shot, <paramref name="along"/> (0 to 1) of the way through its move.</summary>
        public static void Place(in HitShot shot, Vector3 middle, float side, float along, out Vector3 eye, out Quaternion turn, out float lens, in ShotFit fit = default)
        {
            float k = 1f - (1f - Mathf.Clamp01(along)) * (1f - Mathf.Clamp01(along));
            var angle = Quaternion.Euler(shot.Pitch + shot.PitchMove * k, -(shot.Yaw + shot.YawMove * k) * side, 0f);
            middle.x += fit.Aside;
            middle.y += shot.Up + fit.Rise;
            eye = middle + angle * Vector3.back * (shot.Distance + shot.DistanceMove * k + fit.Back);
            eye.y = Mathf.Max(eye.y, LowestEye);
            turn = Quaternion.LookRotation(middle - eye) * Quaternion.Euler(0f, 0f, shot.Roll * side);
            lens = shot.Lens;
        }

        /// <summary>A point between the hips (0) and the head (1) of a fighter as drawn.</summary>
        static Vector3 Middle(FighterView view, float up = 0.5f)
        {
            var model = view.Model;
            if (model == null || !model.isHuman) return view.transform.position + Vector3.up * 1.2f;
            return Vector3.Lerp(model.GetBoneTransform(HumanBodyBones.Hips).position, model.GetBoneTransform(HumanBodyBones.Head).position, up);
        }
    }
}
