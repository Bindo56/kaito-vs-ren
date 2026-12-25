using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only: keeps somebody who falls, lies, kneels or gets up on top of the floor, with skin and clothes as they
    /// are drawn. The falls are shared between bodies, and a coat or a head of hair needs more room than a bare back. Lifts the
    /// hips, then rolls up the back, then the neck, then the elbows and hands, each only by what is still under the floor;
    /// hands and feet stay where they are. The result depends on nothing but the pose.
    /// </summary>
    public sealed class FloorContact
    {
        /// <summary>An outer point of skin or clothes: the body part it belongs to, and where it is on each bone that carries it.</summary>
        [Serializable]
        public struct SkinPoint
        {
            public HumanBodyBones bone;
            public Hold[] holds;
        }

        [Serializable]
        public struct Hold
        {
            public HumanBodyBones bone;
            public Vector3 at;
            public float share;
        }

        /// <summary>How far a body presses into the floor it rests on, in metres.</summary>
        const float Press = 0.008f;
        /// <summary>Furthest the hips are lifted in metres, and the back and the neck rolled up in degrees.</summary>
        const float MaxLift = 0.15f, MaxBack = 20f, MaxNeck = 30f;

        struct Point
        {
            public Transform[] Bones;
            public Hold[] Holds;

            public Vector3 World
            {
                get
                {
                    Vector3 sum = Vector3.zero;
                    for (int i = 0; i < Holds.Length; i++) sum += Bones[i].TransformPoint(Holds[i].at) * Holds[i].share;
                    return sum;
                }
            }
        }

        enum Part { Seat, Back, Head, LeftArm, RightArm, LeftHand, RightHand, Count }

        readonly Animator _model;
        readonly Point[][] _parts;

        public FloorContact(Animator model, SkinPoint[] skin)
        {
            _model = model;
            var parts = new List<Point>[(int)Part.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = new List<Point>();
            foreach (var p in skin)
            {
                var part = PartOf(p.bone);
                var bones = Array.ConvertAll(p.holds, h => model.GetBoneTransform(h.bone));
                if (part == Part.Count || Array.IndexOf(bones, null) >= 0) continue;
                parts[(int)part].Add(new Point { Bones = bones, Holds = p.holds });
            }
            _parts = new Point[parts.Length][];
            for (int i = 0; i < parts.Length; i++) _parts[i] = parts[i].ToArray();
        }

        static Part PartOf(HumanBodyBones bone)
        {
            switch (bone)
            {
                case HumanBodyBones.Hips: case HumanBodyBones.Spine:
                case HumanBodyBones.LeftUpperLeg: case HumanBodyBones.RightUpperLeg:
                case HumanBodyBones.LeftLowerLeg: case HumanBodyBones.RightLowerLeg: return Part.Seat;
                case HumanBodyBones.Chest: case HumanBodyBones.UpperChest:
                case HumanBodyBones.LeftShoulder: case HumanBodyBones.RightShoulder: return Part.Back;
                case HumanBodyBones.Neck: case HumanBodyBones.Head: return Part.Head;
                case HumanBodyBones.LeftUpperArm: case HumanBodyBones.LeftLowerArm: return Part.LeftArm;
                case HumanBodyBones.RightUpperArm: case HumanBodyBones.RightLowerArm: return Part.RightArm;
                case HumanBodyBones.LeftHand: return Part.LeftHand;
                case HumanBodyBones.RightHand: return Part.RightHand;
                // feet and toes have the sole of BodyClearance
                case HumanBodyBones.LeftFoot: case HumanBodyBones.RightFoot: case HumanBodyBones.LeftToes: case HumanBodyBones.RightToes: return Part.Count;
            }
            if (bone >= HumanBodyBones.LeftThumbProximal && bone <= HumanBodyBones.LeftLittleDistal) return Part.LeftHand;
            if (bone >= HumanBodyBones.RightThumbProximal && bone <= HumanBodyBones.RightLittleDistal) return Part.RightHand;
            return Part.Count;
        }

        /// <summary>Raises what is under the floor at this height. The model must not be mirrored.</summary>
        public void Apply(float floor)
        {
            floor -= Press;
            float lifted = 0f;
            for (int n = 0; n < 5 && lifted < MaxLift; n++)
            {
                float deep = floor - Lowest(Part.Seat).y;
                if (deep < 0.001f) break;
                deep = Mathf.Min(deep, MaxLift - lifted);
                lifted += deep;
                var ends = new Ends(_model, true);
                _model.GetBoneTransform(HumanBodyBones.Hips).position += Vector3.up * deep;
                ends.PutBack(_model);
            }
            RollUp(Part.Back, HumanBodyBones.Spine, floor, MaxBack);
            RollUp(Part.Head, HumanBodyBones.Neck, floor, MaxNeck);
            RaiseElbow(Part.LeftArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, floor);
            RaiseElbow(Part.RightArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, floor);
            RaiseHand(Part.LeftHand, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, floor);
            RaiseHand(Part.RightHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, floor);
        }

        Vector3 Lowest(Part part)
        {
            var low = new Vector3(0f, float.MaxValue, 0f);
            foreach (var p in _parts[(int)part])
            {
                Vector3 at = p.World;
                if (at.y < low.y) low = at;
            }
            return low;
        }

        /// <summary>Turns a joint of the trunk until what comes after it is out of the floor; the hands stay.</summary>
        void RollUp(Part part, HumanBodyBones joint, float floor, float most)
        {
            var bone = _model.GetBoneTransform(joint);
            float rolled = 0f;
            for (int n = 0; n < 5 && rolled < most; n++)
            {
                Vector3 low = Lowest(part), away = low - bone.position;
                float reach = new Vector2(away.x, away.z).magnitude, deep = floor - low.y;
                if (deep < 0.001f || reach < 0.03f) break;
                float turn = Mathf.Min(Mathf.Atan2(deep, reach) * Mathf.Rad2Deg, most - rolled);
                rolled += turn;
                var ends = new Ends(_model, false);
                bone.rotation = Quaternion.AngleAxis(turn, Vector3.Cross(away, Vector3.up).normalized) * bone.rotation;
                ends.PutBack(_model);
            }
        }

        void RaiseElbow(Part part, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, float floor)
        {
            var arm = _model.GetBoneTransform(upper);
            for (int n = 0; n < 4; n++)
            {
                float deep = floor - Lowest(part).y;
                if (deep < 0.001f) break;
                Vector3 wrist = _model.GetBoneTransform(hand).position, away = _model.GetBoneTransform(lower).position - arm.position;
                float reach = new Vector2(away.x, away.z).magnitude;
                if (reach < 0.03f) break;
                arm.rotation = Quaternion.AngleAxis(Mathf.Atan2(deep, reach) * Mathf.Rad2Deg, Vector3.Cross(away, Vector3.up).normalized) * arm.rotation;
                Ends.Reach(_model, upper, lower, hand, wrist);
            }
        }

        void RaiseHand(Part part, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, float floor)
        {
            float deep = floor - Lowest(part).y;
            if (deep > 0f) Ends.Reach(_model, upper, lower, hand, _model.GetBoneTransform(hand).position + Vector3.up * deep);
        }

        /// <summary>Where hands and feet are, to put them back there after the body between them has moved.</summary>
        readonly struct Ends
        {
            readonly Vector3 _leftHand, _rightHand, _leftFoot, _rightFoot;
            readonly Quaternion _leftTurn, _rightTurn;
            readonly bool _feet;

            public Ends(Animator model, bool feet)
            {
                Transform left = model.GetBoneTransform(HumanBodyBones.LeftHand), right = model.GetBoneTransform(HumanBodyBones.RightHand);
                _leftHand = left.position; _leftTurn = left.rotation;
                _rightHand = right.position; _rightTurn = right.rotation;
                _leftFoot = model.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                _rightFoot = model.GetBoneTransform(HumanBodyBones.RightFoot).position;
                _feet = feet;
            }

            public void PutBack(Animator model)
            {
                if (_feet)
                {
                    Reach(model, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, _leftFoot);
                    Reach(model, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, _rightFoot);
                }
                Reach(model, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, _leftHand, _leftTurn);
                Reach(model, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, _rightHand, _rightTurn);
            }

            /// <summary>Puts the end of a limb somewhere and leaves it turned the way it is.</summary>
            public static void Reach(Animator model, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, Vector3 to) =>
                Reach(model, upper, lower, end, to, model.GetBoneTransform(end).rotation);

            static void Reach(Animator model, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, Vector3 to, Quaternion turn)
            {
                var bone = model.GetBoneTransform(end);
                ContactCorrection.TwoBone(model.GetBoneTransform(upper), model.GetBoneTransform(lower), bone, to);
                bone.rotation = turn;
            }
        }
    }
}
