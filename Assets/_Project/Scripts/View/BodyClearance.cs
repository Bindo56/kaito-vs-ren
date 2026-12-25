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

        /// <summary>A landed fighter hovering up to the first height is set down on the floor; from the second on the pose means to be in the air.</summary>
        const float SetDown = 0.05f, OffGround = 0.09f;

        /// <summary>Lowers a fighter whose feet both hover a little above the floor until the lower one stands on it.</summary>
        public static void SetOnFloor(Animator model, float floor)
        {
            float low = float.MaxValue;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var foot = model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var toes = model.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                if (foot == null || toes == null) return;
                low = Mathf.Min(low, Lowest(foot, FootSole, left).y, Lowest(toes, ToeSole, left).y);
            }
            float gap = low - floor;
            if (gap <= 0f || gap >= OffGround) return;
            model.GetBoneTransform(HumanBodyBones.Hips).position += Vector3.down * (gap * Mathf.InverseLerp(OffGround, SetDown, gap));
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

        /// <summary>How thick a body is under the middle of the hips and round a knee, and a finger under its last joint, in metres.</summary>
        const float HipsRound = 0.145f, KneeRound = 0.07f, FingerRound = 0.03f;
        /// <summary>Furthest a lying body is raised, in metres.</summary>
        const float MaxRaise = 0.12f;
        static readonly HumanBodyBones[] LeftFingers = { HumanBodyBones.LeftHand, HumanBodyBones.LeftIndexDistal, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.LeftRingDistal, HumanBodyBones.LeftLittleDistal },
            RightFingers = { HumanBodyBones.RightHand, HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal, HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleDistal };

        /// <summary>
        /// Raises somebody who lies, kneels or sits until hips and knees rest on the floor, with hands and feet left where they
        /// are, and then the fingers out of it. The model must not be mirrored.
        /// </summary>
        public static void KeepBodyOnFloor(Animator model, float floor)
        {
            var hips = model.GetBoneTransform(HumanBodyBones.Hips);
            float raised = 0f;
            for (int n = 0; n < 4 && raised < MaxRaise; n++)
            {
                float deep = Mathf.Max(HipsRound - (hips.position.y - floor),
                    KneeRound - (Mathf.Min(Bone(model, HumanBodyBones.LeftLowerLeg).y, Bone(model, HumanBodyBones.RightLowerLeg).y) - floor));
                if (deep < 0.002f) break;
                deep = Mathf.Min(deep, MaxRaise - raised);
                raised += deep;
                Vector3 leftFoot = Bone(model, HumanBodyBones.LeftFoot), rightFoot = Bone(model, HumanBodyBones.RightFoot);
                Vector3 leftHand = Bone(model, HumanBodyBones.LeftHand), rightHand = Bone(model, HumanBodyBones.RightHand);
                hips.position += Vector3.up * deep;
                Reach(model, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, leftFoot);
                Reach(model, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, rightFoot);
                Reach(model, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, leftHand);
                Reach(model, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, rightHand);
            }
            RaiseHand(model, floor, LeftFingers, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm);
            RaiseHand(model, floor, RightFingers, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm);
        }

        static void RaiseHand(Animator model, float floor, HumanBodyBones[] fingers, HumanBodyBones upper, HumanBodyBones lower)
        {
            float low = float.MaxValue;
            foreach (var finger in fingers)
            {
                var bone = model.GetBoneTransform(finger);
                if (bone != null) low = Mathf.Min(low, bone.position.y);
            }
            float deep = floor + FingerRound - low;
            if (deep > 0f) Reach(model, upper, lower, fingers[0], Bone(model, fingers[0]) + Vector3.up * deep);
        }

        /// <summary>Puts the end of a limb somewhere and leaves it turned the way it is.</summary>
        static void Reach(Animator model, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, Vector3 to)
        {
            var bone = model.GetBoneTransform(end);
            var turn = bone.rotation;
            ContactCorrection.TwoBone(model.GetBoneTransform(upper), model.GetBoneTransform(lower), bone, to);
            bone.rotation = turn;
        }

        /// <summary>The end of the toes, in the world.</summary>
        public static Vector3 ToeTip(Transform toes, bool left) => toes.TransformPoint(Mirror(ToeSole[0], left));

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

        /// <summary>Head, trunk and thighs of a posed fighter as rounded shapes around its bones.</summary>
        public struct Shape
        {
            Vector3 _hips, _chest, _neck, _head, _armL, _armR, _legL, _legR, _kneeL, _kneeR;

            public static Shape Of(Animator model)
            {
                var chest = model.GetBoneTransform(HumanBodyBones.UpperChest);
                if (chest == null) chest = model.GetBoneTransform(HumanBodyBones.Chest);
                return new Shape
                {
                    _hips = Bone(model, HumanBodyBones.Hips), _chest = chest.position,
                    _neck = Bone(model, HumanBodyBones.Neck), _head = Bone(model, HumanBodyBones.Head),
                    _armL = Bone(model, HumanBodyBones.LeftUpperArm), _armR = Bone(model, HumanBodyBones.RightUpperArm),
                    _legL = Bone(model, HumanBodyBones.LeftUpperLeg), _legR = Bone(model, HumanBodyBones.RightUpperLeg),
                    _kneeL = Bone(model, HumanBodyBones.LeftLowerLeg), _kneeR = Bone(model, HumanBodyBones.RightLowerLeg),
                };
            }

            public Shape Through(in Matrix4x4 m) => new Shape
            {
                _hips = m.MultiplyPoint3x4(_hips), _chest = m.MultiplyPoint3x4(_chest), _neck = m.MultiplyPoint3x4(_neck), _head = m.MultiplyPoint3x4(_head),
                _armL = m.MultiplyPoint3x4(_armL), _armR = m.MultiplyPoint3x4(_armR), _legL = m.MultiplyPoint3x4(_legL), _legR = m.MultiplyPoint3x4(_legR),
                _kneeL = m.MultiplyPoint3x4(_kneeL), _kneeR = m.MultiplyPoint3x4(_kneeR),
            };

            Vector3 Across => (_armR - _armL).normalized;
            public Vector3 HeadMiddle => _head + (_head - _neck).normalized * HeadUp;

            /// <summary>The way out of the head for something <paramref name="round"/> thick at <paramref name="p"/>, or zero outside it.</summary>
            public Vector3 OutOfHead(Vector3 p, float round) => OutsideHead(p, HeadMiddle, (_head - _neck).normalized, Across, round);

            public Vector3 OutOfTrunk(Vector3 p, float round) => Longer(
                Outside(p, _hips, _chest, (_legR - _legL).normalized, Across, round), Outside(p, _chest, _neck, Across, Across, round));

            public Vector3 OutOfThighs(Vector3 p, float round) => Longer(OutsideThigh(p, _legL, _kneeL, round), OutsideThigh(p, _legR, _kneeR, round));

            public Vector3 Out(Vector3 p, float round) => Longer(Longer(OutOfTrunk(p, round), OutOfHead(p, round)), OutOfThighs(p, round));

            static Vector3 Longer(Vector3 a, Vector3 b) => b.sqrMagnitude > a.sqrMagnitude ? b : a;

            /// <summary>Two spots on the front of the ribs, either side of the breastbone, <paramref name="off"/> above the skin; nearer the left arm first.</summary>
            public void Ribs(Vector3 facing, float off, out Vector3 a, out Vector3 b)
            {
                Vector3 up = (_neck - _chest).normalized, right = Vector3.ProjectOnPlane(Across, up).normalized, front = Vector3.Cross(right, up);
                if (Vector3.Dot(front, facing) < 0f) front = -front;
                const float wide = 0.6f; // of the half width
                float deep = Mathf.Sqrt(1f - wide * wide);
                Vector3 middle = Vector3.Lerp(_hips, _chest, 0.92f) + front * (deep * (TrunkDeep + off));
                a = middle - right * (wide * (TrunkWide + off));
                b = middle + right * (wide * (TrunkWide + off));
            }
        }

        /// <summary>Moves hands and forearms that are inside the fighter's own head, trunk or thighs out to the skin.</summary>
        public static void KeepArmsOutside(Animator model) => KeepArmsOutside(model, Shape.Of(model), 1f);

        /// <summary>
        /// Moves hands and forearms that are inside <paramref name="body"/> out to its skin, by <paramref name="weight"/>. A
        /// striking arm (<paramref name="keepLeft"/>, <paramref name="keepRight"/>) stays where it is. The model must not be mirrored.
        /// </summary>
        public static void KeepArmsOutside(Animator model, in Shape body, float weight, bool keepLeft = false, bool keepRight = false)
        {
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if (left ? keepLeft : keepRight) continue;
                var upper = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var knuckles = model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                if (knuckles == null) continue;

                Vector3 moved = Vector3.zero;
                Vector3 wrist = hand.position, fist = knuckles.position, elbow = lower.position;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 most = body.Out(fist + moved, FistRound - Press);
                    Vector3 push = body.Out(wrist + moved, WristRound - Press);
                    if (push.sqrMagnitude > most.sqrMagnitude) most = push;
                    push = body.Out(Vector3.Lerp(elbow, wrist + moved, 0.6f), ForearmRound - Press) / 0.8f;
                    if (push.sqrMagnitude > most.sqrMagnitude) most = push;
                    if (most.sqrMagnitude < 1e-7f) break;
                    moved += most;
                }
                moved = Vector3.ClampMagnitude(moved, MaxClear) * weight;
                if (moved.sqrMagnitude < 1e-7f) continue;
                ContactCorrection.TwoBone(upper, lower, hand, wrist + moved);
            }
        }

        /// <summary>How deep the hands and forearms are inside the fighter's own head, trunk and thighs, in metres; left and right.</summary>
        public static Vector2 ArmsInside(Animator model)
        {
            var body = Shape.Of(model);
            float Side(HumanBodyBones elbow, HumanBodyBones hand, HumanBodyBones knuckles)
            {
                Vector3 e = Bone(model, elbow), w = Bone(model, hand);
                return Mathf.Max(body.Out(Bone(model, knuckles), FistRound).magnitude, body.Out(w, WristRound).magnitude, body.Out(Vector3.Lerp(e, w, 0.6f), ForearmRound).magnitude);
            }
            return new Vector2(Side(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal),
                Side(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal));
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
