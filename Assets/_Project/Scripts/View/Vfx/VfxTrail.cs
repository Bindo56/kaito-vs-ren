using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Lays paint along the way a striking fist or foot has really taken. The meshes are modelled along a straight line, their
    /// head at x = 0 and the rest behind it; the shader (VfxFire with _ALONG_PATH) bends them onto the points worked out here.
    /// The trail keeps out of the way by itself: it goes behind the fighter who strikes a little way from the limb, behind the
    /// opponent wherever it would cover them, and it leaves a gap at the limb while a hit has just landed.
    /// A kick is drawn once the leg is up, and no part of its trail hangs below the leg, although the foot comes from the floor.
    /// </summary>
    public sealed class VfxTrail : MonoBehaviour
    {
        /// <summary>Points handed to the shader, as many as _Path has there.</summary>
        public const int Points = 32;
        const int Remembered = 96;
        const float Fps = 60f;
        /// <summary>Metres the foot of a raised leg may be below the hip, and the seconds in which its trail runs out to its full length.</summary>
        const float LegDrop = 0.08f, GrowSeconds = 4f / Fps;
        /// <summary>Metres a fist or foot goes ahead in one picture when it strikes.</summary>
        const float Struck = 0.08f;
        /// <summary>A foot this far below the hip belongs to a low kick, whose paint stays on the foot's own way.</summary>
        const float LowKick = 0.35f;
        /// <summary>Metres a straight kick's trail may lie above the leg, and the shortest way worth painting.</summary>
        const float AboveLeg = 0.08f, Shortest = 0.15f;
        /// <summary>Metres a ring and a line stay behind the lane where they pass behind the body.</summary>
        const float BehindBody = 0.3f;
        /// <summary>The near side of a ring passes in front from this many metres beyond the hip, away from the foot: all the way round it would hide the kicker's waist.</summary>
        const float Side = 0.2f;
        /// <summary>Metres the line of a straight kick rises over the thigh, which would hide it else.</summary>
        const float OverLeg = 0.2f;

        [Tooltip("The parts laid along the way of the limb.")] public VfxPaintPart[] onPath = Array.Empty<VfxPaintPart>();
        [Tooltip("The parts laid along the limb itself, from the wrist or ankle back.")] public VfxPaintPart[] onLimb = Array.Empty<VfxPaintPart>();
        [Tooltip("Goes along with the limb: what flies off it, and its light.")] public Transform head;
        [Tooltip("Pieces the limb sheds while it draws.")] public ParticleSystem[] shed = Array.Empty<ParticleSystem>();
        [Tooltip("Metres between two points of the way.")] public float step = 0.075f;
        [Tooltip("Metres of mesh behind the head of the trail.")] public float reach = 2.2f;
        [Tooltip("Breadth of the paint, times that of the button.")] public float broad = 1f;
        [Tooltip("The mesh stays upright, as for a kick that goes round. Off, it turns with the way, as for a rising punch.")] public bool upright;
        [Tooltip("Metres the trail stands behind the striking fighter, from this far along it on.")] public float behind = 0.42f, behindFrom = 0.4f;
        [Tooltip("The trail may pass in front of the fighter for this many metres after the limb.")] public float inFront;
        [Tooltip("Metres behind the lane that all of it keeps at least, less than nothing for paint in front of the body, for strikes that go to and fro in front of the chest.")] public float keepBehind;
        [Tooltip("Metres closer to the opponent than fire may come before it goes behind them, for narrow paint.")] public float closer;
        [Tooltip("How much higher the far side of a round trail lies than the near one, per metre of depth, so that it opens up as a ring.")] public float tilt;
        [Tooltip("For a kick with a raised leg: it draws only while the foot is up, and nothing hangs below the foot.")] public bool level;
        [Tooltip("For a kick straight ahead: the trail lies behind the foot along the leg, level behind the hip, also when the foot is drawn back or strikes again.")] public bool straight;
        [Tooltip("For a round kick: degrees of the ring the foot leaves round the hip, instead of its own short way, which the body hides.")] public float ring;
        [Tooltip("For a kick straight ahead: metres of paint from the foot back along the leg and out behind the back, instead of its own short way.")] public float line;
        [Tooltip("How far out the ring runs, times the reach of the foot, and the least metres.")] public float wide = 1.12f, least = 0.95f;
        [Tooltip("Metres in front of the lane that the near side of the ring comes at most.")] public float near = 0.5f;
        [Tooltip("The limb draws only the strike, not its wind-up nor how it is drawn back.")] public bool oneWay;
        [Tooltip("For a rising punch, also one that strikes several times: only the way up is drawn, and each time anew, or the paint would lie in loops.")] public bool upOnly;
        [Tooltip("The mesh is drawn out over the way there is, instead of being cut off where the way begins.")] public bool fitted;
        [Tooltip("Metres the trail runs on before the place where the limb began to draw.")] public float lead;
        [Tooltip("Frame from which the limb draws, on the effect's clock.")] public float from;
        [Tooltip("Frame at which the limb lets go of the trail.")] public float to = 60f;
        [Tooltip("Metres per second the trail rises once it is let go, and how far it wavers.")] public float rise = 0.5f, waver = 0.05f;
        [Tooltip("Frames after the contact in which the paint keeps clear of the limb, and the metres it keeps clear.")] public float clearFrames = 5f, clearRoom = 0.42f;

        readonly Vector3[] _way = new Vector3[Remembered]; // where the limb was, oldest first
        readonly Vector3[] _drawn = new Vector3[Remembered]; // the same as the trail shows it
        Vector3 _hip;
        Transform _view;
        int _count;
        readonly Vector4[] _path = new Vector4[Points], _limb = new Vector4[Points];
        float _let, _clear, _length, _grown, _turned, _scale = 1f, _facing = 1f;
        bool _open, _raised, _kick, _down;
        Vector3 _lowest;
        /// <summary>Metres a fist comes down before that counts, and that it goes up again before a new trail begins.</summary>
        const float Down = 0.03f, UpAgain = 0.06f;
        /// <summary>Metres of trail at the contact, less than nothing without one, and those the fist has gone since: a rising fist drags its wind-up in, which would lie across the way up.</summary>
        float _before = -1f, _since;
        /// <summary>Metres the end of the trail comes in for each that the fist goes on, and those it stays behind the contact.</summary>
        const float DragIn = 2f, BehindContact = 0.2f;
        /// <summary>How straight its way up becomes, and after how many metres.</summary>
        const float Straight = 0.8f, StraightAfter = 0.2f;
        /// <summary>Breadth of a rising trail that has hardly begun, against a full one.</summary>
        const float Slimmest = 0.4f;

        /// <summary>Metres of trail there are to draw on.</summary>
        public float Length => _length;
        public bool Drawing => _open && !_down;
        public Vector4[] Path => _path;

        /// <summary>
        /// Starts with an empty way. <paramref name="scale"/> makes the paint broader, not longer. <paramref name="kick"/>: the
        /// limb is a leg; paint that any limb can draw then keeps to a raised one instead of hanging below it.
        /// </summary>
        public void Begin(float facing, float scale, bool kick = false)
        {
            _kick = kick;
            if (_view == null) _view = FindFirstObjectByType<FightCamera>() is FightCamera fight ? fight.transform : Camera.main != null ? Camera.main.transform : null;
            _count = 0;
            _let = _clear = _length = _grown = _turned = 0f;
            _raised = !level;
            _down = false;
            _before = -1f;
            _facing = facing < 0f ? -1f : 1f;
            _scale = scale * broad;
            _open = true;
            Shed(false);
            Hand();
        }

        void Shed(bool on)
        {
            foreach (var ps in shed)
            {
                var emission = ps.emission;
                if (emission.enabled != on) emission.enabled = on;
            }
        }

        /// <summary>The limb has hit something: the paint makes room for the contact.</summary>
        public void Contact()
        {
            _clear = clearFrames / Fps;
            if (!upOnly) return;
            _before = _length;
            _since = 0f;
        }

        /// <summary>
        /// One picture. <paramref name="frame"/> is the effect's own frame; <paramref name="opponent"/> the metres along the lane
        /// of the other fighter. <paramref name="seconds"/> stand still while a hit stops the strike; <paramref name="real"/>
        /// ones go on, so that the paint closes up behind the limb once the contact has been seen.
        /// </summary>
        public void Follow(Vector3 joint, Vector3 middle, Vector3 tip, float frame, float opponent, float seconds, float real = -1f)
        {
            if (real < 0f) real = seconds;
            _clear = Mathf.Max(0f, _clear - real);
            _open &= frame < to;
            bool drawing = _open && frame >= from;
            if (drawing && level)
            {
                bool up = tip.y > joint.y - LegDrop;
                if (_raised && !up) _open = drawing = false; // the leg comes down
                else _hip = joint;
                _raised |= up;
            }
            else if (drawing) _hip = joint;
            if (drawing) Remember(tip);
            drawing &= _raised;
            if (_raised) _grown += real * reach / GrowSeconds;
            Shed(drawing && _clear <= 0f);
            if (!_open) _let += seconds;
            Lay(opponent);
            LayLimb(joint, middle, tip);
            if (head != null) head.position = new Vector3(tip.x, tip.y, Mathf.Max(0.1f, _path[2].z));
            Hand();
        }

        /// <summary>Lays the trail straight up from a point, or level for a raised leg, for a picture nobody sees.</summary>
        public void Warm(Vector3 at)
        {
            Begin(1f, 1f);
            for (int i = 0; i < 30; i++) Remember(at + (level ? Vector3.right : Vector3.up) * (i * 0.08f));
            _raised = true;
            _grown = reach;
            Follow(at, at + Vector3.up * 0.3f, at + Vector3.up * 0.6f, to - 1f, at.x + 9f, 0f);
            // a trail that passes in front of the fighter keeps near the lane, where this one and its embers would be seen
            for (int i = 0; i < Points; i++) _path[i].z = _path[i].w = _limb[i].z = _limb[i].w = at.z;
            if (head != null) head.position = at + Vector3.up * 0.6f;
            Hand();
        }

        void Remember(Vector3 at)
        {
            if (_count > 0 && (at - _way[_count - 1]).sqrMagnitude < 0.0004f) return;
            if (oneWay && _count > 1 && Vector3.Dot(at - _way[_count - 1], _way[_count - 1] - _way[_count - 2]) < 0f)
            {
                if ((at.x - _way[_count - 1].x) * _facing < Struck) return; // drawn back, or held at the opponent
                _way[0] = _way[_count - 1]; // that was the wind-up: the strike begins here
                _count = 1;
            }
            if (upOnly && _count > 0)
            {
                if (!_down && at.y < _way[_count - 1].y - Down) { _down = true; _lowest = at; }
                if (_down)
                {
                    if (at.y < _lowest.y) _lowest = at;
                    if (at.y < _lowest.y + UpAgain) return; // what it has drawn stays where it is
                    _down = false;
                    _way[0] = _lowest;
                    _count = 1;
                    _before = -1f;
                }
                else if (at.y < _way[_count - 1].y) return;
            }
            if (_count == Remembered)
            {
                Array.Copy(_way, 1, _way, 0, Remembered - 1);
                _count--;
            }
            if (_count > 0) _turned += Mathf.DeltaAngle(Round(_way[_count - 1]), Round(at));
            if (_count > 0) _since += Vector3.Distance(at, _way[_count - 1]);
            _way[_count++] = at;
        }

        /// <summary>Degrees round the hip at which the foot is, seen from above.</summary>
        float Round(Vector3 at) => Mathf.Atan2(at.z - _hip.z, at.x - _hip.x) * Mathf.Rad2Deg;

        /// <summary>
        /// Where along the lane the camera sees a point that lies off it. Near a wall the camera stands to one side, and the
        /// near half of a ring slides over the body that it clears in the middle of the stage.
        /// </summary>
        float Seen(Vector3 at)
        {
            if (_view == null) return at.x;
            Vector3 eye = _view.position;
            return eye.x + (at.x - eye.x) * -eye.z / Mathf.Max(0.5f, at.z - eye.z);
        }

        /// <summary>
        /// The ring of a round kick or the line of a straight one, worked out from the foot and the hip: long and wide enough
        /// to show on both sides of the body, and never lower than the foot.
        /// </summary>
        void LaySweep(float opponent)
        {
            Vector3 foot = _way[_count - 1];
            float out0 = new Vector2(foot.x - _hip.x, foot.z - _hip.z).magnitude, wide0 = Mathf.Max(out0, least) * wide;
            float from = Round(foot), back = _turned > 0f ? -ring : ring;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                Vector3 at;
                float z;
                if (ring > 0f)
                {
                    float angle = (from + back * t) * Mathf.Deg2Rad, r = Mathf.Lerp(out0, wide0, Mathf.SmoothStep(0f, 1f, t / 0.2f));
                    at = new Vector3(_hip.x + Mathf.Cos(angle) * r, foot.y, _hip.z + Mathf.Sin(angle) * r);
                    at.y += tilt * Mathf.Max(0f, at.z) * Mathf.SmoothStep(0f, 1f, t / 0.25f);
                    z = at.z > 0f ? Mathf.Max(at.z, BehindBody) : (Seen(_hip) - Seen(at)) * Mathf.Sign(foot.x - _hip.x) > Side ? Mathf.Max(at.z, -near) : BehindBody;
                }
                else
                {
                    float leg = Mathf.Max(0.3f, Mathf.Abs(foot.x - _hip.x)), s = line * t, onLeg = Mathf.Clamp01(s / leg);
                    at = new Vector3(foot.x - _facing * s, Mathf.Lerp(foot.y, _hip.y, onLeg), Mathf.Lerp(foot.z, 0f, onLeg));
                    at.y = Mathf.Max(at.y, Mathf.Min(foot.y, _hip.y)) + OverLeg * Mathf.Sin(Mathf.PI * Mathf.Min(1f, s / (1.6f * leg)));
                    z = Mathf.Lerp(at.z + 0.04f, BehindBody, Mathf.SmoothStep(0f, 1f, s / 0.45f));
                }
                if (_let > 0f)
                {
                    at.y += rise * _let * (0.6f + t);
                    at.x += Mathf.Sin(t * 9f + _let * 4f) * waver * Mathf.Min(1f, _let * 6f);
                }
                // never over the opponent; the near side of a ring too
                float hide = EventPlayer.BehindDepth(Mathf.Abs(opponent - at.x) + closer);
                if (hide > 0f) z = Mathf.Max(z, hide);
                _path[i] = new Vector4(at.x, at.y, z, at.z);
            }
            _length = Mathf.Min(reach, _grown);
        }

        /// <summary>Even steps back along the way of the limb, on a smooth curve through the pictures it was seen in.</summary>
        void Lay(float opponent)
        {
            const int Fine = 8;
            _length = 0f;
            if (_count == 0 || !_raised) return;
            if (ring > 0f || line > 0f) { LaySweep(opponent); return; }
            for (int i = 0; i < _count; i++) _drawn[i] = level ? AtLeg(_way[i]) : _kick ? Vector3.Lerp(_way[i], AtLeg(_way[i]), Mathf.InverseLerp(_hip.y - LowKick, _hip.y - LegDrop, _way[_count - 1].y)) : _way[i];
            Vector3 at = _drawn[_count - 1];
            Put(0, at, 0f, opponent);
            int put = 1;
            for (int i = _count - 1; i > 0 && put < Points; i--)
            {
                Vector3 a = _drawn[Mathf.Min(_count - 1, i + 1)], b = _drawn[i], c = _drawn[i - 1], d = _drawn[Mathf.Max(0, i - 2)];
                for (int k = 1; k <= Fine && put < Points; k++)
                {
                    float t = k / (float)Fine;
                    Vector3 next = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                    float far = Vector3.Distance(at, next);
                    while (far >= step && put < Points)
                    {
                        at = Vector3.MoveTowards(at, next, step);
                        far -= step;
                        Put(put, at, put * step, opponent);
                        put++;
                    }
                }
            }
            _length = put > 2 ? Mathf.Min((put - 1) * step + lead, reach) : 0f;
            if (level) _length = Mathf.Min(_length, _grown);
            if (_before >= 0f) _length = Mathf.Min(_length, Mathf.Max(_since + BehindContact, _before - DragIn * _since));
            // past its beginning the way runs straight on
            Vector3 on = put > 1 ? (Vector3)(_path[put - 1] - _path[put - 2]) : Vector3.down * step;
            for (; put < Points; put++)
            {
                Vector4 last = _path[put - 1];
                _path[put] = new Vector4(last.x + on.x, last.y + on.y, last.z, last.w);
            }
            Straighten();
            Smooth();
        }

        /// <summary>After the contact the fist goes up, but also back a little: the corner that makes would open the strands into a loop.</summary>
        void Straighten()
        {
            if (_before < 0f || _length < Shortest) return;
            int end = Mathf.Clamp(Mathf.RoundToInt(_length / step), 1, Points - 1);
            float much = Straight * Mathf.SmoothStep(0f, 1f, _since / StraightAfter);
            Vector4 head = _path[0], tail = _path[end];
            for (int i = 1; i < Points; i++)
            {
                float t = i / (float)end;
                _path[i].x = Mathf.Lerp(_path[i].x, head.x + (tail.x - head.x) * t, much);
                _path[i].y = Mathf.Lerp(_path[i].y, head.y + (tail.y - head.y) * t, much);
            }
        }

        /// <summary>Lifts a point of the foot's way to the height of the foot for a round kick, and to the leg for a straight one.</summary>
        Vector3 AtLeg(Vector3 at)
        {
            Vector3 foot = _way[_count - 1];
            if (level && !straight) return new Vector3(at.x, Mathf.Max(at.y, foot.y), at.z);
            if ((at.x - foot.x) * _facing > 0f) at.x = foot.x;
            float leg = Mathf.Max(0.3f, new Vector2(foot.x - _hip.x, foot.z - _hip.z).magnitude);
            float line = Mathf.Lerp(foot.y, _hip.y, new Vector2(foot.x - at.x, foot.z - at.z).magnitude / leg);
            at.y = Mathf.Clamp(at.y, line, line + AboveLeg);
            return at;
        }

        void Put(int i, Vector3 at, float along, float opponent)
        {
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inFront + behindFrom * 0.25f, inFront + behindFrom, along)) * behind;
            float z = along < inFront ? Mathf.Clamp(at.z, -0.35f, behind) : Mathf.Max(at.z * (upright ? 1f : 0.3f), back);
            z = Mathf.Max(z + 0.04f, keepBehind, EventPlayer.BehindDepth(Mathf.Abs(opponent - at.x) + closer)); // never over the opponent
            at.y += tilt * (level ? Mathf.Max(0f, at.z) : at.z) * Mathf.SmoothStep(0f, 1f, along / 0.6f);
            if (_let > 0f)
            {
                at.y += rise * _let * (0.6f + 0.4f * along);
                at.x += Mathf.Sin(along * 5.2f + _let * 4f) * waver * Mathf.Min(1f, _let * 6f);
            }
            _path[i] = new Vector4(at.x, at.y, z, at.z); // the shader shows it where the limb was, however deep it stands
        }

        /// <summary>Rounds off what is left of the corners between two pictures.</summary>
        void Smooth()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Vector4 before = _path[0];
                for (int i = 1; i < Points - 1; i++)
                {
                    Vector4 here = _path[i];
                    _path[i] = (before + here * 2f + _path[i + 1]) * 0.25f;
                    before = here;
                }
            }
        }

        void LayLimb(Vector3 joint, Vector3 middle, Vector3 tip)
        {
            float near = Vector3.Distance(tip, middle), far = Vector3.Distance(middle, joint);
            for (int i = 0; i < Points; i++)
            {
                float s = i * step;
                Vector3 at = s < near ? Vector3.Lerp(tip, middle, s / near) : s < near + far ? Vector3.Lerp(middle, joint, (s - near) / far) : joint + (joint - middle) / Mathf.Max(0.01f, far) * (s - near - far);
                _limb[i] = new Vector4(at.x, at.y, Mathf.Max(at.z + 0.02f, keepBehind), at.z);
            }
        }

        void Hand()
        {
            float shown = _length / Mathf.Max(0.1f, reach);
            // the end of the trail burns up first, once the limb has let go
            float gap = _clear > 0f ? clearRoom / reach : 0f;
            float apart = ring > 0f || line > 0f ? reach / (Points - 1) : step; // the whole mesh is laid along a ring or a line
            float across = _scale;
            if (fitted)
            {
                if (upOnly) across *= Mathf.Clamp(shown, Slimmest, 1f); // the strands of a short trail lie closer, or gaps open between them
                apart *= Mathf.Max(0.1f, 1f / Mathf.Max(0.01f, shown));
                shown = _length >= Shortest ? 1f : 0f;
            }
            foreach (var p in onPath) if (p != null) p.Along(_path, new Vector4(apart, across, _facing, upright ? 1f : 0f), Mathf.Clamp01(shown), gap);
            foreach (var p in onLimb) if (p != null) p.Along(_limb, new Vector4(step, 1f, _facing, 0f), 1f, _clear > 0f ? 0.3f : 0f);
        }
    }
}
