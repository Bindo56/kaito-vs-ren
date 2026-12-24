using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only clean-up of a posed fighter against its own size: the soles stay on top of the floor, and hands and
    /// forearms stay outside the fighter's own head, trunk and thighs. The clips are shared between bodies, so a pose
    /// that just clears a slim body can sink into a broad one. Only moves what is inside; every other pose is untouched, and
    /// the result depends on nothing but the pose.
    /// </summary>
    public static class BodyClearance
    {
        /// <summary>Points around the sole in the local space of the right foot and toe bones, in metres; the left side mirrors x.</summary>
        static readonly Vector3[] FootSole =
        {
            new Vector3(0.101f, -0.001f, -0.063f), new Vector3(0.092f, -0.019f, -0.078f), new Vector3(0.072f, -0.032f, -0.077f),
            new Vector3(0.100f, 0.012f, -0.047f), new Vector3(-0.012f, 0.136f, -0.115f), new Vector3(0.036f, 0.214f, -0.025f),
        };
        static readonly Vector3[] ToeSole =
        {
            new Vector3(0.002f, 0.089f, -0.010f), new Vector3(0.024f, 0.063f, -0.006f), new Vector3(0.007f, 0.084f, -0.051f),
            new Vector3(0.016f, 0.062f, -0.076f), new Vector3(0.020f, 0.018f, -0.098f), new Vector3(0.034f, 0.001f, 0.002f),
            new Vector3(0.027f, 0.036f, -0.083f),
        };
        /// <summary>Furthest the toes bend back at the ball of the foot before the whole foot is lifted, in degrees.</summary>
        const float MaxToeBend = 50f;

        /// <summary>
        /// Lifts both feet out of the floor at <paramref name="floor"/>: the toes bend back at the ball first, as on a raised
        /// heel, then the knee gives. The hips stay. The model must not be mirrored.
        /// </summary>
        public static void KeepFeetOnFloor(Animator model, float floor)
        {
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var foot = model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var toes = model.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                if (foot == null || toes == null) continue;

                float bent = 0f;
                for (int i = 0; i < 4 && bent < MaxToeBend; i++)
                {
                    Vector3 low = Lowest(toes, ToeSole, left), joint = toes.position, away = low - joint;
                    float reach = new Vector2(away.x, away.z).magnitude;
                    if (low.y >= floor || reach < 0.02f) break;
                    float turn = Mathf.Min(Mathf.Atan2(floor - low.y, reach) * Mathf.Rad2Deg, MaxToeBend - bent);
                    Vector3 ahead = toes.TransformPoint(Mirror(ToeSole[0], left)) - joint;
                    toes.rotation = Quaternion.AngleAxis(turn, Vector3.Cross(ahead, Vector3.up).normalized) * toes.rotation;
                    bent += turn;
                }

                float lift = floor - Mathf.Min(Lowest(foot, FootSole, left).y, Lowest(toes, ToeSole, left).y);
                if (lift <= 0f) continue;
                var facing = foot.rotation;
                ContactCorrection.TwoBone(model.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                    model.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot, foot.position + Vector3.up * lift);
                foot.rotation = facing;
            }
        }

        /// <summary>How much the hips sink so that the knee of a kneeling landing rests on the floor, and the planted fist rises to rest on top of it, in metres.</summary>
        const float KneelSink = 0.02f, FistRise = 0.052f;

        /// <summary>Settles a one-knee landing onto the floor by <paramref name="share"/>: the hips sink while both feet stay and the right fist is planted.</summary>
        public static void SettleKneel(Animator model, float share)
        {
            if (share <= 0f) return;
            var hips = model.GetBoneTransform(HumanBodyBones.Hips);
            var ends = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.RightHand };
            var middles = new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightLowerArm };
            var tops = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightUpperArm };
            var at = new Vector3[ends.Length];
            var turn = new Quaternion[ends.Length];
            for (int i = 0; i < ends.Length; i++)
            {
                at[i] = Bone(model, ends[i]);
                turn[i] = model.GetBoneTransform(ends[i]).rotation;
            }
            at[2] += Vector3.up * (FistRise * share);
            hips.position += Vector3.down * (KneelSink * share);
            for (int i = 0; i < ends.Length; i++)
            {
                var end = model.GetBoneTransform(ends[i]);
                ContactCorrection.TwoBone(model.GetBoneTransform(tops[i]), model.GetBoneTransform(middles[i]), end, at[i]);
                end.rotation = turn[i];
            }
        }

        static Vector3 Mirror(Vector3 p, bool left) => left ? new Vector3(-p.x, p.y, p.z) : p;

        static Vector3 Lowest(Transform bone, Vector3[] points, bool left)
        {
            Vector3 low = new Vector3(0f, float.MaxValue, 0f);
            foreach (var p in points)
            {
                Vector3 at = bone.TransformPoint(Mirror(p, left));
                if (at.y < low.y) low = at;
            }
            return low;
        }

        /// <summary>Half width and half depth of the trunk, and of the head, in metres.</summary>
        const float TrunkWide = 0.18f, TrunkDeep = 0.155f, HeadWide = 0.10f, HeadTall = 0.13f, HeadDeep = 0.12f;
        /// <summary>Middle of the head above its bone; thickness of a thigh; and of a fist, a wrist and a forearm.</summary>
        const float HeadUp = 0.095f, ThighRound = 0.095f, FistRound = 0.05f, WristRound = 0.035f, ForearmRound = 0.045f;
        /// <summary>How far skin may press into skin before the arm is moved, and the furthest it is moved, in metres.</summary>
        const float Press = 0.015f, MaxClear = 0.22f;

        /// <summary>Moves hands and forearms that are inside the fighter's own head, trunk or thighs out to the skin.</summary>
        public static void KeepArmsOutside(Animator model)
        {
            Vector3 hips = Bone(model, HumanBodyBones.Hips), neck = Bone(model, HumanBodyBones.Neck), head = Bone(model, HumanBodyBones.Head);
            var chestBone = model.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chestBone == null) chestBone = model.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 chest = chestBone.position;
            Vector3 across = (Bone(model, HumanBodyBones.RightUpperArm) - Bone(model, HumanBodyBones.LeftUpperArm)).normalized;
            Vector3 low = (Bone(model, HumanBodyBones.RightUpperLeg) - Bone(model, HumanBodyBones.LeftUpperLeg)).normalized;
            Vector3 crown = model.GetBoneTransform(HumanBodyBones.Head).position + (head - neck).normalized * HeadUp;

            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var upper = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var knuckles = model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                if (knuckles == null) continue;

                Vector3 moved = Vector3.zero;
                Vector3 wrist = hand.position, fist = knuckles.position, elbow = lower.position;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 most = Vector3.zero;
                    void Try(Vector3 p, float round, float share)
                    {
                        round -= Press;
                        Vector3 push = Outside(p, hips, chest, low, across, round);
                        Vector3 up = Outside(p, chest, neck, across, across, round);
                        if (up.sqrMagnitude > push.sqrMagnitude) push = up;
                        up = OutsideHead(p, crown, (head - neck).normalized, across, round);
                        if (up.sqrMagnitude > push.sqrMagnitude) push = up;
                        for (int leg = 0; leg < 2; leg++)
                        {
                            up = OutsideThigh(p, Bone(model, leg == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                                Bone(model, leg == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), round);
                            if (up.sqrMagnitude > push.sqrMagnitude) push = up;
                        }
                        push /= share;
                        if (push.sqrMagnitude > most.sqrMagnitude) most = push;
                    }
                    Try(fist + moved, FistRound, 1f);
                    Try(wrist + moved, WristRound, 1f);
                    Try(Vector3.Lerp(elbow, wrist + moved, 0.6f), ForearmRound, 0.8f);
                    if (most.sqrMagnitude < 1e-7f) break;
                    moved += most;
                }
                moved = Vector3.ClampMagnitude(moved, MaxClear);
                if (moved.sqrMagnitude < 1e-7f) continue;
                ContactCorrection.TwoBone(upper, lower, hand, wrist + moved);
            }
        }

        static Vector3 Bone(Animator model, HumanBodyBones bone) => model.GetBoneTransform(bone).position;

        /// <summary>The way out of an oval column between two bones, or zero outside it.</summary>
        static Vector3 Outside(Vector3 p, Vector3 from, Vector3 to, Vector3 acrossFrom, Vector3 acrossTo, float round)
        {
            Vector3 axis = to - from;
            float t = Vector3.Dot(p - from, axis) / Mathf.Max(1e-6f, axis.sqrMagnitude);
            if (t < 0f || t > 1f) return Vector3.zero;
            axis.Normalize();
            Vector3 off = p - Vector3.Lerp(from, to, t);
            Vector3 right = Vector3.ProjectOnPlane(Vector3.Slerp(acrossFrom, acrossTo, t), axis).normalized, front = Vector3.Cross(right, axis);
            return Oval(new Vector3(Vector3.Dot(off, right), 0f, Vector3.Dot(off, front)), new Vector3(TrunkWide + round, 1f, TrunkDeep + round), right, axis, front);
        }

        static Vector3 OutsideHead(Vector3 p, Vector3 middle, Vector3 up, Vector3 across, float round)
        {
            Vector3 right = Vector3.ProjectOnPlane(across, up).normalized, front = Vector3.Cross(right, up), off = p - middle;
            return Oval(new Vector3(Vector3.Dot(off, right), Vector3.Dot(off, up), Vector3.Dot(off, front)),
                new Vector3(HeadWide + round, HeadTall + round, HeadDeep + round), right, up, front);
        }

        static Vector3 Oval(Vector3 at, Vector3 size, Vector3 right, Vector3 up, Vector3 front)
        {
            float inside = new Vector3(at.x / size.x, at.y / size.y, at.z / size.z).magnitude;
            if (inside >= 1f || inside < 1e-3f) return Vector3.zero;
            Vector3 way = at * (1f / inside - 1f);
            return right * way.x + up * way.y + front * way.z;
        }

        static Vector3 OutsideThigh(Vector3 p, Vector3 hip, Vector3 knee, float round)
        {
            Vector3 axis = knee - hip;
            float t = Vector3.Dot(p - hip, axis) / Mathf.Max(1e-6f, axis.sqrMagnitude);
            if (t < 0.1f || t > 1f) return Vector3.zero;
            Vector3 off = p - (hip + axis * t);
            float deep = ThighRound + round - off.magnitude;
            return deep > 0f && off.sqrMagnitude > 1e-6f ? off.normalized * deep : Vector3.zero;
        }
    }
}
