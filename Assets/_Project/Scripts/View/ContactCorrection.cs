using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only contact between a striking limb and the victim's body.
    /// Too short: on a hit the fist or foot is moved onto the body by at most <see cref="MaxCorrection"/>, first with
    /// two-bone IK on the limb and, when a straight limb cannot reach, by pressing the hips forward over planted feet.
    /// Too deep: on every frame of the strike the limb stops at the body, by bending the elbow or knee, and an
    /// attacker standing closer than the strike has room for is drawn a little further back (<see cref="StepBack"/>).
    /// Everything is worked out from the two sim states and the poses on screen, so rollbacks and replays draw the
    /// same thing.
    /// </summary>
    public static class ContactCorrection
    {
        /// <summary>Furthest the limb is moved towards the victim from where the clip puts it, in metres.</summary>
        public const float MaxCorrection = 0.15f;
        /// <summary>How far the attacker leans on into the victim over hitstop, in metres.</summary>
        public const float Creep = 0.03f;
        /// <summary>Hitstop frames the correction fades in over.</summary>
        public const int RampFrames = 2;
        /// <summary>Frames after hitstop the correction fades out over.</summary>
        public const int ReleaseFrames = 6;
        /// <summary>
        /// How far short of the middle of the body a limb stops, so it sinks about 10 cm in: the toes run on
        /// past the middle of the foot, and a head is narrower than a chest.
        /// </summary>
        const float FootDepth = 0.205f, HeadDepth = 0.05f;
        /// <summary>
        /// Distance between the fighters, in metres, that a strike is drawn from at the least: with less room than
        /// this the elbow or knee would have to fold up to stop at the body.
        /// </summary>
        public const float PunchRoom = 0.95f, KickRoom = 1.05f;
        /// <summary>A limb pulled back to the body keeps at least this share of its full length.</summary>
        const float MinReach = 0.66f;
        /// <summary>Furthest the hips move back when a folded limb is still too deep, in metres.</summary>
        const float MaxLeanBack = 0.15f;
        /// <summary>Height above the victim's face over which the depth limit lets go, in metres.</summary>
        const float OverHead = 0.15f;
        const float HeadRadius = 0.12f;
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

        /// <summary>
        /// How far back the attacker is drawn from its sim position, in metres. Eases in over the startup, holds
        /// through the active frames and the freeze, and eases out over the recovery. The distance is the one the hit
        /// landed at: the victim's slide away afterwards is taken out, so the attacker does not slide after them.
        /// </summary>
        public static float StepBack(in FighterState attacker, CharacterTable table, in FighterState victim,
                                     FighterAnimationSet.ContactLimb limb)
        {
            if (limb == FighterAnimationSet.ContactLimb.None || !attacker.InMove || !table.IsMove(attacker.Action)) return 0f;
            if ((victim.X - attacker.X) * attacker.Facing <= 0) return 0f;
            var move = table.MoveFor(attacker.Action);
            float room = limb == FighterAnimationSet.ContactLimb.RightFoot ? KickRoom : PunchRoom;
            float back = Mathf.Max(0f, room - StruckFrom(attacker, move, victim));

            int intoRecovery = attacker.ActionFrame - (move.Startup + move.Active - 1);
            float ease = intoRecovery > 0
                ? 1f - Mathf.Clamp01(intoRecovery / (float)Mathf.Max(1, move.Recovery))
                : Mathf.Clamp01(attacker.ActionFrame / (float)Mathf.Max(1, (int)move.Startup));
            // someone jumping over leaves room again
            float grounded = 1f - Mathf.Clamp01(SimSpace.ToMeters(victim.Y) / 0.5f);
            return back * Smooth(ease) * grounded;
        }

        /// <summary>Metres between the two when the strike landed, or now when it has not.</summary>
        static float StruckFrom(in FighterState attacker, MoveDef move, in FighterState victim)
        {
            int apart = (victim.X - attacker.X) * attacker.Facing;
            bool blocked = victim.ActionId.IsBlockstun();
            if (attacker.HitsLanded != 0 && (blocked || victim.ActionId.IsHitstun()))
            {
                int slide = 0;
                for (int i = 0; i < move.Hits.Length; i++)
                    if ((attacker.HitsLanded & (1 << i)) != 0) slide = blocked ? move.Hits[i].BlockPushback : move.Hits[i].Pushback;
                apart -= Mathf.Max(0, slide - victim.Pushback);
            }
            return SimSpace.ToMeters(Mathf.Max(0, apart));
        }

        /// <summary>
        /// Furthest the limb may reach ahead of the attacker's sim position after a hit, in metres, so a limb bent by a
        /// close opponent does not spring straight on the frame they leave. A head snaps away and the fist follows
        /// through a little more each frame; a body folds over the limb, which draws back from where it landed.
        /// No limit before the hit and during the freeze.
        /// </summary>
        public static float FollowThrough(in FighterState attacker, CharacterTable table, in FighterState victim, bool kick)
        {
            if (!table.IsMove(attacker.Action) || attacker.HitsLanded == 0 || victim.Hitstop > 0 ||
                !(victim.ActionId.IsHitstun() || victim.ActionId.IsBlockstun())) return float.MaxValue;
            float from = StruckFrom(attacker, table.MoveFor(attacker.Action), victim);
            return victim.ActionId.IsBlockstun() || victim.HitZone == HitZone.Head
                ? from + FollowSpeed * victim.ActionFrame
                : from - (kick ? FootShort : FistShort) - DrawBackSpeed * Mathf.Min(victim.ActionFrame, ReleaseFrames)
                       + LetGoSpeed * Mathf.Max(0, victim.ActionFrame - ReleaseFrames);
        }

        /// <summary>
        /// Metres per frame after the freeze: a fist following a head, a limb drawing back from a body, and that limb
        /// going back to the clip once the release is over.
        /// </summary>
        const float FollowSpeed = 0.05f, DrawBackSpeed = 0.02f, LetGoSpeed = 0.03f;
        /// <summary>How far ahead of the victim's sim position a fist or foot ends up in a body hit, in metres.</summary>
        const float FistShort = 0.06f, FootShort = 0.11f;

        /// <summary>What is left of a step back when the strike is cut short, by a cancel or by being hit.</summary>
        public static float StepBackAfter(float shown, int actionFrame) =>
            shown * (1f - Smooth(Mathf.Clamp01(actionFrame / (float)StepReleaseFrames)));

        /// <summary>Frames of the next action that a cut-short step back is given up over.</summary>
        public const int StepReleaseFrames = 8;

        static float Smooth(float t) => t * t * (3f - 2f * t);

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
        /// returns the limb's end in root space. The limb goes no further ahead than <paramref name="furthest"/>.
        /// </summary>
        public static Vector3 Solve(Animator model, Transform root, FighterAnimationSet.ContactLimb limb, HitZone zone,
                                    Vector3[] line, float weight, float creep,
                                    float furthest = float.MaxValue)
        {
            bool kick = limb == FighterAnimationSet.ContactLimb.RightFoot;
            var hips = model.GetBoneTransform(HumanBodyBones.Hips);
            var upper = model.GetBoneTransform(kick ? HumanBodyBones.RightUpperLeg : HumanBodyBones.RightUpperArm);
            var lower = model.GetBoneTransform(kick ? HumanBodyBones.RightLowerLeg : HumanBodyBones.RightLowerArm);
            var end = model.GetBoneTransform(kick ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand);

            Vector3 tip = root.InverseTransformPoint(Tip(model, end, kick));
            Vector3 delta = Vector3.ClampMagnitude(Target(tip, line, zone, kick) - tip, MaxCorrection) * weight;
            float over = Mathf.Max(Overshoot(tip + delta, line, zone, kick), tip.z + delta.z - furthest);
            if (weight <= 0f && over <= 0f) return tip;
            delta.z -= over;
            Vector3 goal = end.position + root.TransformVector(delta + Vector3.forward * creep);

            var endRotation = end.rotation;
            float least = MinReach * (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, end.position));
            float tight = over > 0f ? Mathf.Clamp(least - Vector3.Distance(upper.position, goal), 0f, MaxLeanBack) : 0f;
            if (tight > 0.001f) PressForward(model, hips, root.forward * -tight, kick);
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

        /// <summary>How far a limb at <paramref name="tip"/> is past where it should stop in the body, in metres.</summary>
        public static float Overshoot(Vector3 tip, Vector3[] line, HitZone zone, bool kick)
        {
            float top = Mathf.Max(line[0].y, line[3].y);
            // the front-most part of the body at this height: a victim folding over brings the head down onto the limb
            float y = Mathf.Clamp(tip.y, Mathf.Min(line[0].y, line[3].y), top), front = float.MaxValue;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                float a = line[i].y, b = line[i + 1].y;
                if (y < Mathf.Min(a, b) || y > Mathf.Max(a, b)) continue;
                front = Mathf.Min(front, Mathf.Lerp(line[i].z, line[i + 1].z, Mathf.Abs(b - a) < 1e-4f ? 0f : (y - a) / (b - a)));
            }
            float off = Mathf.Abs(tip.y - line[3].y);
            if (off < HeadRadius) front = Mathf.Min(front, line[3].z + HeadRadius - Mathf.Sqrt(HeadRadius * HeadRadius - off * off));
            float over = tip.z - front + (kick ? FootDepth : 0f);
            // a head is narrower than a chest, whether or not a hit has named the zone yet
            if (!kick) over += HeadDepth * (zone == HitZone.Head ? 1f : Mathf.InverseLerp(line[2].y - 0.05f, line[2].y + 0.05f, tip.y));
            return Mathf.Max(0f, over) * (1f - Mathf.Clamp01((tip.y - top) / OverHead));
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
