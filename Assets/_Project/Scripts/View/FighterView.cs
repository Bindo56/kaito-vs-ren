using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Places a fighter's visual from its sim state; reads only, never writes back. With a model (an Animator
    /// child) and an animation set, the model is posed by <see cref="FighterAnimator"/> from the sim frame.
    /// Without clips the greybox fallback is used: the capsule (or the unanimated model) is squashed for
    /// crouching, leaned for hits and laid down for knockdowns. This object's pivot is the fighter's feet.
    /// </summary>
    public sealed class FighterView : MonoBehaviour
    {
        [SerializeField] float crouchScale = 0.65f;
        [Tooltip("Sideways shake of a fighter being hit or blocking while hitstop holds both bodies, in metres.")]
        [SerializeField] float hitstopShake = DefaultHitstopShake;

        public const float DefaultHitstopShake = 0.04f;
        /// <summary>Hitstop that shakes at full strength; shorter freezes start weaker.</summary>
        const float FullShakeHitstop = 14f;

        [Header("Model")]
        [Tooltip("Humanoid model under this object. Its pivot is at the feet and it faces +Z.")]
        [SerializeField] Animator model;
        [SerializeField] FighterAnimationSet animations;
        [Tooltip("Greybox renderer hidden while the model is shown.")]
        [SerializeField] Renderer greybox;

        Vector3 _baseScale;
        FighterAnimator _animator;

        public Animator Model => model;
        public string CurrentClipKey => _animator?.CurrentKey;

        /// <summary>Hooks up a model and its clips (stage builders, character select).</summary>
        public void SetModel(Animator modelAnimator, FighterAnimationSet set, Renderer greyboxRenderer)
        {
            model = modelAnimator;
            animations = set;
            greybox = greyboxRenderer;
        }

        void Awake()
        {
            _baseScale = transform.localScale;
            if (model != null && animations != null) _animator = new FighterAnimator(model, animations);
            if (model != null) _ropes = model.GetComponentInChildren<SpringBoneChain>();
        }

        void OnDestroy() => _animator?.Dispose();

        PoseBlend _blend;

        /// <summary>Slow motion: the pose just drawn is a new frame of the fight.</summary>
        public void RememberFrame()
        {
            if (_animator == null) return;
            (_blend ??= new PoseBlend(transform, model.transform)).Remember();
        }

        /// <summary>Slow motion: shows the fighter on the way from the frame before (0) to the newest one (1).</summary>
        public void ShowBetween(float between) => _blend?.Show(between);

        public void ForgetFrames() => _blend?.Forget();

        SpringBoneChain _ropes; // belt and headband tails: they stop with the body when a hit lands

        /// <summary>
        /// Swaps in another fighter at runtime (character select): replaces the model with an instance of
        /// <paramref name="modelPrefab"/> (or none, showing the greybox), tints it, and rebinds the clips.
        /// </summary>
        public void SetCharacter(GameObject modelPrefab, FighterAnimationSet set, Color greyboxColor, Color tint)
        {
            _animator?.Dispose();
            _animator = null;
            if (model != null) Destroy(model.gameObject);
            model = null;
            _blend = null;
            _ropes = null;
            animations = set;
            transform.localScale = _baseScale == Vector3.zero ? Vector3.one : _baseScale;

            if (greybox != null)
            {
                greybox.gameObject.SetActive(true);
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", greyboxColor);
                greybox.SetPropertyBlock(block);
            }
            if (modelPrefab == null) return;

            var instance = Instantiate(modelPrefab, transform);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            model = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
            model.applyRootMotion = false;
            model.runtimeAnimatorController = null;
            _ropes = instance.GetComponentInChildren<SpringBoneChain>();
            if (tint != Color.white)
            {
                var block = new MaterialPropertyBlock();
                foreach (var r in instance.GetComponentsInChildren<Renderer>())
                {
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                    {
                        var mat = r.sharedMaterials[i];
                        if (mat == null || !mat.HasProperty("_BaseColor")) continue;
                        r.GetPropertyBlock(block, i);
                        block.SetColor("_BaseColor", mat.GetColor("_BaseColor") * tint);
                        r.SetPropertyBlock(block, i);
                    }
                }
            }
            if (animations != null) _animator = new FighterAnimator(model, animations);
            _floor = null;
        }

        public void Render(in FighterState f, CharacterTable character, in RulesConfig rules) =>
            Render(f, character, rules, null, 0f);

        float _winded, _windedClock;

        /// <summary>How out of breath the fighter is after the fight (<see cref="FighterAnimator.WindedFor"/>), and the sim frame of it.</summary>
        public void Breathe(float depth, int frame)
        {
            _winded = depth;
            _windedClock = frame / (float)Simulation.TicksPerSecond * FighterAnimator.WinnerPace;
        }

        /// <summary>
        /// As <see cref="Render(in FighterState, CharacterTable, in RulesConfig)"/>, but posed from the clip for
        /// <paramref name="poseKey"/> at <paramref name="poseSeconds"/> when the set has one (intros, win poses).
        /// </summary>
        public void Render(in FighterState f, CharacterTable character, in RulesConfig rules, string poseKey, float poseSeconds)
        {
            if (_animator != null)
            {
                _animator.Winded = _winded;
                _animator.WindedClock = _windedClock;
            }
            _still = SimSpace.ToWorld(f.X, f.Y);
            _shake = HitstopShake(f, hitstopShake);
            Vector3 feet = _still + _shake;
            if (_ropes != null) _ropes.Held = f.Hitstop > 0;
            float yaw = f.Facing > 0 ? 90f : -90f;

            // Posed at positive scale and mirrored afterwards: evaluating a humanoid under a negative scale places
            // the body differently, so the two sides would not be exact mirror images.
            // Always from the same spot, so that rounding does not differ between the pictures of a hit pause.
            if (_animator != null)
            {
                transform.localScale = PoseScale(_baseScale, false);
                transform.SetPositionAndRotation(_still, Quaternion.Euler(0f, yaw, 0f));
            }
            bool posed = _animator != null &&
                         (poseKey != null && _animator.PoseAt(poseKey, poseSeconds) || _animator.Pose(f, character, rules));
            if (model != null && greybox != null && greybox.gameObject.activeSelf) greybox.gameObject.SetActive(false);
            if (posed)
            {
                transform.localScale = PoseScale(_baseScale, f.Facing < 0);
                transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
                return;
            }
            RenderGreybox(f, character, feet, yaw);
        }

        /// <summary>
        /// Scale for a posed model. A fighter facing left is mirrored left to right, as fighting games draw the
        /// player-2 side, so both fighters show the camera the same side of every pose (chest open in stance, the
        /// same turn on every strike) and each clip reads the way it was keyed for the left-hand side.
        /// </summary>
        public static Vector3 PoseScale(Vector3 baseScale, bool facingLeft)
        {
            if (baseScale == Vector3.zero) baseScale = Vector3.one;
            return facingLeft ? new Vector3(-Mathf.Abs(baseScale.x), baseScale.y, baseScale.z) : baseScale;
        }

        /// <summary>
        /// View-only jitter for the victim of a hit or block during hitstop: alternates sides every sim frame,
        /// strongest on contact and dying away over the freeze. Driven by the hitstop counter, not a random source or the
        /// clock, so a replay or rollback shows the same shake. The attacker (frozen in a move) stays still.
        /// </summary>
        public static Vector3 HitstopShake(in FighterState f, float amplitude)
        {
            if (f.Hitstop == 0 || amplitude <= 0f || !f.ActionId.IsReaction()) return Vector3.zero;
            float side = (f.Hitstop & 1) == 0 ? 1f : -1f;
            float ease = Mathf.Clamp01(f.Hitstop / FullShakeHitstop);
            return new Vector3(side * amplitude * ease, 0f, 0f);
        }

        /// <summary>
        /// Places and poses the fighter away from its sim state, for staged shots (the walk-in): feet at
        /// <paramref name="feet"/>, turned to <paramref name="yaw"/>, posed from <paramref name="key"/> (or
        /// <paramref name="fallback"/> when the set lacks it) at <paramref name="seconds"/>.
        /// </summary>
        public void RenderStaged(Vector3 feet, float yaw, string key, string fallback, float seconds, bool mirrored = false, int flow = -1, float since = 0f)
        {
            if (model != null && greybox != null && greybox.gameObject.activeSelf) greybox.gameObject.SetActive(false);
            transform.localScale = PoseScale(_baseScale, false);
            if (_animator != null && !_animator.PoseAt(key, seconds, flow, since) && fallback != null) _animator.PoseAt(fallback, seconds);
            transform.localScale = PoseScale(_baseScale, mirrored);
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
        }

        int _take;

        /// <summary>As above, at a moment of a match entrance, with the face that goes with it. Tails and cords start from rest where the fighter is put somewhere else.</summary>
        public void RenderStaged(in MatchIntro.Placement p)
        {
            _animator?.Heave(p.Heave, p.Clock);
            RenderStaged(p.Feet, p.Yaw, p.Key, p.Fallback, p.Seconds, p.Mirrored, p.Flow > 0 ? p.Flow : -1, p.Since);
            SetFace(p.Lids, p.Smile);
            if (p.Take == _take) return;
            _take = p.Take;
            var ropes = model != null ? model.GetComponentInChildren<SpringBoneChain>() : null;
            if (ropes == null || !ropes.isActiveAndEnabled) return;
            ropes.ResetRopes();
            for (int i = 0; i < 30; i++) ropes.Advance(1f / 30f); // hanging, not stiff, in the first picture
        }

        /// <summary>Closes the lids (0 open, 1 closed) and grins (0 to 1). The face is at rest with both at 0.</summary>
        public void SetFace(float lids, float smile)
        {
            if (model != null && model.TryGetComponent(out Outfit.ModularOutfit outfit)) outfit.SetFace(lids, smile);
        }

        /// <summary>
        /// Everything two posed fighters do to each other on screen: throws are lined up and gripped, a struck fighter
        /// is knocked back, an attacker with too little room steps back, and striking limbs meet the body or the guard.
        /// Call once per picture, after both <see cref="Render(in FighterState, CharacterTable, in RulesConfig)"/>.
        /// The sim states are only read.
        /// </summary>
        public static void Interact(FighterView p1, FighterView p2, in GameState s, SimData data)
        {
            // posed against each other where they really are: the same in every picture of a hit pause
            p1.transform.position = p1._still;
            p2.transform.position = p2._still;
            p1.ApplyKnock(s.P1, s.P2);
            p2.ApplyKnock(s.P2, s.P1);
            p1.ApplyStepBack(s.P1, data.P1, s.P2);
            p2.ApplyStepBack(s.P2, data.P2, s.P1);
            p1.MeasureRoom(s.P1, data.P1, p2, s.P2, s);
            p2.MeasureRoom(s.P2, data.P2, p1, s.P1, s);
            p1.DrawInLimbs(s.P1);
            p2.DrawInLimbs(s.P2);
            p1.ClearArms(s.P1);
            p2.ClearArms(s.P2);
            p1.ApplyContact(s.P1, data.P1, s.P2, p2);
            p2.ApplyContact(s.P2, data.P2, s.P1, p1);
            ThrowPose.Apply(p1, s.P1, p2, s.P2);
            ThrowPose.Apply(p2, s.P2, p1, s.P1);
            p1.StandOnFloor(s.P1);
            p2.StandOnFloor(s.P2);
            p1.RememberPicture(s.P1);
            p2.RememberPicture(s.P2);
            p1.transform.position += p1._shake;
            p2.transform.position += p2._shake;
        }

        /// <summary>Where the last <see cref="Render(in FighterState, CharacterTable, in RulesConfig)"/> put the fighter without the shake of a hit, and that shake.</summary>
        Vector3 _still, _shake;

        /// <summary>The last picture before a throw escape, which it starts from.</summary>
        internal ThrowPose.Shown BeforeTech { get; private set; }

        void RememberPicture(in FighterState f)
        {
            if (f.ActionId != ActionId.ThrowTech && model != null) BeforeTech = ThrowPose.Remember(this);
        }

        /// <summary>Up on its feet or in the air on its own: not lying, falling or in somebody's hands.</summary>
        static bool HoldsItself(in FighterState f)
        {
            var id = f.ActionId;
            return !(id == ActionId.Knockdown || id == ActionId.KO || id == ActionId.Thrown || id == ActionId.ThrowHold ||
                     id == ActionId.AirHit || id == ActionId.Crumple || id == ActionId.WallSplat);
        }

        readonly CloseQuarters _room = new CloseQuarters();

        /// <summary>The limb the move on screen strikes with.</summary>
        internal FighterAnimationSet.ContactLimb ContactLimb => _animator != null ? _animator.CurrentContactLimb : FighterAnimationSet.ContactLimb.None;

        /// <summary>How far the left and right hand and the left and right foot are drawn in because the other fighter is close, in metres.</summary>
        internal float DrawnIn(int limb) => _room.Shown(limb);

        void MeasureRoom(in FighterState f, CharacterTable table, FighterView other, in FighterState o, in GameState s)
        {
            if (_animator != null && other._animator != null) _room.Measure(this, f, table, other, o, s);
        }

        /// <summary>Draws free arms and legs in that would cross the other fighter's. See <see cref="CloseQuarters"/>.</summary>
        void DrawInLimbs(in FighterState f)
        {
            if (_animator == null) return;
            var scale = transform.localScale;
            transform.localScale = PoseScale(_baseScale, false); // solved unmirrored, like the contact
            _room.Apply(model, f.Facing);
            transform.localScale = scale;
        }

        /// <summary>Keeps the hands and forearms out of the fighter's own body. See <see cref="BodyClearance"/>.</summary>
        void ClearArms(in FighterState f)
        {
            if (_animator == null || !HoldsItself(f) || _animator.LandingOffset.HasValue) return;
            var scale = transform.localScale;
            transform.localScale = PoseScale(_baseScale, false); // solved unmirrored, like the contact
            BodyClearance.KeepArmsOutside(model);
            transform.localScale = scale;
        }

        static readonly HumanBodyBones[] Outermost =
        {
            HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };

        /// <summary>From where to where on X this body reaches while it falls, lies or gets up; null otherwise.</summary>
        public Vector2? DownedReach(in FighterState f)
        {
            var id = f.ActionId;
            if (_animator == null || id != ActionId.Knockdown && id != ActionId.KO && id != ActionId.WallSplat && id != ActionId.AirHit) return null;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var part in Outermost)
            {
                float x = model.GetBoneTransform(part).position.x;
                min = Mathf.Min(min, x);
                max = Mathf.Max(max, x);
            }
            return new Vector2(min, max);
        }

        /// <summary>Fills in the outer points of the head as drawn, with the hair, and then both shoulders. False without a model that has them.</summary>
        public bool HeadAndShoulders(System.Collections.Generic.List<Vector3> points)
        {
            points.Clear();
            if (model == null || animations == null || animations.skin == null || !model.isHuman) return false;
            foreach (var p in animations.skin)
            {
                if (p.bone != HumanBodyBones.Head) continue;
                Vector3 at = Vector3.zero;
                foreach (var hold in p.holds) at += model.GetBoneTransform(hold.bone).TransformPoint(hold.at) * hold.share;
                points.Add(at);
            }
            if (points.Count == 0) return false;
            points.Add(model.GetBoneTransform(HumanBodyBones.LeftUpperArm).position);
            points.Add(model.GetBoneTransform(HumanBodyBones.RightUpperArm).position);
            return true;
        }

        FloorContact _floor;

        /// <summary>Keeps a fighter on top of the floor: the feet of one who stands, all of one who falls, lies, kneels or gets up.</summary>
        void StandOnFloor(in FighterState f)
        {
            if (_animator == null) return;
            var id = f.ActionId;
            // a fall ends and a launch begins in the air, a hand's breadth above the floor, and reaches down to it
            bool falls = id == ActionId.Knockdown || id == ActionId.KO || id == ActionId.Crumple || id == ActionId.AirHit || id == ActionId.WallSplat || id == ActionId.Dazed;
            if (!falls && (!HoldsItself(f) && id != ActionId.ThrowHold && id != ActionId.Thrown || f.Airborne || f.Y != 0)) return;
            float floor = transform.position.y - SimSpace.ToMeters(f.Y);
            var scale = transform.localScale;
            transform.localScale = PoseScale(_baseScale, false);
            if (_animator.LandingOffset is int landed) BodyClearance.SettleKneel(model, ContactCorrection.KneelStep(0f, 1f, landed, _animator.LandingFrames));
            else if (f.InMove) BodyClearance.SetOnFloor(model, floor);
            if (falls)
            {
                if (_floor == null) _floor = new FloorContact(model, animations.skin);
                BodyClearance.KeepFeetOnFloor(model, floor); // first, since a lifted foot takes the knee along
                _floor.Apply(floor);
            }
            BodyClearance.KeepFeetOnFloor(model, floor);
            transform.localScale = scale;
        }

        /// <summary>Before rendering: tells both fighters which throw they are in, so they pick matching clips.</summary>
        public static void Pair(FighterView p1, FighterView p2, in GameState s)
        {
            PairWith(p1, s.P1, p2, s.P2);
            PairWith(p2, s.P2, p1, s.P1);
        }

        static void PairWith(FighterView view, in FighterState f, FighterView other, in FighterState o)
        {
            if (view._animator == null) return;
            view._animator.ThrownBy = f.ActionId == ActionId.Thrown ? other.animations : null;
            // once the victim is down, the side they lie on says which throw it was
            view._animator.HoldsBackThrow = f.ActionId == ActionId.ThrowHold &&
                (o.ActionId == ActionId.Thrown ? (o.Flags & FighterFlags.ThrowIsBack) != 0 : (o.X - f.X) * f.Facing < 0);
        }

        /// <summary>Where the striking limb meets the victim, for as long as the hit pause lasts; otherwise null.</summary>
        public Vector3? ContactPoint { get; private set; }

        static readonly HumanBodyBones[] Ends = { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.Hips };

        /// <summary>What the body takes up in the picture as drawn, a little generous for the flesh round the bones; without a model a standing body.</summary>
        public Rect Outline()
        {
            const float Flesh = 0.12f, Skull = 0.2f;
            Vector3 feet = transform.position;
            if (model == null || !model.isHuman) return new Rect(feet.x - 0.4f, feet.y, 0.8f, 1.8f);
            var hips = model.GetBoneTransform(HumanBodyBones.Hips).position;
            var r = new Rect(hips, Vector2.zero);
            foreach (var bone in Ends)
            {
                var t = model.GetBoneTransform(bone);
                if (t == null) continue;
                Vector3 at = t.position;
                float round = bone == HumanBodyBones.Head ? Skull : Flesh;
                if (bone == HumanBodyBones.Head) at += (at - hips).normalized * 0.08f; // the bone sits at the neck's end
                r = Rect.MinMaxRect(Mathf.Min(r.xMin, at.x - round), Mathf.Min(r.yMin, at.y - round), Mathf.Max(r.xMax, at.x + round), Mathf.Max(r.yMax, at.y + round));
            }
            return r;
        }

        /// <summary>The shoulder or hip and the knuckles or foot of the limb that strikes in the move on screen, if it names one.</summary>
        public bool StrikingLimb(out Vector3 joint, out Vector3 tip) => StrikingLimb(out joint, out _, out tip);

        /// <summary>The same with the elbow or knee between them.</summary>
        public bool StrikingLimb(out Vector3 joint, out Vector3 middle, out Vector3 tip)
        {
            joint = middle = tip = default;
            var limb = _animator != null ? _animator.CurrentContactLimb : FighterAnimationSet.ContactLimb.None;
            if (limb == FighterAnimationSet.ContactLimb.None) return false;
            ContactCorrection.Ends(model, limb, out joint, out middle, out tip);
            return true;
        }

        /// <summary>Draws a struck or blocking fighter into the first part of its slide, and one who falls on the face clear of the attacker's feet.</summary>
        void ApplyKnock(in FighterState f, in FighterState attacker)
        {
            if (_animator != null) transform.position += new Vector3(f.PushDir * ContactCorrection.Knock(f, attacker) - f.Facing * ContactCorrection.Slump(f, attacker), 0f, 0f);
        }

        /// <summary>
        /// Draws an attacker who is too close for the strike a little further back. The sim position is not touched.
        /// When the strike is cut short, the step on screen is given up over the next action's first frames, like the
        /// pose it fades out of.
        /// </summary>
        void ApplyStepBack(in FighterState f, CharacterTable character, in FighterState victim)
        {
            if (_animator == null) return;
            var limb = _animator.CurrentContactLimb;
            bool striking = f.InMove && limb != FighterAnimationSet.ContactLimb.None;
            if (f.Action != _stepAction || f.ActionFrame < _stepFrame) _stepFrom = _step;
            _stepAction = f.Action;
            _stepFrame = f.ActionFrame;
            // a strike that follows another one takes the step over instead of starting from the sim position again
            float left = ContactCorrection.StepBackAfter(_stepFrom, f.ActionFrame);
            if (_animator.LandingOffset is int landed && landed >= 0)
            {
                // feet, knee and fist stay where they came down; the step is made up on the way back to the stance
                if (landed == 0 || landed < _kneelLast || _kneelLast < 0) _kneelFrom = _step;
                _kneelLast = landed;
                left = ContactCorrection.KneelStep(_kneelFrom, ContactCorrection.KneelRoomShort(f), landed, _animator.LandingFrames);
            }
            else
            {
                _kneelLast = -1;
                // from the knee into the crouch the action goes on, so the step is given up from here
                if (_animator.CrouchedFromLanding > 0) left = ContactCorrection.StepBackAfter(ContactCorrection.KneelRoomShort(f), _animator.CrouchedFromLanding);
            }
            float step = striking ? ContactCorrection.StepBack(f, character, victim, limb, _animator.CurrentContactRoom) : left;
            _step = step < 0f && left < 0.01f ? step : Mathf.Max(left, step); // below zero it drives in
            transform.position += new Vector3(-f.Facing * _step, 0f, 0f);
        }

        // The step on screen and the one being given up, kept by the view only (the sim never sees them).
        float _step, _stepFrom;
        short _stepAction, _stepFrame;
        float _kneelFrom;
        int _kneelLast = -1;

        /// <summary>
        /// With a move that names its striking limb, stops that limb at the victim's body and, on a hit or a block, draws
        /// it onto the body or the guard. See <see cref="ContactCorrection"/>.
        /// </summary>
        void ApplyContact(in FighterState f, CharacterTable character, in FighterState victim, FighterView victimView)
        {
            ContactPoint = null;
            if (_animator == null || !f.InMove || victimView == null || victimView._animator == null) return;
            var limb = _animator.CurrentContactLimb;
            float weight = 0f, creep = 0f;
            if (limb == FighterAnimationSet.ContactLimb.None) limb = _animator.FadingContactLimb;
            else ContactCorrection.Weights(f, character, victim, out weight, out creep);
            if (_animator.LandingOffset.HasValue) weight *= 1f - _animator.BlendWeight; // goes with the strike pose
            if (limb == FighterAnimationSet.ContactLimb.None || (victim.X - f.X) * f.Facing <= 0) return;

            var scale = transform.localScale;
            // The victim's body line in this fighter's own space, then solved with the mirroring off.
            bool guard = victim.ActionId.IsBlockstun();
            if (guard && weight > 0f && (victim.HitZone != HitZone.Leg || !ContactCorrection.IsKick(limb))) ContactCorrection.LiftGuard(victimView.model, model, limb, weight);
            ContactCorrection.BodyLine(victimView.model, transform, Vector3.zero, _bodyLine);
            transform.localScale = PoseScale(_baseScale, false);
            Vector3 tip = ContactCorrection.Solve(model, transform, limb, weight > 0f ? victim.HitZone : HitZone.Body, _bodyLine,
                weight, creep, ContactCorrection.FollowThrough(f, character, victim, ContactCorrection.IsKick(limb)) + _step, guard, f.Airborne);
            // the hips may have moved under the free arm, and a close opponent folds the striking one
            bool both = limb == FighterAnimationSet.ContactLimb.BothHands;
            BodyClearance.KeepArmsOutside(model, BodyClearance.Shape.Of(model), 1f, both || limb == FighterAnimationSet.ContactLimb.LeftHand, both || limb == FighterAnimationSet.ContactLimb.RightHand);
            transform.localScale = scale;
            if (victim.Hitstop > 0 && weight > 0f) ContactPoint = transform.TransformPoint(tip);
        }

        readonly Vector3[] _bodyLine = new Vector3[ContactCorrection.BodyPoints];

        void RenderGreybox(in FighterState f, CharacterTable character, Vector3 feet, float yaw)
        {
            bool down = f.ActionId == ActionId.Knockdown || f.ActionId == ActionId.KO && !f.Airborne;
            bool crouching = !down && Boxes.IsCrouching(f, character);
            float scaleY = crouching ? _baseScale.y * crouchScale : _baseScale.y;
            transform.localScale = new Vector3(_baseScale.x, scaleY, _baseScale.z);

            if (down)
            {
                // Lying on the floor.
                transform.position = feet + Vector3.up * 0.3f;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                return;
            }
            float tilt = f.ActionId == ActionId.AirHit || f.ActionId == ActionId.KO ? -60f
                       : f.ActionId == ActionId.Crumple ? -25f
                       : f.ActionId == ActionId.WallSplat ? -35f
                       : f.ActionId == ActionId.DriveRush ? 15f
                       : f.ActionId.IsHitstun() ? -12f : 0f;
            transform.position = feet;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f);
        }
    }
}
