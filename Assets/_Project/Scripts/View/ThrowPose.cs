using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only pairing of a throw. The sim holds both fighters where the grab connected and puts the victim
    /// down when the hold ends; here the victim is drawn at the distance the two clips were keyed for, carried behind the
    /// thrower by a back throw, and handed back to the sim position by the end. The thrower's hands stay on the victim
    /// until the release, the victim's cling to the thrower's forearms, and no arm goes through the other fighter. Worked out from the two sim states only.
    /// </summary>
    public static class ThrowPose
    {
        /// <summary>Metres between the fighters while both still stand in the hold.</summary>
        public const float HoldDistance = 0.72f;
        /// <summary>Frames the victim is pulled into the grip over.</summary>
        public const int PullFrames = 4;
        /// <summary>Frames of the hold: the victim leaves the hands, and is on the sim position again.</summary>
        public const int ReleaseFrame = 21, SettleFrame = 28;
        /// <summary>A back throw lets go once the victim is past the thrower's head and on the way down.</summary>
        public const int BackReleaseFrame = 20;
        /// <summary>A back throw carries the victim past the thrower between these frames.</summary>
        const int TurnFrom = 8, TurnTo = 26;
        /// <summary>A tech: frames over which the pose of the grab goes over into it, and the frames between which the palms part again.</summary>
        const int TechEase = 6, PartFrom = 7, PartTo = 13;
        /// <summary>Furthest a palm of a tech moves from where the clip has it, in metres.</summary>
        const float MaxReach = 0.35f;
        /// <summary>Middle of a gripping palm above the cloth, in metres; and of the victim's hand off the middle of the forearm it clings to.</summary>
        const float PalmThick = 0.035f, ForearmGrip = 0.065f;
        /// <summary>Frames over which the victim's own hands let go of the thrower's forearms before the release.</summary>
        const int ClingFade = 5;
        /// <summary>From this frame on the victim is off its feet and hangs from the hands.</summary>
        const int LiftFrom = 6, LiftTo = 9;

        public static void Apply(FighterView thrower, in FighterState f, FighterView victim, in FighterState v)
        {
            if (thrower.Model == null || victim.Model == null) return;
            if (f.ActionId == ActionId.ThrowTech && v.ActionId == ActionId.ThrowTech) { Slap(thrower, f, v); return; }
            if (f.ActionId != ActionId.ThrowHold) return;
            if (v.ActionId == ActionId.Knockdown || v.ActionId == ActionId.KO)
            {
                victim.transform.position += new Vector3(Clear(f, v) * f.Facing, 0f, 0f);
                return;
            }
            if (v.ActionId != ActionId.Thrown) return;

            int frame = v.ActionFrame;
            bool back = (v.Flags & FighterFlags.ThrowIsBack) != 0;
            int release = back ? BackReleaseFrame : ReleaseFrame;
            victim.transform.position += new Vector3(Offset(f, v, frame, back), 0f, 0f);

            // Carried: what the arms cannot reach is made up by the body in the hands, and given back on the way to the floor.
            float carried = 1f - Smooth((frame - release) / (float)(SettleFrame - release));
            Vector3 facing = -Vector3.right * f.Facing;
            if (carried > 0f)
            {
                Vector3 pull = Missing(thrower, victim, facing) * carried;
                pull.z = 0f;
                pull.y *= Smooth((frame - LiftFrom) / (float)(LiftTo - LiftFrom));
                victim.transform.position += pull * Mathf.Clamp01((frame + 1) / (float)PullFrames);
                KeepApart(thrower, victim, carried * Mathf.Clamp01((frame + 1) / (float)PullFrames), Smooth((frame - LiftFrom) / (float)(LiftTo - LiftFrom)));
            }

            float hold = HoldShare(v);
            if (!back) KeepFeetOut(victim, thrower, f.Facing, facing, hold, frame);
            if (hold > 0f) Grip(thrower, victim, facing, hold);
            KeepOut(thrower, victim, carried);
            float cling = Smooth((frame + 1) / 7f) * (1f - Smooth((frame - (release - ClingFade)) / (float)ClingFade));
            if (cling > 0f) Cling(victim, thrower, cling);
            KeepOut(victim, thrower, carried);
        }

        /// <summary>Half the thickness of an ankle, of the ball of the foot and of the toes, and the furthest a leg is moved, in metres.</summary>
        const float AnkleRound = 0.09f, BallRound = 0.07f, ToeRound = 0.04f, MaxLegMove = 0.35f;
        /// <summary>Furthest a held body tilts in one step, in radians.</summary>
        const float MaxTilt = 0.2f;
        /// <summary>Frames after the release over which the tilt goes over into plain distance.</summary>
        const int TiltFrames = 8;

        /// <summary>
        /// Swings the feet of a victim falling forwards in front of the thrower's hips and thighs instead of through them; what a
        /// straight leg cannot give, the body does: it tilts about the hands while they <paramref name="hold"/> it and moves away
        /// once it is free. For as long as the victim is in the air: the feet are clear again before it lands.
        /// </summary>
        static void KeepFeetOut(FighterView victim, FighterView thrower, int facing, Vector3 front, float hold, int frame)
        {
            SwingFeetOut(victim, thrower, facing);
            var body = BodyClearance.Shape.Of(thrower.Model);
            float Left() => Mathf.Max(FootInside(victim.Model, body, true, facing), FootInside(victim.Model, body, false, facing));
            // the tilt outlasts the grip, or the feet would whip back on the frame it opens
            float tilt = Mathf.Max(hold, 1f - Smooth((float)(frame - ReleaseFrame) / TiltFrames));
            for (int i = 0; i < 3 && tilt > 0f; i++)
            {
                float left = Left();
                if (left < 0.002f) break;
                GripPoints(thrower.Model, victim.Model, front, out var a, out var b);
                Vector3 pivot = (a + b) * 0.5f;
                Vector3 feet = (victim.Model.GetBoneTransform(HumanBodyBones.LeftFoot).position + victim.Model.GetBoneTransform(HumanBodyBones.RightFoot).position) * 0.5f;
                // the turn that carries the feet along the facing: up or down does not matter, the sign follows where they are
                float arm = pivot.y - feet.y;
                if (Mathf.Abs(arm) < 0.3f) break;
                float angle = Mathf.Clamp(left / arm, -MaxTilt, MaxTilt) * facing * Mathf.Rad2Deg * tilt;
                victim.transform.RotateAround(pivot, Vector3.forward, angle);
            }
            if (hold < 1f) victim.transform.position += new Vector3(Left() * (1f - hold) * facing, 0f, 0f);
        }

        /// <summary>How far along the thrower's facing a foot has to go to be out of the thrower's body, in metres.</summary>
        static float FootInside(Animator victim, in BodyClearance.Shape body, bool left, int facing)
        {
            Vector3 ankle = victim.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
            var toes = victim.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            Vector3 ball = toes.position, tip = BodyClearance.ToeTip(toes, left);
            float move = 0f;
            for (int n = 0; n < 16 && move < MaxLegMove; n++)
            {
                Vector3 on = new Vector3(move * facing, 0f, 0f);
                float deep = Mathf.Max(body.Out(ankle + on, AnkleRound).magnitude, body.Out(ball + on, BallRound).magnitude, body.Out(tip + on, ToeRound).magnitude);
                if (deep < 0.002f) break;
                move += deep;
            }
            return Mathf.Min(move, MaxLegMove);
        }

        static void SwingFeetOut(FighterView victim, FighterView thrower, int facing)
        {
            var body = BodyClearance.Shape.Of(thrower.Model);
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                Vector3 ankle = victim.Model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                float move = FootInside(victim.Model, body, left, facing);
                if (move <= 0f) continue;
                var at = Unmirror(victim, out var scale).MultiplyPoint3x4(ankle + new Vector3(move * facing, 0f, 0f));
                var foot = victim.Model.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var turn = foot.rotation;
                ContactCorrection.TwoBone(victim.Model.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                    victim.Model.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot, at);
                foot.rotation = turn;
                victim.transform.localScale = scale;
            }
        }

        /// <summary>How firmly the thrower's hands hold a thrown fighter at this frame: 1 from the grab to the release.</summary>
        public static float HoldShare(in FighterState v)
        {
            bool back = (v.Flags & FighterFlags.ThrowIsBack) != 0;
            float hold = 1f - Mathf.Clamp01((v.ActionFrame - (back ? BackReleaseFrame : ReleaseFrame)) / 3f);
            return hold * Mathf.Clamp01((v.ActionFrame + 1) / 2f);
        }

        /// <summary>How far from its sim position the victim is drawn, in metres along world X.</summary>
        public static float Offset(in FighterState f, in FighterState v, int frame, bool back)
        {
            float apart = SimSpace.ToMeters(v.X - f.X) * f.Facing;
            float held = HoldDistance;
            // the sim puts a back-thrown victim down behind the thrower, clear of the legs
            float behind = -HoldDistance - SimSpace.ToMeters(Throws.BackThrowClearance);
            float end = back ? behind : apart + FallClear;
            if (back) held = Mathf.Lerp(HoldDistance, behind, Smooth((frame - TurnFrom) / (float)(TurnTo - TurnFrom)));
            float pull = Smooth(frame / (float)PullFrames);
            int from = back ? ReleaseFrame : ReleaseFrame - 4; // a forward throw already pushes away before it lets go
            float settle = Smooth((frame - from) / (float)(SettleFrame - from));
            float drawn = Mathf.Lerp(Mathf.Lerp(apart, held, pull), end, settle);
            return (drawn - apart) * f.Facing;
        }

        /// <summary>
        /// A forward throw puts the victim down this much further away, so that the legs fall clear of the thrower's, and
        /// gives it back while they slide on the floor.
        /// </summary>
        const float FallClear = 0.55f;
        const int FallClearFrames = 26;

        static float Clear(in FighterState f, in FighterState v)
        {
            if ((v.X - f.X) * f.Facing <= 0) return 0f; // a back throw
            return FallClear * (1f - Smooth(v.ActionFrame / (float)FallClearFrames));
        }

        /// <summary>Middle of a head to its skin, in metres.</summary>
        const float HeadRound = 0.12f;

        /// <summary>Moves the victim off the thrower's head, and the victim's head off the thrower; up and down only once lifted.</summary>
        static void KeepApart(FighterView thrower, FighterView victim, float weight, float lifted)
        {
            var own = BodyClearance.Shape.Of(thrower.Model);
            Vector3 moved = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                var shift = Matrix4x4.Translate(moved);
                var other = BodyClearance.Shape.Of(victim.Model).Through(shift);
                Vector3 way = -other.OutOfTrunk(own.HeadMiddle, HeadRound) - other.OutOfHead(own.HeadMiddle, HeadRound) + own.OutOfTrunk(other.HeadMiddle, HeadRound);
                way.z = 0f;
                way.y *= lifted;
                if (way.sqrMagnitude < 1e-6f) break;
                moved += way;
            }
            victim.transform.position += Vector3.ClampMagnitude(moved, 0.45f) * weight;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The two spots the hands hold: the cloth over the ribs, either side of the breastbone, for the left and the right
        /// hand; each takes the nearer one. <paramref name="facing"/> is the way the victim faced when grabbed.
        /// </summary>
        public static void GripPoints(Animator thrower, Animator victim, Vector3 facing, out Vector3 left, out Vector3 right)
        {
            // the body turns over in the air, and its front with it
            Vector3 up = victim.GetBoneTransform(HumanBodyBones.Neck).position - victim.GetBoneTransform(HumanBodyBones.Hips).position;
            Vector3 front = Quaternion.FromToRotation(Vector3.up, Vector3.ProjectOnPlane(up, Vector3.forward).normalized) * facing;
            BodyClearance.Shape.Of(victim).Ribs(front, PalmThick, out var a, out var b);
            Vector3 l = thrower.GetBoneTransform(HumanBodyBones.LeftUpperArm).position, r = thrower.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
            bool swap = (l - b).sqrMagnitude + (r - a).sqrMagnitude < (l - a).sqrMagnitude + (r - b).sqrMagnitude;
            left = swap ? b : a;
            right = swap ? a : b;
        }

        /// <summary>How far the grip is beyond the reach of the thrower's arms, as the move that brings the victim into the hands.</summary>
        static Vector3 Missing(FighterView thrower, FighterView victim, Vector3 facing)
        {
            GripPoints(thrower.Model, victim.Model, facing, out var left, out var right);
            return (Beyond(thrower.Model, true, left) + Beyond(thrower.Model, false, right)) * 0.5f;
        }

        static Vector3 Beyond(Animator model, bool left, Vector3 at)
        {
            Vector3 shoulder = model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
            Vector3 elbow = model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
            Vector3 wrist = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
            Vector3 to = at - (PalmOf(model, left) - wrist) - shoulder;
            float reach = (Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, wrist)) * 0.97f;
            return to.magnitude > reach ? to.normalized * (reach - to.magnitude) : Vector3.zero;
        }

        static void Grip(FighterView thrower, FighterView victim, Vector3 facing, float weight)
        {
            GripPoints(thrower.Model, victim.Model, facing, out var left, out var right);
            Take(thrower, true, left, weight, 1f);
            Take(thrower, false, right, weight, 1f);
        }

        /// <summary>The victim's hands cling to the outside of the thrower's forearms instead of hanging in the thrower's face.</summary>
        static void Cling(FighterView victim, FighterView thrower, float weight)
        {
            var spots = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                var elbow = thrower.Model.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
                var wrist = thrower.Model.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
                var other = thrower.Model.GetBoneTransform(i == 0 ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm).position;
                Vector3 outward = Vector3.ProjectOnPlane(elbow - other, wrist - elbow).normalized;
                spots[i] = Vector3.Lerp(elbow, wrist, 0.6f) + outward * ForearmGrip;
            }
            var left = victim.Model.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            var right = victim.Model.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
            bool swap = (left - spots[1]).sqrMagnitude + (right - spots[0]).sqrMagnitude < (left - spots[0]).sqrMagnitude + (right - spots[1]).sqrMagnitude;
            Take(victim, true, spots[swap ? 1 : 0], weight, 1f);
            Take(victim, false, spots[swap ? 0 : 1], weight, 1f);
        }

        /// <summary>Keeps the arms of one fighter out of the other's head and body.</summary>
        static void KeepOut(FighterView view, FighterView other, float weight)
        {
            if (weight <= 0f) return;
            var body = BodyClearance.Shape.Of(other.Model);
            var toSolve = Unmirror(view, out var scale);
            BodyClearance.KeepArmsOutside(view.Model, body.Through(toSolve), weight);
            view.transform.localScale = scale;
        }

        /// <summary>
        /// Limbs are solved with the mirroring of a left-facing fighter switched off. Returns the way from the drawn world to
        /// that one; the caller puts <paramref name="scale"/> back.
        /// </summary>
        static Matrix4x4 Unmirror(FighterView view, out Vector3 scale)
        {
            var t = view.transform;
            var toLocal = t.worldToLocalMatrix;
            scale = t.localScale;
            t.localScale = new Vector3(Mathf.Abs(scale.x), scale.y, scale.z);
            return t.localToWorldMatrix * toLocal;
        }

        /// <summary>Brings a palm to a spot in the drawn world, at most <paramref name="most"/> away from where the clip has it.</summary>
        static void Take(FighterView view, bool left, Vector3 at, float weight, float most)
        {
            at = Unmirror(view, out var scale).MultiplyPoint3x4(at);
            var model = view.Model;
            var end = model.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 move = Vector3.ClampMagnitude(at - PalmOf(model, left), most) * weight;
            var turn = end.rotation;
            ContactCorrection.TwoBone(model.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
                model.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), end, end.position + move);
            end.rotation = turn;
            view.transform.localScale = scale;
        }

        /// <summary>Where a picture showed a fighter: the feet, and both palms.</summary>
        public struct Shown
        {
            public bool Valid;
            public Vector3 Body, Left, Right;
        }

        /// <summary>Remembers the picture just drawn, for a tech to start from.</summary>
        public static Shown Remember(FighterView view) =>
            new Shown { Valid = true, Body = view.transform.position, Left = PalmOf(view.Model, true), Right = PalmOf(view.Model, false) };

        /// <summary>
        /// A tech: both fighters come out of the grip as the last picture showed it, over a few frames instead of the one
        /// the sim pushes them apart in; the palms meet half way and part again.
        /// </summary>
        static void Slap(FighterView view, in FighterState f, in FighterState other)
        {
            float half = SimSpace.ToMeters(other.X - f.X) * f.Facing * 0.5f;
            if (half <= 0f) return;
            Vector3 at = SimSpace.ToWorld(f.X, f.Y);
            float into = view.BeforeTech.Valid ? Smooth(f.ActionFrame / (float)TechEase) : 1f;
            view.transform.position = Vector3.Lerp(view.BeforeTech.Body, view.transform.position, into);
            float meet = 1f - Smooth((f.ActionFrame - PartFrom) / (float)(PartTo - PartFrom));
            for (int i = 0; i < 2; i++)
            {
                var knuckles = view.Model.GetBoneTransform(i == 0 ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                float ahead = (knuckles.position.x - at.x) * f.Facing;
                float move = half - ahead;
                if (move > 0f) move = Mathf.Min(move, MaxReach) * meet * (1f - Smooth((move - MaxReach) / MaxReach));
                Vector3 palm = PalmOf(view.Model, i == 0) + new Vector3(Mathf.Max(move, -MaxReach) * f.Facing, 0f, 0f);
                Take(view, i == 0, Vector3.Lerp(i == 0 ? view.BeforeTech.Left : view.BeforeTech.Right, palm, into), 1f, 1f);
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
