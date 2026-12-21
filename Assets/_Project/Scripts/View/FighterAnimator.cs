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
    ///                                      [breathing, additive, per state] ┘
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

        readonly Animator _animator;
        readonly FighterAnimationSet _set;
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationLayerMixerPlayable _layers;
        AnimationClipPlayable _breath;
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
        /// <summary>Clip time of the current clip in seconds, as last sampled.</summary>
        public double CurrentTime { get; private set; }

        public FighterAnimator(Animator animator, FighterAnimationSet set)
        {
            _animator = animator;
            _set = set;
            _animator.applyRootMotion = false;
            _animator.runtimeAnimatorController = null;
            _graph = PlayableGraph.Create($"{animator.name} Fighter");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 2);
            _graph.Connect(_mixer, 0, _layers, 0);
            _layers.SetInputWeight(0, 1f);
            _layers.SetLayerAdditive(1, true);
            if (set != null && set.breathing != null)
            {
                _breath = AnimationClipPlayable.Create(_graph, set.breathing);
                _breath.SetApplyFootIK(false);
                _graph.Connect(_breath, 0, _layers, 1);
            }
            _layers.SetInputWeight(1, 0f);

            var output = AnimationPlayableOutput.Create(_graph, "Pose", _animator);
            output.SetSourcePlayable(_layers);
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        AnimationBlendTable Table => _set != null && _set.blendTable != null ? _set.blendTable : AnimationBlendTable.Defaults;

        /// <summary>Samples the pose for this state. Returns false when the set has no clip for it.</summary>
        public bool Pose(in FighterState f, CharacterTable character, in RulesConfig rules)
        {
            string stateKey = KeyFor(f, character);
            if (!_set.TryGet(stateKey, out var entry) && !_set.TryGet(FighterAnimationSet.Keys.Idle, out entry))
                return false;

            var category = AnimationBlendTable.CategoryOf(f);
            bool started = !_shown || f.Action != _lastAction || f.ActionFrame < _lastActionFrame || stateKey != _lastStateKey;
            if (started)
            {
                int frames = _shown && Blending ? BlendFramesFor(_lastCategory, _lastStateKey, category, stateKey, entry, f, character, Table) : 0;
                Begin(frames);
            }

            float breath = Blending ? BreathFor(f, character) : 0f;
            float weight = Blending ? BlendWeightAt(f.ActionFrame, BlendFrames) : 1f;
            Show(stateKey, entry, ClipTime(entry, f, character, rules, Blending), weight, breath, f.ActionFrame);

            _lastAction = f.Action;
            _lastActionFrame = f.ActionFrame;
            _lastStateKey = stateKey;
            _lastCategory = category;
            return true;
        }

        /// <summary>
        /// Samples the clip for <paramref name="key"/> at <paramref name="seconds"/> into it, held on its last
        /// frame unless it loops. For poses the sim has no state for (walk-in, intros, win poses): these snap, and
        /// the first sim state after them blends out of the pose. False without a clip.
        /// </summary>
        public bool PoseAt(string key, float seconds)
        {
            if (!_set.TryGet(key, out var entry)) return false;
            if (!_shown || _lastStateKey != key || _lastAction != PoseAction) Begin(0);

            double length = Mathf.Max(entry.clip.length, 1f / 60f);
            double time = Mathf.Max(0f, seconds);
            time = entry.loop ? time % length : System.Math.Min(time, length - 1e-4);
            Show(key, entry, time, 1f, 0f, 0);

            _lastAction = PoseAction;
            _lastActionFrame = 0;
            _lastStateKey = key;
            _lastCategory = BlendCategory.Pose;
            return true;
        }

        /// <summary>Not a sim action: marks the last thing shown as a staged pose.</summary>
        const short PoseAction = -1;

        /// <summary>Starts a transition: the clip on screen becomes the frozen from-pose unless it snaps.</summary>
        void Begin(int frames)
        {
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

        void Show(string key, in FighterAnimationSet.Entry entry, double time, float weight, float breath, int actionFrame)
        {
            Bind(_to, entry.clip);
            CurrentKey = key;
            CurrentTime = time;
            _slots[_to].SetTime(time);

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
        }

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
            if (e.timing == FighterAnimationSet.Timing.Native)
            {
                frame = elapsed;
            }
            else if (retime && e.HasStrikeMarkers && f.InMove && t.IsMove(f.Action))
            {
                var m = t.MoveFor(f.Action);
                frame = StrikePhaseFrame(elapsed, m.Startup, m.Active, m.Total, e.strikeStart, e.strikeEnd, clipFrames);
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

        /// <summary>
        /// Piecewise retiming: startup frames map onto clip [0, strikeStart], active frames onto
        /// [strikeStart, strikeEnd] and recovery onto [strikeEnd, clip end], so the strike pose is on screen on
        /// the first active frame whatever the move's frame data. <paramref name="elapsed"/> is ActionFrame - 1.
        /// </summary>
        public static double StrikePhaseFrame(int elapsed, int startup, int active, int total,
                                              double strikeStart, double strikeEnd, double clipEnd)
        {
            strikeEnd = System.Math.Min(strikeEnd, clipEnd);
            strikeStart = System.Math.Min(strikeStart, strikeEnd);
            int firstActive = Mathf.Max(0, startup - 1);         // elapsed on the first active frame
            int lastActive = firstActive + Mathf.Max(0, active - 1);
            if (elapsed <= firstActive)
                return firstActive == 0 ? strikeStart : elapsed / (double)firstActive * strikeStart;
            if (elapsed <= lastActive)
                return strikeStart + (elapsed - firstActive) / (double)(lastActive - firstActive) * (strikeEnd - strikeStart);
            int span = Mathf.Max(1, total - lastActive);
            return strikeEnd + System.Math.Min(1.0, (elapsed - lastActive) / (double)span) * (clipEnd - strikeEnd);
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
                case ActionId.Hitstun: return FighterAnimationSet.Keys.HitStand;
                case ActionId.CrouchHitstun: return FighterAnimationSet.Keys.HitCrouch;
                case ActionId.Blockstun: return FighterAnimationSet.Keys.BlockStand;
                case ActionId.CrouchBlockstun: return FighterAnimationSet.Keys.BlockCrouch;
                case ActionId.AirHit: return FighterAnimationSet.Keys.AirHit;
                case ActionId.Knockdown: return FighterAnimationSet.Keys.Knockdown;
                case ActionId.Thrown: return FighterAnimationSet.Keys.Thrown;
                case ActionId.ThrowHold: return FighterAnimationSet.Keys.ThrowHold;
                case ActionId.ThrowTech: return FighterAnimationSet.Keys.ThrowTech;
                case ActionId.KO: return FighterAnimationSet.Keys.KO;
                case ActionId.Parry: return FighterAnimationSet.Keys.Parry;
                case ActionId.ParryRecovery: return FighterAnimationSet.Keys.ParryRecovery;
                case ActionId.DriveRush: return FighterAnimationSet.Keys.DriveRush;
                case ActionId.Crumple: return FighterAnimationSet.Keys.Crumple;
                case ActionId.WallSplat: return FighterAnimationSet.Keys.WallSplat;
                default: return FighterAnimationSet.Keys.Idle;
            }
        }
    }
}
