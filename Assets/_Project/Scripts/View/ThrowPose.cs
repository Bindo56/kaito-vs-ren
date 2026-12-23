using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only pairing of a throw. The sim holds both fighters where the grab connected and puts the victim
    /// down when the hold ends; here the victim is drawn at the distance the two clips were keyed for, carried behind the
    /// thrower by a back throw, and handed back to the sim position by the end. The thrower's hands stay on the victim
    /// until the release. Worked out from the two sim states only.
    /// </summary>
    public static class ThrowPose
    {
        /// <summary>Metres between the fighters that the hold clips are keyed at.</summary>
        public const float HoldDistance = 0.62f;
        /// <summary>Frames the victim is pulled into the grip over.</summary>
        public const int PullFrames = 4;
        /// <summary>Frames of the hold: the victim leaves the hands, and is on the sim position again.</summary>
        public const int ReleaseFrame = 21, SettleFrame = 28;
        /// <summary>A back throw lets go sooner, once the victim is past the thrower's head.</summary>
        public const int BackReleaseFrame = 16;
        /// <summary>A back throw carries the victim past the thrower between these frames.</summary>
        const int TurnFrom = 8, TurnTo = 21;
        /// <summary>Frames of a tech in which the hands meet.</summary>
        const int TechFrames = 3;
        /// <summary>Furthest a hand moves from where the clip has it to the grip, in metres.</summary>
        const float MaxReach = 0.35f;

        public static void Apply(FighterView thrower, in FighterState f, FighterView victim, in FighterState v)
        {
            if (thrower.Model == null || victim.Model == null) return;
            if (f.ActionId == ActionId.ThrowTech && v.ActionId == ActionId.ThrowTech) { Slap(thrower, f, v); return; }
            if (f.ActionId != ActionId.ThrowHold || v.ActionId != ActionId.Thrown) return;

            int frame = v.ActionFrame;
            bool back = (v.Flags & FighterFlags.ThrowIsBack) != 0;
            victim.transform.position += new Vector3(Offset(f, v, frame, back), 0f, 0f);
            float hold = 1f - Mathf.Clamp01((frame - (back ? BackReleaseFrame : ReleaseFrame)) / 2f);
            if (hold <= 0f) return;
            Grip(thrower.Model, victim.Model, hold * Mathf.Clamp01((frame + 1) / 2f));
        }

        /// <summary>How far from its sim position the victim is drawn, in metres along world X.</summary>
        public static float Offset(in FighterState f, in FighterState v, int frame, bool back)
        {
            float apart = SimSpace.ToMeters(v.X - f.X) * f.Facing;
            float held = HoldDistance;
            // the sim puts a back-thrown victim down behind the thrower, clear of the legs
            float behind = -HoldDistance - SimSpace.ToMeters(Throws.BackThrowClearance);
            float end = back ? behind : apart;
            if (back) held = Mathf.Lerp(HoldDistance, behind, Smooth((frame - TurnFrom) / (float)(TurnTo - TurnFrom)));
            float pull = Smooth(frame / (float)PullFrames);
            float settle = Smooth((frame - ReleaseFrame) / (float)(SettleFrame - ReleaseFrame));
            float drawn = Mathf.Lerp(Mathf.Lerp(apart, held, pull), end, settle);
            return (drawn - apart) * f.Facing;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The two spots the hands hold: the lapels, either side of the breastbone. Each hand takes the nearer one.
        /// </summary>
        public static void GripPoints(Animator victim, out Vector3 a, out Vector3 b)
        {
            Vector3 left = victim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            Vector3 right = victim.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
            var chest = victim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = victim.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 up = (victim.GetBoneTransform(HumanBodyBones.Neck).position - chest.position).normalized;
            Vector3 across = (right - left).normalized;
            Vector3 front = Vector3.Cross(across, up).normalized;
            if (victim.transform.lossyScale.x < 0f) front = -front; // a mirrored fighter's left and right are swapped
            Vector3 middle = (left + right) * 0.5f + front * 0.13f - up * 0.04f;
            a = middle - across * 0.10f;
            b = middle + across * 0.10f;
        }

        static void Grip(Animator thrower, Animator victim, float weight)
        {
            GripPoints(victim, out var a, out var b);
            var left = thrower.GetBoneTransform(HumanBodyBones.LeftHand);
            var right = thrower.GetBoneTransform(HumanBodyBones.RightHand);
            bool swap = (left.position - b).sqrMagnitude + (right.position - a).sqrMagnitude <
                        (left.position - a).sqrMagnitude + (right.position - b).sqrMagnitude;
            Take(thrower, true, swap ? b : a, weight);
            Take(thrower, false, swap ? a : b, weight);
        }

        static void Take(Animator model, bool left, Vector3 at, float weight)
        {
            var end = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var knuckles = model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Vector3 palm = knuckles != null ? Vector3.Lerp(end.position, knuckles.position, 0.8f) : end.position;
            Vector3 move = Vector3.ClampMagnitude(at - palm, MaxReach) * weight;
            var turn = end.rotation;
            ContactCorrection.TwoBone(model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
                model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), end, end.position + move);
            end.rotation = turn;
        }

        /// <summary>A tech: both fighters' palms meet half way for the first frames, and never cross.</summary>
        static void Slap(FighterView view, in FighterState f, in FighterState other)
        {
            float half = SimSpace.ToMeters(other.X - f.X) * f.Facing * 0.5f;
            if (half <= 0f) return;
            float meet = f.ActionFrame <= TechFrames ? 1f : 0f;
            for (int i = 0; i < 2; i++)
            {
                var knuckles = view.Model.GetBoneTransform(i == 0 ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                float ahead = (knuckles.position.x - view.transform.position.x) * f.Facing;
                float move = half - ahead;
                if (move > 0f) move = move <= MaxReach ? move * meet : 0f;
                Take(view.Model, i == 0, PalmOf(view.Model, i == 0) + new Vector3(move * f.Facing, 0f, 0f), 1f);
            }
        }

        static Vector3 PalmOf(Animator model, bool left)
        {
            var end = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var knuckles = model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            return knuckles != null ? Vector3.Lerp(end.position, knuckles.position, 0.8f) : end.position;
        }
    }
}
