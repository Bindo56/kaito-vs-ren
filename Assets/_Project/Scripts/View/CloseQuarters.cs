using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only: keeps the free limbs of two fighters who stand close out of each other's picture. Each keeps the
    /// guarding fists on their own side of the middle; the loose arms of a struck fighter stay in front of the attacker's face and
    /// chest, and the feet of a launched one in front of the attacker's face, chest and guard. Limbs that strike, block or
    /// grip are left alone. Every limb is drawn in by an amount that changes by a few centimetres a frame at the most, so
    /// nothing pops when a fighter walks in, attacks or gets up.
    /// The pull a limb needs comes from the poses alone; only how much of it is on screen is remembered by the view.
    /// </summary>
    internal sealed class CloseQuarters
    {
        /// <summary>Knuckles to the front of a fist, and the space left between two front fists, in metres.</summary>
        const float FistAhead = 0.06f, Between = 0.08f;
        /// <summary>However close the opponent is, the fists stay this far ahead of the middle of the body, in metres.</summary>
        const float NearestFist = 0.24f;
        /// <summary>Over how many metres before the limit a limb already starts to give way.</summary>
        const float Soft = 0.04f;
        /// <summary>Furthest a hand and a foot are drawn in, in metres.</summary>
        const float MostArm = 0.45f, MostLeg = 0.5f;
        /// <summary>How fast a limb is drawn in and let out again, and how fast an arm that strikes is let go of, in metres a frame.</summary>
        const float DrawIn = 0.05f, LetOut = 0.04f, Release = 0.12f;
        /// <summary>How far a hand drops for every metre it is drawn in, so that the chin stays in view.</summary>
        const float LeadDrop = 0.4f, RearDrop = 0.7f;
        /// <summary>Middle of the foot to the end of the toes; how thick a head with its hair, a trunk and a fist are, from the middle, in metres.</summary>
        const float ToesAhead = 0.13f, HeadRound = 0.17f, TrunkRound = 0.19f, FistRound = 0.1f;
        /// <summary>How much further ahead an attacker's head may still go in the freeze of a punch, in metres.</summary>
        const float LeaningIn = 0.08f;
        /// <summary>A limb this far above or below something passes it, and over the length after that the limit lets go, in metres.</summary>
        const float Beside = 0.06f, LettingGo = 0.16f;
        /// <summary>Heads lower than the first height belong to somebody on the floor; from the second on they are up again, in metres.</summary>
        const float Down = 0.7f, Up = 1.05f;
        /// <summary>Frames between two pictures after which the pull starts afresh.</summary>
        const int Lost = 12;

        // hands, then feet; left before right
        readonly float[] _shown = new float[4], _wanted = new float[4], _rate = new float[4];
        int _frame = -1;
        short _action, _actionFrame;

        /// <summary>How far the left and right hand and the left and right foot are drawn in, in metres.</summary>
        public float Shown(int limb) => _shown[limb];

        /// <summary>Works out this frame's pull from both poses, before either is changed.</summary>
        public void Measure(FighterView view, in FighterState f, CharacterTable table, FighterView other, in FighterState o, in GameState s)
        {
            var id = f.ActionId;
            bool struck = id == ActionId.Hitstun || id == ActionId.CrouchHitstun || id == ActionId.AirHit || id == ActionId.KO && f.Airborne;
            bool ahead = (o.X - f.X) * f.Facing > 0;
            for (int i = 0; i < 4; i++) { _wanted[i] = 0f; _rate[i] = Release; }
            if (ahead && struck) MeasureStruck(view, f, other, o);
            else if (ahead) MeasureGuard(view, f, table, other);

            bool fresh = f.Action != _action || f.ActionFrame < _actionFrame;
            int passed = _frame < 0 ? -1 : s.Frame - _frame;
            // a blow throws the limbs about anyway: they are where they belong from its first frame on
            bool snap = passed < 0 || passed > Lost || fresh && id.IsReaction() && id != ActionId.Knockdown;
            float frames = f.Hitstop > 0 || s.SuperFreeze > 0 ? 0f : passed;
            for (int i = 0; i < 4; i++)
                _shown[i] = snap ? _wanted[i] : Mathf.MoveTowards(_shown[i], _wanted[i], (_wanted[i] > _shown[i] ? DrawIn : _rate[i]) * frames);
            _frame = s.Frame;
            _action = f.Action;
            _actionFrame = f.ActionFrame;
        }

        /// <summary>The fists of somebody on guard, or the free ones of an attacker, stay on this side of the middle.</summary>
        void MeasureGuard(FighterView view, in FighterState f, CharacterTable table, FighterView other)
        {
            var id = f.ActionId;
            bool left = true, right = true;
            if (f.InMove)
            {
                var limb = view.ContactLimb;
                bool over = table.IsMove(f.Action) && f.ActionFrame > table.MoveFor(f.Action).Startup + table.MoveFor(f.Action).Active + ContactCorrection.ReleaseFrames;
                if (limb == FighterAnimationSet.ContactLimb.None || limb == FighterAnimationSet.ContactLimb.BothHands) return;
                left = over || limb != FighterAnimationSet.ContactLimb.LeftHand;
                right = over || limb != FighterAnimationSet.ContactLimb.RightHand;
            }
            else if (!(id.IsNeutral() || id == ActionId.PreJump || id == ActionId.Jump || id == ActionId.Landing || id == ActionId.DashForward || id == ActionId.DashBack ||
                       id == ActionId.Knockdown)) return;

            float level = Mathf.Abs(view.transform.position.y - other.transform.position.y);
            float share = Standing(view) * Standing(other) * (1f - Smooth((level - 0.4f) / 0.5f));
            if (share <= 0f) return;
            float middle = Mathf.Abs(other.transform.position.x - view.transform.position.x) * 0.5f;
            float limit = Mathf.Max(NearestFist, middle - Between * 0.5f - FistAhead);
            for (int i = 0; i < 2; i++)
            {
                if (i == 0 ? !left : !right) continue;
                _wanted[i] = Mathf.Min(MostArm, Beyond(Ahead(view, Knuckles(view.Model, i == 0), f.Facing) - limit)) * share;
                _rate[i] = LetOut;
            }
        }

        /// <summary>The loose limbs of somebody who has been hit stay in front of the attacker's.</summary>
        void MeasureStruck(FighterView view, in FighterState f, FighterView other, in FighterState o)
        {
            var body = other.Model;
            Vector3 neck = At(body, HumanBodyBones.Neck), head = At(body, HumanBodyBones.Head);
            head += (head - neck).normalized * 0.1f;
            var chest = body.GetBoneTransform(HumanBodyBones.UpperChest);
            Vector3 ribs = chest != null ? chest.position : At(body, HumanBodyBones.Chest);
            Vector3 hips = At(body, HumanBodyBones.Hips);
            var striking = o.InMove ? other.ContactLimb : FighterAnimationSet.ContactLimb.None;
            bool both = striking == FighterAnimationSet.ContactLimb.BothHands;
            bool swept = f.Hitstop > 0 && f.HitZone == HitZone.Leg; // the blow is on these legs
            int facing = f.Facing;
            // the body goes on into a punch after this
            bool punched = f.Hitstop > 0 && striking != FighterAnimationSet.ContactLimb.None && !ContactCorrection.IsKick(striking);
            for (int i = 0; i < 4; i++)
            {
                bool leg = i > 1, left = (i & 1) == 0;
                if (leg && (!f.Airborne || swept)) continue;
                Vector3 end = leg ? (At(view.Model, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot) + At(view.Model, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes)) * 0.5f
                                  : Knuckles(view.Model, left);
                float front = Ahead(view, end, f.Facing) + (leg ? ToesAhead : FistAhead), pull = 0f;
                void KeepOff(Vector3 at, float round) => pull = Mathf.Max(pull, Beyond(front - (Ahead(view, at, facing) - round)) * (1f - Smooth((Mathf.Abs(end.y - at.y) - round - Beside) / LettingGo)));
                KeepOff(head, HeadRound + (punched ? LeaningIn : 0f));
                KeepOff(ribs, TrunkRound);
                KeepOff((ribs + hips) * 0.5f, TrunkRound);
                if (leg)
                {
                    if (!both && striking != FighterAnimationSet.ContactLimb.LeftHand) KeepOff(Knuckles(body, true), FistRound);
                    if (!both && striking != FighterAnimationSet.ContactLimb.RightHand) KeepOff(Knuckles(body, false), FistRound);
                }
                _wanted[i] = Mathf.Min(leg ? MostLeg : MostArm, pull);
                _rate[i] = LetOut;
            }
        }

        /// <summary>Draws the limbs in. The model must not be mirrored.</summary>
        public void Apply(Animator model, int facing)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_shown[i] < 1e-4f) continue;
                bool left = (i & 1) == 0, leg = i > 1;
                var end = model.GetBoneTransform(leg ? left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot : left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Vector3 to = end.position + new Vector3(-facing * _shown[i], leg ? 0f : -(left ? LeadDrop : RearDrop) * _shown[i], 0f);
                ContactCorrection.TwoBone(
                    model.GetBoneTransform(leg ? left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg : left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
                    model.GetBoneTransform(leg ? left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg : left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), end, to);
            }
        }

        /// <summary>1 for somebody on their feet, 0 on the floor.</summary>
        static float Standing(FighterView view) => Smooth((At(view.Model, HumanBodyBones.Head).y - view.transform.position.y - Down) / (Up - Down));

        static float Ahead(FighterView view, Vector3 p, int facing) => (p.x - view.transform.position.x) * facing;

        static Vector3 At(Animator model, HumanBodyBones bone) => model.GetBoneTransform(bone).position;

        static Vector3 Knuckles(Animator model, bool left) => At(model, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);

        /// <summary>How far past a limit, with a soft start.</summary>
        static float Beyond(float over) => over >= Soft ? over : over <= -Soft ? 0f : (over + Soft) * (over + Soft) / (4f * Soft);

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
