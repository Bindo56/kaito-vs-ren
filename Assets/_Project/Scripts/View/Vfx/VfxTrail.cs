using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Lays paint along the way a striking fist or foot has really taken. The meshes are modelled along a straight line, their
    /// head at x = 0 and the rest behind it; the shader (VfxFire with _ALONG_PATH) bends them onto the points worked out here.
    /// The trail keeps out of the way by itself: it goes behind the fighter who strikes a little way from the limb, behind the
    /// opponent wherever it would cover them, and it leaves a gap at the limb while a hit has just landed.
    /// </summary>
    public sealed class VfxTrail : MonoBehaviour
    {
        /// <summary>Points handed to the shader, as many as _Path has there.</summary>
        public const int Points = 32;
        const int Remembered = 96;
        const float Fps = 60f;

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
        [Tooltip("Metres behind the lane that all of it keeps at least, for strikes that go to and fro in front of the chest.")] public float keepBehind;
        [Tooltip("How much higher the far side of a round trail lies than the near one, per metre of depth, so that it opens up as a ring.")] public float tilt;
        [Tooltip("Metres the trail runs on before the place where the limb began to draw.")] public float lead;
        [Tooltip("Frame from which the limb draws, on the effect's clock.")] public float from;
        [Tooltip("Frame at which the limb lets go of the trail.")] public float to = 60f;
        [Tooltip("Metres per second the trail rises once it is let go, and how far it wavers.")] public float rise = 0.5f, waver = 0.05f;
        [Tooltip("Frames after the contact in which the paint keeps clear of the limb, and the metres it keeps clear.")] public float clearFrames = 5f, clearRoom = 0.42f;

        readonly Vector3[] _way = new Vector3[Remembered]; // where the limb was, oldest first
        int _count;
        readonly Vector4[] _path = new Vector4[Points], _limb = new Vector4[Points];
        float _let, _clear, _length, _shift, _scale = 1f, _facing = 1f;
        bool _open;

        /// <summary>Metres of trail there are to draw on.</summary>
        public float Length => _length;
        public bool Drawing => _open;
        public Vector4[] Path => _path;

        /// <summary>Starts with an empty way. <paramref name="scale"/> makes the paint broader, not longer.</summary>
        public void Begin(float facing, float scale)
        {
            _count = 0;
            _let = _clear = _length = 0f;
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
        public void Contact() => _clear = clearFrames / Fps;

        /// <summary>
        /// One picture. <paramref name="frame"/> is the effect's own frame; <paramref name="opponent"/> the metres along the lane
        /// of the other fighter.
        /// </summary>
        public void Follow(Vector3 joint, Vector3 middle, Vector3 tip, float frame, float opponent, float seconds)
        {
            _clear = Mathf.Max(0f, _clear - seconds);
            _open &= frame < to;
            bool drawing = _open && frame >= from;
            if (drawing) Remember(tip);
            Shed(drawing && _clear <= 0f);
            if (!_open) _let += seconds;
            Lay(opponent);
            LayLimb(joint, middle, tip);
            if (head != null) head.position = new Vector3(tip.x, tip.y, Mathf.Max(0.1f, _path[2].z));
            Hand();
        }

        /// <summary>Lays the trail straight up from a point, for a picture nobody sees.</summary>
        public void Warm(Vector3 at)
        {
            Begin(1f, 1f);
            for (int i = 0; i < 30; i++) Remember(at + Vector3.up * (i * 0.08f));
            Follow(at, at + Vector3.up * 0.3f, at + Vector3.up * 0.6f, to - 1f, at.x + 9f, 0f);
            // a trail that passes in front of the fighter keeps near the lane, where this one and its embers would be seen
            for (int i = 0; i < Points; i++) _path[i].z = _path[i].w = _limb[i].z = _limb[i].w = at.z;
            if (head != null) head.position = at + Vector3.up * 0.6f;
            Hand();
        }

        void Remember(Vector3 at)
        {
            if (_count > 0 && (at - _way[_count - 1]).sqrMagnitude < 0.0004f) return;
            if (_count == Remembered)
            {
                Array.Copy(_way, 1, _way, 0, Remembered - 1);
                _count--;
            }
            _way[_count++] = at;
        }

        /// <summary>Even steps back along the way of the limb, on a smooth curve through the pictures it was seen in.</summary>
        void Lay(float opponent)
        {
            const int Fine = 8;
            _length = 0f;
            if (_count == 0) return;
            Vector3 at = _way[_count - 1];
            Put(0, at, 0f, opponent);
            int put = 1;
            for (int i = _count - 1; i > 0 && put < Points; i--)
            {
                Vector3 a = _way[Mathf.Min(_count - 1, i + 1)], b = _way[i], c = _way[i - 1], d = _way[Mathf.Max(0, i - 2)];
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
            // past its beginning the way runs straight on
            Vector3 on = put > 1 ? (Vector3)(_path[put - 1] - _path[put - 2]) : Vector3.down * step;
            for (; put < Points; put++)
            {
                Vector4 last = _path[put - 1];
                _path[put] = new Vector4(last.x + on.x, last.y + on.y, last.z, last.w);
            }
            Smooth();
        }

        void Put(int i, Vector3 at, float along, float opponent)
        {
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inFront + behindFrom * 0.25f, inFront + behindFrom, along)) * behind;
            float z = along < inFront ? Mathf.Clamp(at.z, -0.35f, behind) : Mathf.Max(at.z * (upright ? 1f : 0.3f), back);
            z = Mathf.Max(z + 0.04f, keepBehind, EventPlayer.BehindDepth(Mathf.Abs(opponent - at.x))); // never over the opponent
            at.y += tilt * at.z * Mathf.SmoothStep(0f, 1f, along / 0.6f);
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
            foreach (var p in onPath) if (p != null) p.Along(_path, new Vector4(step, _scale, _facing, upright ? 1f : 0f), Mathf.Clamp01(shown), gap);
            foreach (var p in onLimb) if (p != null) p.Along(_limb, new Vector4(step, 1f, _facing, 0f), 1f, _clear > 0f ? 0.3f : 0f);
        }
    }
}
