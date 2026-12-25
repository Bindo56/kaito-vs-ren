using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Cosmetic rope physics for belt and headband tails. Every bone named <c>Phys_*</c> under this
    /// object belongs to a chain; the first one under a non-Phys parent is the chain root.
    /// Verlet particles follow the animated parent, are pulled back toward the rest pose, keep their
    /// segment lengths and stay outside a few body spheres. View only: the sim never reads it.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class SpringBoneChain : MonoBehaviour
    {
        public const string Prefix = "Phys_";

        [Tooltip("Pull back toward the rest pose per step (0 = floppy, 1 = rigid).")]
        [Range(0f, 1f)] public float stiffness = 0.08f;
        [Tooltip("Velocity kept per step.")]
        [Range(0f, 1f)] public float damping = 0.86f;
        public Vector3 gravity = new Vector3(0f, -9.81f, 0f);
        [Tooltip("Body spheres the ropes are pushed out of (bone name, radius in metres).")]
        public List<BodySphere> colliders = new List<BodySphere>
        {
            new BodySphere { bone = "Hips", radius = 0.17f, offset = new Vector3(0f, 0.04f, 0f) },
            new BodySphere { bone = "LeftUpperLeg", radius = 0.10f, offset = new Vector3(0f, 0.12f, 0f) },
            new BodySphere { bone = "RightUpperLeg", radius = 0.10f, offset = new Vector3(0f, 0.12f, 0f) },
            new BodySphere { bone = "UpperChest", radius = 0.16f },
            new BodySphere { bone = "Head", radius = 0.10f, offset = new Vector3(0f, 0.08f, 0f) },
        };
        [Tooltip("Fixed simulation step; frames are sub-stepped so behaviour does not depend on frame rate.")]
        public float step = 1f / 120f;

        [Tooltip("The ropes lie on the floor instead of falling through it: its height, and how thick a rope is, in metres.")]
        public float floor = 0f;
        public float thickness = 0.02f;

        [System.Serializable]
        public struct BodySphere
        {
            public string bone;
            public float radius;
            public Vector3 offset;
            [System.NonSerialized] public Transform t;
        }

        sealed class Chain
        {
            public Transform[] bones;
            public Quaternion[] restLocal, shown;
            public Vector3[] pos, prev;
            public float[] length;
            public Vector3 tipLocal;       // tip of the last bone in its local space
        }

        readonly List<Chain> _chains = new List<Chain>();
        float _accum;
        bool _stopped;

        /// <summary>
        /// The body is stopped by a hit: the tails swing on for the picture in which it lands, then keep their shape until
        /// it is let go.
        /// </summary>
        public bool Held { get; set; }

        public int ChainCount => _chains.Count;

        void Awake() => Build();

        public void Build()
        {
            _chains.Clear();
            var map = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                map[t.name] = t;
            for (int i = 0; i < colliders.Count; i++)
            {
                var c = colliders[i];
                map.TryGetValue(c.bone, out c.t);
                colliders[i] = c;
            }
            foreach (var t in map.Values)
            {
                if (!t.name.StartsWith(Prefix) || (t.parent != null && t.parent.name.StartsWith(Prefix))) continue;
                var list = new List<Transform> { t };
                var cur = t;
                while (true)
                {
                    Transform next = null;
                    foreach (Transform c in cur)
                        if (c.name.StartsWith(Prefix)) { next = c; break; }
                    if (next == null) break;
                    list.Add(next); cur = next;
                }
                _chains.Add(MakeChain(list.ToArray()));
            }
        }

        static Chain MakeChain(Transform[] bones)
        {
            int n = bones.Length;
            var ch = new Chain
            {
                bones = bones, restLocal = new Quaternion[n], shown = new Quaternion[n],
                pos = new Vector3[n + 1], prev = new Vector3[n + 1], length = new float[n + 1],
            };
            for (int i = 0; i < n; i++) ch.restLocal[i] = ch.shown[i] = bones[i].localRotation;
            // tip: continue the last segment direction by the previous segment's length (or 6 cm)
            Vector3 lastDir = n > 1 ? bones[n - 1].position - bones[n - 2].position : bones[0].up * 0.06f;
            ch.tipLocal = bones[n - 1].InverseTransformPoint(bones[n - 1].position + lastDir);
            for (int i = 0; i <= n; i++)
            {
                ch.pos[i] = ch.prev[i] = Joint(ch, i);
                if (i > 0) ch.length[i] = (ch.pos[i] - ch.pos[i - 1]).magnitude;
            }
            return ch;
        }

        static Vector3 Joint(Chain ch, int i) =>
            i < ch.bones.Length ? ch.bones[i].position : ch.bones[ch.bones.Length - 1].TransformPoint(ch.tipLocal);

        void LateUpdate() => Advance(FightClock.Delta);

        /// <summary>Moves the ropes on by a frame of this length and turns the bones to match (public for tests and editor reviews).</summary>
        public void Advance(float seconds)
        {
            float dt = Mathf.Min(seconds, 0.1f);
            if (dt <= 0f) return;
            if (Held && _stopped)
            {
                foreach (var ch in _chains)
                    for (int i = 0; i < ch.bones.Length; i++) ch.bones[i].localRotation = ch.shown[i];
                return;
            }
            _stopped = Held;
            _accum += dt;
            int steps = 0;
            while (_accum >= step && steps < 8) { Simulate(step); _accum -= step; steps++; }
            if (steps == 8) _accum = 0f;
            Apply();
        }

        /// <summary>Advances the ropes by one step (public for tests and editor previews).</summary>
        public void Simulate(float dt)
        {
            foreach (var ch in _chains)
            {
                // rest pose goal: restore local rotations, then read joint positions (parent is animated)
                for (int i = 0; i < ch.bones.Length; i++) ch.bones[i].localRotation = ch.restLocal[i];
                ch.pos[0] = ch.prev[0] = Joint(ch, 0);
                for (int i = 1; i < ch.pos.Length; i++)
                {
                    Vector3 goal = Joint(ch, i);
                    Vector3 p = ch.pos[i];
                    Vector3 v = (p - ch.prev[i]) * damping;
                    ch.prev[i] = p;
                    p += v + gravity * (dt * dt);
                    p += (goal - p) * stiffness;
                    // keep segment length
                    Vector3 d = p - ch.pos[i - 1];
                    float len = d.magnitude;
                    if (len > 1e-6f) p = ch.pos[i - 1] + d * (ch.length[i] / len);
                    // push out of body spheres
                    foreach (var c in colliders)
                    {
                        if (c.t == null) continue;
                        Vector3 center = c.t.TransformPoint(c.offset);
                        Vector3 off = p - center;
                        float r = c.radius;
                        if (off.sqrMagnitude < r * r && off.sqrMagnitude > 1e-8f) p = center + off.normalized * r;
                    }
                    if (p.y < floor + thickness) p.y = floor + thickness;
                    ch.pos[i] = p;
                }
            }
        }

        void Apply()
        {
            foreach (var ch in _chains)
            {
                for (int i = 0; i < ch.bones.Length; i++)
                {
                    ch.bones[i].localRotation = ch.restLocal[i];
                    Vector3 from = Joint(ch, i + 1) - ch.bones[i].position;
                    // in slow motion the steps are further apart than the pictures
                    Vector3 at = FightClock.Speed < 1f ? Vector3.Lerp(ch.prev[i + 1], ch.pos[i + 1], _accum / step) : ch.pos[i + 1];
                    Vector3 to = at - ch.bones[i].position;
                    if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f)
                        ch.bones[i].rotation = Quaternion.FromToRotation(from, to) * ch.bones[i].rotation;
                    ch.shown[i] = ch.bones[i].localRotation;
                }
            }
        }

        /// <summary>Snap ropes back to rest (e.g. after a round reset or a teleport).</summary>
        public void ResetRopes()
        {
            foreach (var ch in _chains)
            {
                for (int i = 0; i < ch.bones.Length; i++) ch.bones[i].localRotation = ch.restLocal[i];
                for (int i = 0; i < ch.pos.Length; i++) ch.pos[i] = ch.prev[i] = Joint(ch, i);
            }
        }
    }
}
