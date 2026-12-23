using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only contact: on a hit, moves the attacker's fist or foot onto the victim's body by at most
    /// <see cref="MaxCorrection"/>, first with two-bone IK on the limb and, when a straight limb cannot reach, by
    /// pressing the hips forward over planted feet. Everything is worked out from the two sim states and the poses on
    /// screen, with nothing remembered between frames, so rollbacks and replays draw the same thing.
    /// </summary>
    public static class ContactCorrection
    {
        /// <summary>Furthest the limb is moved from where the clip puts it, in metres.</summary>
        public const float MaxCorrection = 0.15f;
        /// <summary>How far the attacker leans on into the victim over hitstop, in metres.</summary>
        public const float Creep = 0.03f;
        /// <summary>Hitstop frames the correction fades in over.</summary>
        public const int RampFrames = 2;
        /// <summary>Frames after hitstop the correction fades out over.</summary>
        public const int ReleaseFrames = 6;
        /// <summary>
        /// How far short of the middle of the body a limb stops, so it sinks about 10 to 15 cm in: the toes run on
        /// past the middle of the foot, and a head is narrower than a chest.
        /// </summary>
        const float FootDepth = 0.14f, HeadDepth = 0.05f;
        /// <summary>Points of a victim's body line: hips, chest, neck, face.</summary>
        public const int BodyPoints = 4;

        /// <summary>
        /// Strength of the correction and forward creep in metres for this pair of states. False when the attacker's
        /// move has not hit, or the victim is not in the hit reaction it caused.
        /// </summary>
        public static bool Weights(in FighterState attacker, CharacterTable table, in FighterState victim,
                                   out float weight, out float creep)
        {
            weight = creep = 0f;
            if (!attacker.InMove || !table.IsMove(attacker.Action) || (attacker.Move & MoveFlags.Hit) == 0) return false;
            var id = victim.ActionId;
            if (id != ActionId.Hitstun && id != ActionId.CrouchHitstun && id != ActionId.KO) return false;

            int full = 0;
            var hits = table.MoveFor(attacker.Action).Hits;
            for (int i = 0; i < hits.Length; i++)
                if ((attacker.HitsLanded & (1 << i)) != 0) full = hits[i].Hitstop;
            if (full == 0) return false;

            if (victim.Hitstop > 0)
            {
                int elapsed = Mathf.Max(0, full - victim.Hitstop);
                weight = Mathf.Clamp01((elapsed + 1) / (float)RampFrames);
                float t = Mathf.Clamp01(elapsed / (float)full);
                creep = Creep * t * (2f - t);
                return true;
            }
            float left = 1f - Mathf.Clamp01(victim.ActionFrame / (float)ReleaseFrames);
            weight = left * left * (3f - 2f * left);
            creep = Creep * weight;
            return weight > 0f;
        }

        /// <summary>The victim's hips, chest, neck and face in <paramref name="space"/>'s local coordinates.</summary>
        public static void BodyLine(Animator victim, Transform space, Vector3 shake, Vector3[] line)
        {
            Vector3 head = victim.GetBoneTransform(HumanBodyBones.Head).position;
            var chest = victim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = victim.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 neck = victim.GetBoneTransform(HumanBodyBones.Neck).position;
            line[0] = space.InverseTransformPoint(victim.GetBoneTransform(HumanBodyBones.Hips).position - shake);
            line[1] = space.InverseTransformPoint(chest.position - shake);
            line[2] = space.InverseTransformPoint(neck - shake);
            line[3] = space.InverseTransformPoint(head + (head - neck).normalized * 0.08f - shake);
        }

        /// <summary>Where a limb at <paramref name="tip"/> should end up: on the body line, close to its own height.</summary>
        public static Vector3 Target(Vector3 tip, Vector3[] line, HitZone zone, bool kick)
        {
            float low = Mathf.Min(line[0].y, line[3].y), high = Mathf.Max(line[0].y, line[3].y);
            if (zone == HitZone.Head) low = Mathf.Max(low, Mathf.Lerp(line[2].y, line[3].y, 0.6f));
            float y = Mathf.Clamp(tip.y, low, high);
            float z = line[line.Length - 1].z;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                float a = line[i].y, b = line[i + 1].y;
                if (y < Mathf.Min(a, b) || y > Mathf.Max(a, b)) continue;
                z = Mathf.Lerp(line[i].z, line[i + 1].z, Mathf.Abs(b - a) < 1e-4f ? 0f : (y - a) / (b - a));
                break;
            }
            return new Vector3(tip.x, y, z - (kick ? FootDepth : zone == HitZone.Head ? HeadDepth : 0f));
        }

        /// <summary>
        /// Applies the correction to the posed model under <paramref name="root"/> (which must not be mirrored) and
        /// returns the limb's end in root space.
        /// </summary>
        public static Vector3 Solve(Animator model, Transform root, FighterAnimationSet.ContactLimb limb, HitZone zone,
                                    Vector3[] line, float weight, float creep)
        {
            bool kick = limb == FighterAnimationSet.ContactLimb.RightFoot;
            var hips = model.GetBoneTransform(HumanBodyBones.Hips);
            var upper = model.GetBoneTransform(kick ? HumanBodyBones.RightUpperLeg : HumanBodyBones.RightUpperArm);
            var lower = model.GetBoneTransform(kick ? HumanBodyBones.RightLowerLeg : HumanBodyBones.RightLowerArm);
            var end = model.GetBoneTransform(kick ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand);

            Vector3 tip = root.InverseTransformPoint(Tip(model, end, kick));
            Vector3 delta = Vector3.ClampMagnitude(Target(tip, line, zone, kick) - tip, MaxCorrection) * weight;
            Vector3 goal = end.position + root.TransformVector(delta + Vector3.forward * creep);

            var endRotation = end.rotation;
            TwoBone(upper, lower, end, goal);
            Vector3 missing = root.InverseTransformVector(goal - end.position);
            float push = Mathf.Clamp(missing.z, 0f, MaxCorrection + Creep);
            if (push > 0.001f)
            {
                PressForward(model, hips, root.forward * push, kick);
                TwoBone(upper, lower, end, goal);
            }
            end.rotation = endRotation;
            return root.InverseTransformPoint(Tip(model, end, kick));
        }

        /// <summary>Knuckles of the fist, or the middle of the foot.</summary>
        static Vector3 Tip(Animator model, Transform end, bool kick)
        {
            var next = model.GetBoneTransform(kick ? HumanBodyBones.RightToes : HumanBodyBones.RightMiddleProximal);
            if (next != null) return kick ? (end.position + next.position) * 0.5f : next.position;
            return end.position + (end.position - end.parent.position).normalized * 0.09f;
        }

        /// <summary>Moves the hips while the standing feet stay where they are.</summary>
        static void PressForward(Animator model, Transform hips, Vector3 offset, bool kick)
        {
            var left = model.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = model.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 leftAt = left.position, rightAt = right.position;
            Quaternion leftTurn = left.rotation, rightTurn = right.rotation;
            hips.position += offset;
            TwoBone(model.GetBoneTransform(HumanBodyBones.LeftUpperLeg), model.GetBoneTransform(HumanBodyBones.LeftLowerLeg), left, leftAt);
            left.rotation = leftTurn;
            if (kick) return;
            TwoBone(model.GetBoneTransform(HumanBodyBones.RightUpperLeg), model.GetBoneTransform(HumanBodyBones.RightLowerLeg), right, rightAt);
            right.rotation = rightTurn;
        }

        /// <summary>Two-bone IK that keeps the joint bending the way the pose has it.</summary>
        public static void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target)
        {
            Vector3 a = upper.position, b = lower.position, c = end.position;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
            float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 0.001f, ab + bc - 0.001f);
            Vector3 along = (c - a).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(b - a, along);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, along);
            bend.Normalize();

            // The joint for this reach, in the plane the limb already bends in; then swing the limb to the target.
            float x = (ab * ab - bc * bc + reach * reach) / (2f * reach);
            float y = Mathf.Sqrt(Mathf.Max(0f, ab * ab - x * x));
            Vector3 joint = a + along * x + bend * y;
            upper.rotation = Quaternion.FromToRotation(b - a, joint - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, a + along * reach - lower.position) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(end.position - a, target - a) * upper.rotation;
        }
    }
}
