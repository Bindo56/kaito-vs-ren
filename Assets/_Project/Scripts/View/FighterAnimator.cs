using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Poses a Humanoid model straight from the sim through a manually evaluated PlayableGraph (no Animator
    /// Controller, no Unity-owned time):
    /// <code>
    ///  [from clip, frozen] ─┐
    ///                       ├─ mixer (crossfade, weight from ActionFrame) ─┐
    ///  [to clip, sim time] ─┘                                              ├─ layer mixer ─ output
    ///                                      [breathing, additive, per state] ┤
    ///                                [re-hit flinch, additive, left/right] ┘
    /// </code>
    /// The current clip is always sampled at the time the sim frame implies, piecewise by startup, active and
    /// recovery when the clip has strike markers. The only memory is the pose last shown: when the state
    /// changes it is held frozen and faded out over a few sim frames (the blend table), so hitstop and the super
    /// freeze stop the fade with the body, and a rollback that changes the state blends from what was on screen.
    /// </summary>
    public sealed class FighterAnimator
    {
        /// <summary>Move recoveries at least this long fade the breathing layer in.</summary>
        public const int LongRecoveryFrames = 15;
        /// <summary>Breathing weight reached in long recoveries and on the floor.</summary>
        public const float RecoveryBreath = 0.5f;
        /// <summary>Breathing weight while walking (the walk clip only moves the legs and hips much).</summary>
        public const float WalkBreath = 0.6f;
        /// <summary>
        /// Sim frames a re-hit flinch lasts. The flinch clip peaks on its frame 2 and is back to rest by
        /// <see cref="RehitClipEnd"/>; the reaction's frame 1 (held through hitstop) shows the peak.
        /// </summary>
        public const int RehitFrames = 8;
        public const int RehitClipPeak = 2;
        public const int RehitClipEnd = RehitFrames + 1;

        readonly Animator _animator;
        readonly Outfit.ModularOutfit _outfit;
        readonly FighterAnimationSet _set;
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationLayerMixerPlayable _layers;
        AnimationClipPlayable _breath, _heave;
        readonly AnimationClipPlayable[] _jolts = new AnimationClipPlayable[2];
        int _joltSide = -1;   // flinch on screen: 0 or 1, -1 none
        int _blockRehits;     // alternates block flinches, which have no hit count
        readonly AnimationClipPlayable[] _slots = new AnimationClipPlayable[2];
        readonly AnimationClip[] _slotClips = new AnimationClip[2];
        int _to; // mixer input with the current clip; the other one holds the frozen from-pose

        // What was shown last, kept by the view only (the sim never sees it).
        bool _shown;
        short _lastAction;
        short _lastActionFrame;
        string _lastStateKey;
        BlendCategory _lastCategory;
        float _lastBreath;
        float _fromBreath;
        int _landingFrom, _landingLast; // where in the special landing on screen the crossfade began, and where it is

        /// <summary>
        /// On (the default, and always in fights): crossfades, phase retiming, impact-frame reactions and breathing.
        /// Off: every clip is stretched uniformly from its first frame and state changes cut, for comparison.
        /// </summary>
        public bool Blending { get; set; } = true;

        /// <summary>Animation set key for the state on screen (its clip may be the Idle fallback).</summary>
        public string CurrentKey { get; private set; }
        public bool HasClip => _slotClips[_to] != null;
        /// <summary>Crossfade length of the current transition in sim frames; 0 means it snapped.</summary>
        public int BlendFrames { get; private set; }
        /// <summary>Weight of the current clip, 0 to 1; the frozen from-pose has the rest.</summary>
        public float BlendWeight { get; private set; } = 1f;
        /// <summary>Key of the frozen pose being faded out, or null.</summary>
        public string FromKey { get; private set; }
        public float BreathWeight { get; private set; }
        /// <summary>Weight of the re-hit flinch layer this frame (0 when none is playing).</summary>
        public float RehitWeight { get; private set; }
        /// <summary>Side of the current or last re-hit flinch, 0 or 1; -1 before any.</summary>
        public int RehitSide { get; private set; } = -1;
        /// <summary>Striking limb of the move on screen, when its entry asks for contact correction.</summary>
        public FighterAnimationSet.ContactLimb CurrentContactLimb { get; private set; }
        /// <summary>Room that strike asks for, in metres; 0 leaves it to the limb's default.</summary>
        public float CurrentContactRoom { get; private set; }
        /// <summary>
        /// The set of the fighter throwing this one, whose clips say how the victim goes; null outside a throw.
        /// </summary>
        public FighterAnimationSet ThrownBy { get; set; }
        /// <summary>This fighter is holding a back throw. The thrower's own state does not say which throw it is.</summary>
        public bool HoldsBackThrow { get; set; }
        /// <summary>
        /// Frames since touchdown while a special landing (<see cref="FighterAnimationSet.Entry.landing"/>) is on screen,
        /// negative in the last airborne frames; null when none is.
        /// </summary>
        public int? LandingOffset { get; private set; }
        /// <summary>Frames since a crouch took over from a special landing, 1 on the first; 0 otherwise.</summary>
        public int CrouchedFromLanding { get; private set; }
        /// <summary>Clip frames of the special landing on screen after its touchdown.</summary>
        public int LandingFrames { get; private set; }
        /// <summary>The same for the strike pose still fading out after a cancel.</summary>
        public FighterAnimationSet.ContactLimb FadingContactLimb =>
            FromKey != null && _set.TryGet(FromKey, out var from) ? from.contactLimb : FighterAnimationSet.ContactLimb.None;
        /// <summary>Clip time of the current clip in seconds, as last sampled.</summary>
        public double CurrentTime { get; private set; }

        public FighterAnimator(Animator animator, FighterAnimationSet set)
        {
            _animator = animator;
            _outfit = animator.GetComponent<Outfit.ModularOutfit>();
            _set = set;
            _animator.applyRootMotion = false;
            _animator.runtimeAnimatorController = null;
            _graph = PlayableGraph.Create($"{animator.name} Fighter");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 5);
            _graph.Connect(_mixer, 0, _layers, 0);
            _layers.SetInputWeight(0, 1f);
            _layers.SetLayerAdditive(1, true);
            _layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask);
            if (set != null && set.breathing != null)
            {
                _breath = AnimationClipPlayable.Create(_graph, set.breathing);
                _breath.SetApplyFootIK(false);
                _graph.Connect(_breath, 0, _layers, 1);
            }
            _layers.SetInputWeight(1, 0f);
            _layers.SetLayerAdditive(HeaveLayer, true);
            _layers.SetLayerMaskFromAvatarMask(HeaveLayer, TrunkAndArmsMask);
            if (set != null && set.heaving != null)
            {
                _heave = AnimationClipPlayable.Create(_graph, set.heaving);
                _heave.SetApplyFootIK(false);
                _graph.Connect(_heave, 0, _layers, HeaveLayer);
            }
            _layers.SetInputWeight(HeaveLayer, 0f);
            var jolts = set != null && set.rehitJolts != null ? set.rehitJolts : new AnimationClip[0];
            for (int i = 0; i < 2; i++)
            {
                _layers.SetLayerAdditive((uint)(2 + i), true);
                _layers.SetLayerMaskFromAvatarMask((uint)(2 + i), UpperBodyMask);
                _layers.SetInputWeight(2 + i, 0f);
                var clip = jolts.Length == 0 ? null : jolts[i % jolts.Length];
                if (clip == null) continue;
                _jolts[i] = AnimationClipPlayable.Create(_graph, clip);
                _jolts[i].SetApplyFootIK(false);
                _graph.Connect(_jolts[i], 0, _layers, 2 + i);
            }

            var output = AnimationPlayableOutput.Create(_graph, "Pose", _animator);
            output.SetSourcePlayable(_layers);
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        const int HeaveLayer = 4;
        static AvatarMask _upperBody, _trunkAndArms;

        /// <summary>The same with both arms: a deep breath lifts the shoulders, and what hangs from them.</summary>
        static AvatarMask TrunkAndArmsMask
        {
            get
            {
                if (_trunkAndArms != null) return _trunkAndArms;
                _trunkAndArms = new AvatarMask { name = "Trunk And Arms Additive", hideFlags = HideFlags.HideAndDontSave };
                for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                    _trunkAndArms.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm);
                return _trunkAndArms;
            }
        }

        /// <summary>
        /// Spine, chest, neck and head only. A humanoid is placed by its centre of mass, so an additive bend of the
        /// upper body would otherwise shift the hips and slide the planted feet; masking out the root keeps the base
        /// layer's body position.
        /// </summary>
        static AvatarMask UpperBodyMask
        {
            get
            {
                if (_upperBody != null) return _upperBody;
                _upperBody = new AvatarMask { name = "Upper Body Additive", hideFlags = HideFlags.HideAndDontSave };
                for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                    _upperBody.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head);
                return _upperBody;
            }
        }

        AnimationBlendTable Table => _set != null && _set.blendTable != null ? _set.blendTable : AnimationBlendTable.Defaults;

        /// <summary>Samples the pose for this state. Returns false when the set has no clip for it.</summary>
        public bool Pose(in FighterState f, CharacterTable character, in RulesConfig rules)
        {
            string stateKey = KeyFor(f, character);
            FighterAnimationSet.Entry entry = default;
            bool found = false;
            if (f.ActionId == ActionId.Thrown && ThrownBy != null)
            {
                string key = (f.Flags & FighterFlags.ThrowIsBack) != 0 ? FighterAnimationSet.Keys.BackThrowVictim : FighterAnimationSet.Keys.ThrowVictim;
                found = ThrownBy.TryGet(key, out entry);
                if (found) stateKey = key;
            }
            else if (f.ActionId == ActionId.ThrowHold && HoldsBackThrow)
            {
                found = _set.TryGet(FighterAnimationSet.Keys.BackThrowHold, out entry);
                if (found) stateKey = FighterAnimationSet.Keys.BackThrowHold;
            }
            if (!found && !_set.TryGet(stateKey, out entry))
            {
                string fallback = FallbackKey(f);
                if (_set.TryGet(fallback, out entry)) stateKey = fallback;
                else if (!_set.TryGet(FighterAnimationSet.Keys.Idle, out entry)) return false;
            }

            var category = AnimationBlendTable.CategoryOf(f);
            LandingOffset = null;
            CrouchedFromLanding = 0;
            int frame = f.ActionFrame; // counts the state on screen
            if (Blending && TryLanding(_set, f, character, rules, out var landing, out int offset))
            {
                int up = LastLandingFrame(landing), last = f.ActionId == ActionId.Crouch ? FighterLogic.KneelFrames - 1 : up;
                if (offset <= last) return PoseLanding(_set.entries[landing], offset, up, f, character, stateKey);
                frame = offset - last; // up again: the stance starts from its first frame there, or the crouch
                if (f.ActionId == ActionId.Crouch) CrouchedFromLanding = frame;
            }
            bool started = !_shown || f.Action != _lastAction || f.ActionFrame < _lastActionFrame || stateKey != _lastStateKey;
            if (started)
            {
                int frames = _shown && Blending ? BlendFramesFor(_lastCategory, _lastStateKey, category, stateKey, entry, f, character, Table) : 0;
                Begin(frames, FlowsInto(stateKey));
                _joltSide = -1;
                if (_shown && Blending && IsRehit(_lastAction, f))
                {
                    _joltSide = RehitSideFor(f, _blockRehits);
                    if (f.ActionId.IsBlockstun()) _blockRehits++;
                    RehitSide = _joltSide;
                }
            }
            if (!Blending) _joltSide = -1;
            ShowRehit(f.ActionFrame);

            float breath = Blending ? BreathFor(f, character) : 0f;
            if (!Blending) Heave(0f, 0f);
            else if (Winded > 0f && HeaveFor(f) <= 0f) Heave(Winded, WindedClock);
            else Heave(HeaveFor(f), (f.ActionFrame - 1) / (float)Simulation.TicksPerSecond);
            float weight = Blending ? BlendWeightAt(frame, BlendFrames) : 1f;
            double time = ClipTime(entry, f, character, rules, Blending);
            if (frame != f.ActionFrame) time = (frame - 1) / (double)Simulation.TicksPerSecond % Mathf.Max(entry.clip.length, 1f / 60f);
            Show(stateKey, entry, time, weight, breath, frame, frame);

            _lastAction = f.Action;
            _lastActionFrame = f.ActionFrame;
            _lastStateKey = stateKey;
            _lastCategory = category;
            return true;
        }

        /// <summary>
        /// Samples the special landing <paramref name="offset"/> frames from its touchdown. One clip runs from the last
        /// airborne frames until the fighter stands again, so nothing changes over on the touchdown itself.
        /// </summary>
        bool PoseLanding(in FighterAnimationSet.Entry entry, int offset, int last, in FighterState f, CharacterTable character, string strikeKey)
        {
            if (!_shown || _lastStateKey != entry.key || offset < _landingLast)
            {
                Begin(_shown ? Table.FramesFor(_lastCategory, _lastStateKey, BlendCategory.Kneel, entry.key) : 0);
                _landingFrom = offset;
            }
            _joltSide = -1;
            ShowRehit(0);
            float weight = BlendWeightAt(offset - _landingFrom + 1, BlendFrames);
            double time = System.Math.Min(Mathf.Max(0, entry.startFrame + offset) / (double)Simulation.TicksPerSecond, entry.clip.length - 1e-4);
            Show(entry.key, entry, time, weight, 0f, 0);
            LandingOffset = offset;
            LandingFrames = last;
            if (f.InMove && _set.TryGet(strikeKey, out var strike))
            {
                CurrentContactLimb = strike.contactLimb; // the strike is still being let go of
                CurrentContactRoom = strike.contactRoom;
            }

            _landingLast = offset;
            _lastAction = f.Action;
            _lastActionFrame = f.ActionFrame;
            _lastStateKey = entry.key;
            _lastCategory = BlendCategory.Kneel;
            return true;
        }

        /// <summary>
        /// Samples the clip for <paramref name="key"/> at <paramref name="seconds"/> into it, held on its last
        /// frame unless it loops. For poses the sim has no state for (walk-in, intros, win poses): the first one snaps, one
        /// staged pose crossfades into the next by the blend table, timed by the new clip's own clock, and the first sim
        /// state after them blends out of the pose. False without a clip.
        /// <paramref name="flow"/>: frames in which the last pose runs on and gives way to this one, <paramref name="since"/> the
        /// frames that this one is on already; without it the blend table decides. The victory pose flows out of the fight.
        /// </summary>
        public bool PoseAt(string key, float seconds, int flow = -1, float since = 0f)
        {
            if (!_set.TryGet(key, out var entry)) return false;
            if (!_shown || _lastStateKey != key || _lastAction != PoseAction)
            {
                bool staged = _lastAction == PoseAction, wins = !staged && key == FighterAnimationSet.Keys.Win;
                if (flow < 0 && wins) flow = VictoryFlow;
                if (!_shown || !Blending) Begin(0);
                else if (flow >= 0) Begin(flow, true);
                else Begin(staged ? Table.FramesFor(BlendCategory.Pose, _lastStateKey, BlendCategory.Pose, key) : 0);
            }
            float on = flow >= 0 && since > 0f ? since : seconds * Simulation.TicksPerSecond;
            float weight = BlendFrames > 0 ? Mathf.Clamp01(on / BlendFrames) : 1f;

            double length = Mathf.Max(entry.clip.length, 1f / 60f);
            double time = Mathf.Max(0f, seconds);
            time = entry.loop ? time % length : System.Math.Min(time, length - 1e-4);
            _joltSide = -1;
            ShowRehit(0);
            if (Winded > 0f) Heave(Blending ? Winded : 0f, WindedClock);
            Show(key, entry, time, weight, 0f, 0, on);

            _lastAction = PoseAction;
            _lastActionFrame = 0;
            _lastStateKey = key;
            _lastCategory = BlendCategory.Pose;
            return true;
        }

        /// <summary>
        /// How deep the fighter breathes (0 to 1) in the next pose, on top of whatever the body does, and the clock of it in seconds. The
        /// clock runs on from one clip to the next, so that a breath is never cut off.
        /// </summary>
        public void Heave(float depth, float clock)
        {
            HeaveWeight = depth;
            if (!_heave.IsValid()) return;
            _layers.SetInputWeight(HeaveLayer, depth);
            _heave.SetTime(Mathf.Max(0f, clock) % Mathf.Max(_set.heaving.length, 1f / 60f));
        }

        /// <summary>
        /// How out of breath the winner is, 0 to 1, and the clock of it in seconds. Set by the match, because the fighter alone does not know
        /// that the fight is over.
        /// </summary>
        public float Winded { get; set; }
        public float WindedClock { get; set; }

        /// <summary>
        /// How deep the winner breathes: it comes on as soon as they stand still after the last blow, stays through the wait for a finisher, and
        /// calms down in the victory pose.
        /// </summary>
        public static float WindedFor(in RoundState round, int player, in FighterState f, float posedFor)
        {
            if (round.LastWinner != player && round.MatchWinner != player) return 0f;
            bool over = round.Phase == RoundPhase.KO || round.Phase == RoundPhase.Finish || round.Phase == RoundPhase.MatchOver;
            if (!over || f.Airborne || !f.ActionId.IsNeutral()) return 0f;
            float on = round.Phase == RoundPhase.KO ? FlowWeight(Mathf.Min(f.ActionFrame, round.PhaseFrame) / 40f) : 1f;
            return on * Mathf.Lerp(WinnerHeave, PosedHeave, FlowWeight(posedFor / 1.5f));
        }

        public const float WinnerHeave = 0.75f, PosedHeave = 0.35f;
        /// <summary>The winner breathes slower than the loser.</summary>
        public const float WinnerPace = 0.62f;

        /// <summary>How deep the breath of the picture is, 0 to 1.</summary>
        public float HeaveWeight { get; private set; }

        /// <summary>The beaten fighter fights for air as soon as the legs give way, and goes on breathing on the floor.</summary>
        public static float HeaveFor(in FighterState f)
        {
            if (f.ActionId == ActionId.Dazed) return FlowWeight((f.ActionFrame - 8) / 34f);
            if (f.ActionId == ActionId.KO && f.HitZone == HitZone.Slumped) return Mathf.Lerp(1f, FloorHeave, FlowWeight(f.ActionFrame / 26f));
            return 0f;
        }

        const float FloorHeave = 0.35f;

        /// <summary>Not a sim action: marks the last thing shown as a staged pose.</summary>
        const short PoseAction = -1;

        /// <summary>Frames in which the winner goes from the stance into the victory pose.</summary>
        const int VictoryFlow = 14;

        /// <summary>
        /// Whether the clip before this one runs on under it while it takes over, slowly at first and slowly at the end, so that no part of the
        /// body stops or jerks. For a body without a will of its own; an answer to a button has to be there at once.
        /// </summary>
        public static bool FlowsInto(string key) => key == FighterAnimationSet.Keys.DazedDrop || key == FighterAnimationSet.Keys.KOSlump;

        /// <summary>The share of the new clip in a flowing transition, from the share of its time that has passed.</summary>
        public static float FlowWeight(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        bool _flows, _shownLoops, _fromLoops, _fromStaged;
        double _fromTime;

        /// <summary>Starts a transition: the clip on screen becomes the frozen from-pose unless it snaps, or runs on if it flows.</summary>
        void Begin(int frames, bool flow = false)
        {
            _flows = flow;
            _fromTime = CurrentTime;
            _fromLoops = _shownLoops;
            _fromStaged = _lastAction == PoseAction; // a hit reaction has come to rest by then, and would only go back to the stance
            BlendFrames = frames;
            _fromBreath = _lastBreath;
            if (frames > 0 && _shown && _slotClips[_to] != null)
            {
                FromKey = CurrentKey;
                _to = 1 - _to; // the old current slot keeps its clip and time: that is the frozen pose
            }
            else
            {
                FromKey = null;
                BlendFrames = 0;
            }
        }

        void Show(string key, in FighterAnimationSet.Entry entry, double time, float weight, float breath, int actionFrame, float since = 0f)
        {
            _shownLoops = entry.loop;
            if (_flows && FromKey != null && _slotClips[1 - _to] != null)
            {
                weight = FlowWeight(weight);
                double length = Mathf.Max(_slotClips[1 - _to].length, 1f / 60f), from = _fromTime + since / Simulation.TicksPerSecond;
                if (_fromLoops || _fromStaged) _slots[1 - _to].SetTime(_fromLoops ? from % length : System.Math.Min(from, System.Math.Max(_fromTime, length - 1e-4)));
            }
            Bind(_to, entry.clip);
            CurrentKey = key;
            CurrentContactLimb = entry.contactLimb;
            CurrentContactRoom = entry.contactRoom;
            CurrentTime = time;
            _slots[_to].SetTime(time);
            _slots[_to].SetApplyFootIK(FeetHold(key));

            if (weight >= 1f) FromKey = null;
            BlendWeight = FromKey == null ? 1f : weight;
            _mixer.SetInputWeight(_to, BlendWeight);
            _mixer.SetInputWeight(1 - _to, 1f - BlendWeight);

            BreathWeight = FromKey == null ? breath : Mathf.Lerp(_fromBreath, breath, BlendWeight);
            _lastBreath = breath;
            if (_breath.IsValid())
            {
                _layers.SetInputWeight(1, BreathWeight);
                double length = Mathf.Max(_set.breathing.length, 1f / 60f);
                _breath.SetTime(Mathf.Max(0, actionFrame - 1) / (double)Simulation.TicksPerSecond % length);
            }

            _shown = true;
            _graph.Evaluate(0f);
            if (_outfit != null) _outfit.ShapeFists(_animator);
        }

        /// <summary>
        /// Clips whose feet stay exactly where the clip has them. The fighters carry more weight in their arms than the rig the
        /// clips are made on, and Unity balances the body over it: without this the hips and both feet drift back whenever the
        /// hands come forward.
        /// </summary>
        static bool FeetHold(string key) => key is FighterAnimationSet.Keys.WalkIn or FighterAnimationSet.Keys.Intro or FighterAnimationSet.Keys.Intro2 ||
            key == FighterAnimationSet.Keys.Crumple || key == FighterAnimationSet.Keys.Dazed || key == FighterAnimationSet.Keys.DazedDrop || key == FighterAnimationSet.Keys.KOSlump || key.StartsWith("Finish", System.StringComparison.Ordinal) || key.StartsWith(FighterAnimationSet.Keys.Knockdown, System.StringComparison.Ordinal);

        void Bind(int slot, AnimationClip clip)
        {
            if (_slotClips[slot] == clip && _slots[slot].IsValid()) return;
            if (_slots[slot].IsValid())
            {
                _graph.Disconnect(_mixer, slot);
                _slots[slot].Destroy();
            }
            _slots[slot] = AnimationClipPlayable.Create(_graph, clip);
            _slots[slot].SetApplyFootIK(false);
            _graph.Connect(_slots[slot], 0, _mixer, slot);
            _slotClips[slot] = clip;
        }

        void ShowRehit(int actionFrame)
        {
            RehitWeight = 0f;
            for (int i = 0; i < 2; i++)
            {
                bool on = i == _joltSide && _jolts[i].IsValid() && actionFrame <= RehitFrames;
                _layers.SetInputWeight(2 + i, on ? 1f : 0f);
                if (!on) continue;
                _jolts[i].SetTime(RehitClipFrame(actionFrame) / (double)Simulation.TicksPerSecond);
                RehitWeight = 1f;
            }
        }

        // ------------------------------------------------------------------ special landings

        /// <summary>
        /// Whether this state belongs to a jump attack that comes down with a landing of its own, or to a fighter who was hit
        /// out of the air and lands on the feet, and how many frames it is
        /// from touchdown: negative in the air once the strike is over, 0 on the first grounded frame, and on through the
        /// recovery and the standing or crouching after it. Anything else the fighter does ends it. Worked out from the state
        /// alone, so a rollback or a replay lands the same way.
        /// </summary>
        public static bool TryLanding(FighterAnimationSet set, in FighterState f, CharacterTable t, in RulesConfig c, out int entry, out int offset)
        {
            entry = -1;
            offset = 0;
            if (set == null) return false;
            if (f.ActionId == ActionId.AirHit)
            {
                // Hit out of the air but not knocked down: turns upright on the way down.
                if ((f.Flags & FighterFlags.KnockdownOnLanding) != 0) return false;
                offset = -FramesToLand(f, c.JuggleGravity);
                entry = set.IndexOf(FighterAnimationSet.Keys.LandingKneel);
                return entry >= 0 && offset >= -RecoverFrames;
            }
            if (f.AirMove == FighterState.Recovered)
            {
                offset = f.LandAge - 1;
                entry = set.IndexOf(FighterAnimationSet.Keys.LandingKneel);
                return entry >= 0 && offset >= 0;
            }
            int row = f.AirMove - 1;
            if (t == null || row < 0 || row >= t.Moves.Length) return false;
            switch (f.ActionId)
            {
                case ActionId.Landing:
                case ActionId.Stand:
                case ActionId.Crouch:
                    if (f.LandAge <= 0) return false;
                    offset = f.LandAge - 1;
                    break;
                case ActionId.Jump: offset = -FramesToLand(f, c); break;
                default:
                    if (f.Action != CharacterTable.ActionFor(row) || !f.Airborne) return false;
                    var m = t.Moves[row];
                    if (f.ActionFrame <= m.Startup + m.Active - 1) return false; // still striking
                    offset = -FramesToLand(f, c);
                    break;
            }
            if (!set.TryGet(t.Moves[row].Id, out var move) || string.IsNullOrEmpty(move.landing)) return false;
            entry = set.IndexOf(move.landing);
            return entry >= 0 && offset >= -set.entries[entry].startFrame;
        }

        /// <summary>Clip frames after touchdown until the fighter stands.</summary>
        int LastLandingFrame(int entry) =>
            Mathf.RoundToInt(_set.entries[entry].clip.length * Simulation.TicksPerSecond) - _set.entries[entry].startFrame;

        /// <summary>Sim frames until a falling fighter touches down, by the sim's own steps.</summary>
        public static int FramesToLand(in FighterState f, in RulesConfig c) => FramesToLand(f, RulesTable.GravityOf(c));

        /// <summary>Airborne frames in which a fighter hit out of the air gets the feet under the body again.</summary>
        public const int RecoverFrames = 13;

        static int FramesToLand(in FighterState f, int gravity)
        {
            int y = f.Y, speed = f.VelY, frames = 0;
            while (y > 0)
            {
                y += speed;
                speed -= gravity;
                frames++;
            }
            return frames;
        }

        // ------------------------------------------------------------------ re-hit flinch

        static bool IsStun(ActionId a) =>
            a == ActionId.Hitstun || a == ActionId.CrouchHitstun || a == ActionId.Blockstun || a == ActionId.CrouchBlockstun;

        /// <summary>
        /// A new hit or block stun that starts while the fighter was already in one: the next hit of a combo or
        /// of a blocked string. The first hit has the reaction's own impact pose instead.
        /// </summary>
        public static bool IsRehit(short previousAction, in FighterState f) =>
            previousAction >= 0 && IsStun((ActionId)previousAction) && IsStun(f.ActionId);

        /// <summary>
        /// Which flinch plays: hits alternate by the combo's hit count, so the same combo always flinches the same
        /// way (and a rollback replays it); blocks, which keep no count, alternate per blocked hit.
        /// </summary>
        public static int RehitSideFor(in FighterState f, int blockedSoFar) =>
            f.ActionId.IsBlockstun() ? blockedSoFar & 1 : f.ComboHits & 1;

        /// <summary>Flinch clip frame on the reaction's <paramref name="actionFrame"/>: the peak on frame 1.</summary>
        public static int RehitClipFrame(int actionFrame) =>
            Mathf.Clamp(actionFrame - 1 + RehitClipPeak, 0, RehitClipEnd);

        // ------------------------------------------------------------------ blending

        /// <summary>
        /// Weight of the new clip on <paramref name="actionFrame"/> (1-based) of a crossfade lasting
        /// <paramref name="frames"/>: frames / N, full on frame N. Driven by sim frames, so hitstop freezes it.
        /// </summary>
        public static float BlendWeightAt(int actionFrame, int frames) =>
            frames <= 0 ? 1f : Mathf.Clamp01(actionFrame / (float)frames);

        /// <summary>
        /// Crossfade length into a state: the entry's override or the table, then clamped under the move's
        /// startup so the strike pose is at full weight by the first active frame.
        /// </summary>
        public static int BlendFramesFor(BlendCategory from, string fromKey, BlendCategory to, string toKey,
                                         in FighterAnimationSet.Entry entry, in FighterState f, CharacterTable t,
                                         AnimationBlendTable table)
        {
            int frames = entry.BlendInOverride >= 0 ? entry.BlendInOverride : table.FramesFor(from, fromKey, to, toKey);
            if (f.InMove && t.IsMove(f.Action)) frames = ClampToStartup(frames, t.MoveFor(f.Action).Startup);
            return Mathf.Max(0, frames);
        }

        /// <summary>Longest blend that still has the new clip at full weight on the first active frame.</summary>
        public static int ClampToStartup(int frames, int startup) => Mathf.Min(frames, Mathf.Max(0, startup - 1));

        /// <summary>
        /// Additive breathing weight for a state: walking, long recoveries (fading in over the first half of the
        /// recovery) and lying on the floor. 0 where the clip already breathes (idle, crouch, guard) or where the
        /// pose has to read exactly (startup, active, reactions).
        /// </summary>
        public static float BreathFor(in FighterState f, CharacterTable t)
        {
            if (f.InMove)
            {
                if (!t.IsMove(f.Action)) return 0f;
                var m = t.MoveFor(f.Action);
                if (m.Recovery < LongRecoveryFrames) return 0f;
                int intoRecovery = f.ActionFrame - (m.Startup + m.Active - 1);
                if (intoRecovery <= 0) return 0f;
                return RecoveryBreath * Mathf.Clamp01(intoRecovery / (m.Recovery * 0.5f));
            }
            switch (f.ActionId)
            {
                case ActionId.WalkForward:
                case ActionId.WalkBack:
                    return WalkBreath;
                case ActionId.Knockdown:
                    return RecoveryBreath;
                case ActionId.KO when f.HitZone != HitZone.Slumped: // out cold, not dead (a slumped one has the deep breath)
                    return RecoveryBreath * FlowWeight((f.ActionFrame - 60) / 40f);
                default:
                    return 0f;
            }
        }

        // ------------------------------------------------------------------ clip time

        /// <summary>
        /// Clip time in seconds for this state's frame. Without <paramref name="retime"/> the strike markers and
        /// start frame are ignored and the whole clip is stretched evenly over the action.
        /// </summary>
        public static double ClipTime(in FighterAnimationSet.Entry e, in FighterState f, CharacterTable t, in RulesConfig c,
                                      bool retime = true)
        {
            float length = Mathf.Max(e.clip.length, 1f / 60f);
            double clipFrames = length * Simulation.TicksPerSecond;
            int elapsed = Mathf.Max(0, f.ActionFrame - 1);
            double frame;
            if (f.ActionId == ActionId.AirHit && f.HitZone == HitZone.Walled)
            {
                frame = clipFrames; // sagging, the way the wall let go of them
            }
            else if (e.timing == FighterAnimationSet.Timing.Native)
            {
                frame = elapsed;
            }
            else if (retime && e.HasStrikeMarkers && f.InMove && t.IsMove(f.Action))
            {
                var m = t.MoveFor(f.Action);
                if (e.holdStrike && f.Hitstop > 0 && f.HitsLanded != 0) elapsed = m.Startup - 1;
                frame = StrikePhaseFrame(elapsed, m.Startup, m.Active, m.Total, e.strikeStart, e.strikeEnd, clipFrames, !e.holdStrike);
            }
            else
            {
                int frames = Mathf.Max(1, DurationFrames(f, t, c));
                double start = System.Math.Min(retime ? Mathf.Max(0, e.startFrame) : 0, clipFrames);
                frame = start + elapsed / (double)frames * (clipFrames - start);
            }
            double time = frame / Simulation.TicksPerSecond;
            if (e.loop) return time % length;
            return time < length ? time : length - 1e-4;
        }

        /// <summary>Clip frames of the blow itself, from the wound up pose to contact, which are never stretched.</summary>
        const int SwingFrames = 4;
        /// <summary>Share of the extra recovery frames the struck pose is held for, and the clip frames it still drifts meanwhile.</summary>
        const double HeldShare = 0.7, HeldDrift = 0.5;

        /// <summary>
        /// Piecewise retiming: startup frames map onto clip [0, strikeStart], active frames onto
        /// [strikeStart, strikeEnd] and recovery onto [strikeEnd, clip end], so the strike pose is on screen on
        /// the first active frame whatever the move's frame data. A move that takes longer than its clip spends the
        /// extra frames where they can be seen, wound up and at full stretch, while the strike itself keeps its speed.
        /// <paramref name="elapsed"/> is ActionFrame - 1; without <paramref name="holdPose"/> (spinning kicks) the
        /// recovery turns on evenly.
        /// </summary>
        public static double StrikePhaseFrame(int elapsed, int startup, int active, int total,
                                              double strikeStart, double strikeEnd, double clipEnd, bool holdPose = true)
        {
            strikeEnd = System.Math.Min(strikeEnd, clipEnd);
            strikeStart = System.Math.Min(strikeStart, strikeEnd);
            int firstActive = Mathf.Max(0, startup - 1);         // elapsed on the first active frame
            int lastActive = firstActive + Mathf.Max(0, active - 1);
            if (firstActive > strikeStart && strikeStart > SwingFrames)
            {
                if (elapsed < firstActive - SwingFrames)
                    return elapsed / (double)(firstActive - SwingFrames) * (strikeStart - SwingFrames);
                if (elapsed <= firstActive) return strikeStart - (firstActive - elapsed);
            }
            if (elapsed <= firstActive)
                return firstActive == 0 ? strikeStart : elapsed / (double)firstActive * strikeStart;
            if (elapsed <= lastActive)
                return strikeStart + (elapsed - firstActive) / (double)(lastActive - firstActive) * (strikeEnd - strikeStart);
            int span = Mathf.Max(1, total - lastActive), into = elapsed - lastActive;
            double clipSpan = clipEnd - strikeEnd;
            double held = holdPose ? System.Math.Floor(System.Math.Max(0.0, span - clipSpan) * HeldShare) : 0.0;
            if (held < 1.0) return strikeEnd + System.Math.Min(1.0, into / (double)span) * clipSpan;
            if (into <= held) return strikeEnd + into / held * HeldDrift;
            return strikeEnd + HeldDrift + System.Math.Min(1.0, (into - held) / (span - held)) * (clipSpan - HeldDrift);
        }

        /// <summary>How long the current action lasts in sim frames, for clips retimed to frame data.</summary>
        public static int DurationFrames(in FighterState f, CharacterTable t, in RulesConfig c)
        {
            if (f.InMove && t.IsMove(f.Action)) return t.MoveFor(f.Action).Total;
            switch (f.ActionId)
            {
                case ActionId.PreJump: return c.PreJumpFrames;
                case ActionId.Jump: return c.JumpAirFrames;
                case ActionId.Landing: return c.LandingFrames;
                case ActionId.DashForward: return c.DashForwardFrames;
                case ActionId.DashBack: return c.DashBackFrames;
                case ActionId.Knockdown: return c.KnockdownFrames;
                case ActionId.Dazed: return RoundLogic.KneelFrames;
                case ActionId.Hitstun:
                case ActionId.CrouchHitstun:
                case ActionId.Blockstun:
                case ActionId.CrouchBlockstun:
                case ActionId.ThrowHold:
                case ActionId.ThrowTech:
                case ActionId.Thrown:
                case ActionId.ParryRecovery:
                case ActionId.Crumple:
                case ActionId.WallSplat:
                    return f.ActionFrame - 1 + f.Stun; // total stun this action started with
                case ActionId.DriveRush:
                    return f.Stun;
                default:
                    return Simulation.TicksPerSecond;
            }
        }

        static string StandingHitKey(in FighterState f)
        {
            switch (f.HitZone)
            {
                case HitZone.Head: return f.HitHeavy ? FighterAnimationSet.Keys.HitHeadHeavy : FighterAnimationSet.Keys.HitHeadLight;
                case HitZone.Body: return f.HitHeavy ? FighterAnimationSet.Keys.HitBodyHeavy : FighterAnimationSet.Keys.HitBodyLight;
                case HitZone.Leg: return f.HitHeavy ? FighterAnimationSet.Keys.HitLegHeavy : FighterAnimationSet.Keys.HitLegLight;
                default: return FighterAnimationSet.Keys.HitStand;
            }
        }

        static string BlockKey(in FighterState f)
        {
            if (f.ActionId == ActionId.Blockstun)
                return f.HitZone == HitZone.None ? FighterAnimationSet.Keys.BlockStand
                     : f.HitZone == HitZone.Head ? f.HitHeavy ? FighterAnimationSet.Keys.BlockHighHeavy : FighterAnimationSet.Keys.BlockHighLight
                     : f.HitHeavy ? FighterAnimationSet.Keys.BlockBodyHeavy : FighterAnimationSet.Keys.BlockBodyLight;
            return f.HitZone == HitZone.None ? FighterAnimationSet.Keys.BlockCrouch
                 : f.HitZone == HitZone.Leg ? f.HitHeavy ? FighterAnimationSet.Keys.BlockLowHeavy : FighterAnimationSet.Keys.BlockLowLight
                 : f.HitHeavy ? FighterAnimationSet.Keys.BlockCrouchHeavy : FighterAnimationSet.Keys.BlockCrouchLight;
        }

        /// <summary>The clip a set without the zone's own version shows instead, or null.</summary>
        static string FallbackKey(in FighterState f)
        {
            switch (f.ActionId)
            {
                case ActionId.Hitstun: return FighterAnimationSet.Keys.HitStand;
                case ActionId.CrouchHitstun: return FighterAnimationSet.Keys.HitCrouch;
                case ActionId.Blockstun: return FighterAnimationSet.Keys.BlockStand;
                case ActionId.CrouchBlockstun: return FighterAnimationSet.Keys.BlockCrouch;
                case ActionId.AirHit: return FighterAnimationSet.Keys.AirHit;
                case ActionId.Knockdown: return FighterAnimationSet.Keys.Knockdown;
                case ActionId.KO: return FighterAnimationSet.Keys.KO;
                case ActionId.Dazed: return FighterAnimationSet.Keys.HitStand;
                default: return null;
            }
        }

        public static string KeyFor(in FighterState f, CharacterTable t)
        {
            if (f.InMove && t.IsMove(f.Action)) return t.MoveFor(f.Action).Id;
            switch (f.ActionId)
            {
                case ActionId.Stand: return FighterAnimationSet.Keys.Idle;
                case ActionId.Crouch: return FighterAnimationSet.Keys.Crouch;
                case ActionId.WalkForward: return FighterAnimationSet.Keys.WalkForward;
                case ActionId.WalkBack: return FighterAnimationSet.Keys.WalkBack;
                case ActionId.PreJump: return FighterAnimationSet.Keys.PreJump;
                case ActionId.Jump:
                    return f.JumpDir > 0 ? FighterAnimationSet.Keys.JumpForward
                         : f.JumpDir < 0 ? FighterAnimationSet.Keys.JumpBack
                         : FighterAnimationSet.Keys.JumpNeutral;
                case ActionId.Landing: return FighterAnimationSet.Keys.Landing;
                case ActionId.DashForward: return FighterAnimationSet.Keys.DashForward;
                case ActionId.DashBack: return FighterAnimationSet.Keys.DashBack;
                case ActionId.Hitstun: return StandingHitKey(f);
                case ActionId.CrouchHitstun:
                    return f.HitZone == HitZone.None ? FighterAnimationSet.Keys.HitCrouch
                         : f.HitHeavy ? FighterAnimationSet.Keys.HitCrouchHeavy : FighterAnimationSet.Keys.HitCrouchLight;
                case ActionId.Blockstun:
                case ActionId.CrouchBlockstun: return BlockKey(f);
                case ActionId.AirHit:
                    return f.HitZone == HitZone.Body ? FighterAnimationSet.Keys.AirHitBody
                         : f.HitZone == HitZone.Leg ? FighterAnimationSet.Keys.AirHitLeg
                         : f.HitZone == HitZone.Walled ? FighterAnimationSet.Keys.WallSplat : FighterAnimationSet.Keys.AirHit;
                case ActionId.Knockdown:
                    return f.HitZone == HitZone.Body ? FighterAnimationSet.Keys.KnockdownBody
                         : f.HitZone == HitZone.Leg ? FighterAnimationSet.Keys.KnockdownLeg
                         : f.HitZone == HitZone.Falling ? FighterAnimationSet.Keys.KnockdownLand
                         : f.HitZone == HitZone.Slumped ? FighterAnimationSet.Keys.KnockdownSlump
                         : f.HitZone == HitZone.Walled ? FighterAnimationSet.Keys.KnockdownWall
                         : f.HitZone == HitZone.Turned ? FighterAnimationSet.Keys.KnockdownTurn : FighterAnimationSet.Keys.Knockdown;
                case ActionId.Thrown: return FighterAnimationSet.Keys.Thrown;
                case ActionId.ThrowHold: return FighterAnimationSet.Keys.ThrowHold;
                case ActionId.ThrowTech: return FighterAnimationSet.Keys.ThrowTech;
                case ActionId.KO:
                    return f.HitZone == HitZone.Body ? FighterAnimationSet.Keys.KOBody
                         : f.HitZone == HitZone.Leg ? FighterAnimationSet.Keys.KOLeg
                         : f.HitZone is HitZone.Falling or HitZone.Turned ? FighterAnimationSet.Keys.KOLand
                         : f.HitZone == HitZone.Slumped ? FighterAnimationSet.Keys.KOSlump : FighterAnimationSet.Keys.KO;
                case ActionId.Parry: return FighterAnimationSet.Keys.Parry;
                case ActionId.ParryRecovery: return FighterAnimationSet.Keys.ParryRecovery;
                case ActionId.DriveRush: return FighterAnimationSet.Keys.DriveRush;
                case ActionId.Crumple: return FighterAnimationSet.Keys.Crumple;
                case ActionId.WallSplat: return FighterAnimationSet.Keys.WallSplat;
                case ActionId.Dazed: return f.ActionFrame <= RoundLogic.KneelFrames ? FighterAnimationSet.Keys.DazedDrop : FighterAnimationSet.Keys.Dazed;
                default: return FighterAnimationSet.Keys.Idle;
            }
        }
    }
}
