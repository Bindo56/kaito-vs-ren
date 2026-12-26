using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Holds the flames of a burning fighter on the limbs. Each flame hangs between two bones and is sized by how long
    /// that limb is, so it fits any body; it stands up like fire does and is dragged behind when the limb moves.
    /// </summary>
    public sealed class VfxBoneFire : MonoBehaviour
    {
        [Serializable]
        public struct Flame
        {
            public Transform holder;
            public HumanBodyBones from, to;
            [Range(0f, 1f), Tooltip("Where it stands between the two bones.")] public float along;
            [Tooltip("Size per metre of limb.")] public float size;
            [Tooltip("Metres behind (positive) or in front of the bone.")] public float depth;
            [Tooltip("Limb lengths to the side, positive behind the back.")] public float side;
            [NonSerialized] public Vector3 Last, Drag;
        }

        public Flame[] flames = Array.Empty<Flame>();
        /// <summary>Metres per second at which a flame lies half way over, and the furthest it leans.</summary>
        const float Bend = 3.5f, MostLean = 70f;

        /// <summary>Metres behind the middle of the body that every flame keeps at least.</summary>
        const float BehindBody = 0.14f;

        Animator _model;
        bool _placed;
        float _back;

        /// <summary>The body to burn on. <paramref name="facing"/> is the way it looks along the lane. Call it after spawning the effect, then <see cref="Follow"/> in every picture.</summary>
        public void Attach(Animator model, float facing)
        {
            _model = model;
            _back = facing > 0f ? -1f : 1f;
            _placed = false;
            Follow(0f);
        }

        /// <summary>Moves the flames onto the bones as they stand in this picture.</summary>
        /// <param name="seconds">Seconds of the fight since the last picture.</param>
        /// <param name="look">The way the camera looks, or nothing for the side view: the flames face it and keep behind the body as it sees it.</param>
        public void Follow(float seconds, Vector3 look = default)
        {
            if (_model == null || !_model.isHuman) return;
            look.y = 0f;
            Vector3 fore = look.sqrMagnitude > 0.01f ? look.normalized : Vector3.forward, right = Vector3.Cross(Vector3.up, fore);
            var turn = Quaternion.LookRotation(fore);
            for (int i = 0; i < flames.Length; i++)
            {
                ref var f = ref flames[i];
                Transform a = _model.GetBoneTransform(f.from), b = _model.GetBoneTransform(f.to);
                if (a == null || b == null || f.holder == null) continue;
                float limb = Vector3.Distance(a.position, b.position);
                Vector3 at = Vector3.Lerp(a.position, b.position, f.along) + Vector3.right * (f.side * limb * _back);
                if (!_placed) { f.Last = at; f.Drag = Vector3.zero; }
                else if (seconds > 0f) f.Drag = Vector3.Lerp(f.Drag, (at - f.Last) / seconds, 1f - Mathf.Exp(-seconds * 14f));
                f.Last = at;
                float lean = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(f.Drag, right), Bend + Mathf.Max(0f, -f.Drag.y)) * Mathf.Rad2Deg, -MostLean, MostLean);
                float deep = Vector3.Dot(at - transform.position, fore);
                at += fore * (Mathf.Max(deep + f.depth, BehindBody) - deep); // a near arm must not carry its flame in front of the chest
                f.holder.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, 0f, lean));
                f.holder.localScale = Vector3.one * (limb * f.size);
            }
            _placed = true;
        }
    }
}
