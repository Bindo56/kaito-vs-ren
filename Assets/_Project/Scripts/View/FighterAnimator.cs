using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Poses a Humanoid model straight from the sim: picks the clip for the fighter's state and samples it at
    /// the time the sim frame implies, through a manually evaluated PlayableGraph. No Animator Controller,
    /// no blending state of its own, so a rollback that rewinds the sim rewinds the pose exactly.
    /// </summary>
    public sealed class FighterAnimator
    {
        readonly Animator _animator;
        readonly FighterAnimationSet _set;
        PlayableGraph _graph;
        AnimationClipPlayable _playable;
        AnimationClip _current;

        public string CurrentKey { get; private set; }
        public bool HasClip => _current != null;

        public FighterAnimator(Animator animator, FighterAnimationSet set)
        {
            _animator = animator;
            _set = set;
            _animator.applyRootMotion = false;
            _animator.runtimeAnimatorController = null;
            _graph = PlayableGraph.Create($"{animator.name} Fighter");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationPlayableOutput.Create(_graph, "Pose", _animator);
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        /// <summary>Samples the pose for this state. Returns false when the set has no clip for it.</summary>
        public bool Pose(in FighterState f, CharacterTable character, in RulesConfig rules)
        {
            string key = KeyFor(f, character);
            if (!_set.TryGet(key, out var entry) && !_set.TryGet(FighterAnimationSet.Keys.Idle, out entry))
                return false;

            Bind(entry.clip);
            CurrentKey = key;

            _playable.SetTime(ClipTime(entry, f, character, rules));
            _graph.Evaluate(0f);
            return true;
        }

        /// <summary>
        /// Samples the clip for <paramref name="key"/> at <paramref name="seconds"/> into it, held on its last
        /// frame unless it loops. For poses the sim has no state for (intros, win poses). False without a clip.
        /// </summary>
        public bool PoseAt(string key, float seconds)
        {
            if (!_set.TryGet(key, out var entry)) return false;
            Bind(entry.clip);
            CurrentKey = key;
            double length = Mathf.Max(entry.clip.length, 1f / 60f);
            double time = Mathf.Max(0f, seconds);
            time = entry.loop ? time % length : System.Math.Min(time, length - 1e-4);
            _playable.SetTime(time);
            _graph.Evaluate(0f);
            return true;
        }

        void Bind(AnimationClip clip)
        {
            if (clip == _current) return;
            if (_playable.IsValid()) _playable.Destroy();
            _playable = AnimationClipPlayable.Create(_graph, clip);
            _playable.SetApplyFootIK(false);
            _graph.GetOutput(0).SetSourcePlayable(_playable);
            _current = clip;
        }

        static double ClipTime(in FighterAnimationSet.Entry e, in FighterState f, CharacterTable t, in RulesConfig c)
        {
            float length = Mathf.Max(e.clip.length, 1f / 60f);
            int elapsed = Mathf.Max(0, f.ActionFrame - 1);
            double time;
            if (e.timing == FighterAnimationSet.Timing.Native)
            {
                time = elapsed / (double)Simulation.TicksPerSecond;
            }
            else
            {
                int frames = Mathf.Max(1, DurationFrames(f, t, c));
                time = elapsed / (double)frames * length;
            }
            if (e.loop) return time % length;
            return time < length ? time : length - 1e-4;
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
