using System;
using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// What is heard between the last blow and the finisher: the beaten fighter goes down on one knee and fights for air, the winner gets
    /// the breath back, and without a finisher the beaten one falls on the face. No event tells of these, so they are read from the state,
    /// on the same clocks as the pictures of them.
    /// </summary>
    public sealed class KneelSound
    {
        /// <summary>Frame of the drop on which the knee meets the road.</summary>
        public const int KneeLands = 31;
        /// <summary>Frames of one breath of the beaten fighter, as in the clip Heaving.</summary>
        public const int BreathFrames = 72;
        /// <summary>A picture may come this late for a sound, in frames. Later than that it is left out.</summary>
        const int Late = 8;
        /// <summary>Breaths that are heard once he lies on the face, the first one after the fall.</summary>
        const int FloorBreaths = 3;
        /// <summary>Frames after its start on which a breath is loudest.</summary>
        const int BreathOut = 30;
        const int Give = 0x801, Knee = 0x802, Fall = 0x803, Breath = 0x804, Calm = 0x805;

        readonly Func<long, bool> _once;
        readonly Func<string, float, Vector3, SoundHandle> _play;
        readonly SoundHandle[] _breath = new SoundHandle[2];
        readonly Going[] _going = new Going[2];

        /// <summary>What a beaten fighter is doing, and the frame it began on.</summary>
        struct Going { public ActionId Action; public int Start, Frame, Since; }

        /// <summary>Frames after which the same action is a new one, and that a rollback may take back.</summary>
        const int Apart = 20;

        /// <summary>
        /// The frame an action began on. In a hit pause the fight goes on counting while the fighter stands still, so the first answer is
        /// kept for as long as the action lasts: otherwise every frame of the pause would be a new beginning.
        /// </summary>
        int StartOf(int player, ActionId action, int frame, int since)
        {
            ref var g = ref _going[player];
            bool same = g.Action == action && Math.Abs(frame - g.Frame) <= Apart && since >= g.Since - Apart;
            if (!same) g.Start = frame - since;
            g.Action = action;
            g.Frame = frame;
            g.Since = since;
            return g.Start;
        }

        /// <param name="once">Whether a key is new; left out, by <see cref="GameSound.Once"/>.</param>
        /// <param name="play">Id, volume and place; left out, by <see cref="GameSound.PlayAt"/>.</param>
        public KneelSound(Func<long, bool> once = null, Func<string, float, Vector3, SoundHandle> play = null)
        {
            _once = once ?? GameSound.Once;
            _play = play ?? ((id, volume, at) => GameSound.PlayAt(SoundArea.Finishers, id, at, volume));
        }

        /// <summary>Once per picture of the fight.</summary>
        public void Picture(in GameState s, Vector3 p1, Vector3 p2)
        {
            Beaten(s, 0, s.P1, p1);
            Beaten(s, 1, s.P2, p2);
            Winner(s, 0, s.P1, p1);
            Winner(s, 1, s.P2, p2);
        }

        /// <summary>The film brings its own breaths.</summary>
        public void Hush()
        {
            for (int i = 0; i < 2; i++)
            {
                _breath[i].Stop(0.08f);
                _breath[i] = default;
            }
        }

        void Beaten(in GameState s, int player, in FighterState f, Vector3 at)
        {
            bool kneels = f.ActionId == ActionId.Dazed, falls = f.ActionId == ActionId.KO && f.HitZone == HitZone.Slumped;
            if (!kneels && !falls) return;
            int since = f.ActionFrame - 1, start = StartOf(player, f.ActionId, s.Frame, since);
            if (kneels)
            {
                At(start, player, since, 0, Give, "KneeGive", -13f, at);
                At(start, player, since, KneeLands, Knee, "KneeDrop", -4f, at);
            }
            else if (At(start, player, since, 0, Fall, "BodyFall", -2f, at)) _breath[player].Stop(0.1f);

            int breath = since / BreathFrames;
            if (falls && (breath < 1 || breath > FloorBreaths)) return;
            var then = f;
            then.ActionFrame = (short)(breath * BreathFrames + BreathOut);
            float loud = GameSound.Db(-8f) * FighterAnimator.HeaveFor(then);
            if (since - breath * BreathFrames <= Late && _once(SoundMemory.Key(start + breath * BreathFrames, player, Breath))) _breath[player] = _play("BreathHard", loud, at);
        }

        bool At(int start, int player, int since, int frame, int what, string id, float db, Vector3 at)
        {
            if (since < frame || since > frame + Late || !_once(SoundMemory.Key(start, player, what))) return false;
            _play(id, GameSound.Db(db), at);
            return true;
        }

        void Winner(in GameState s, int player, in FighterState f, Vector3 at)
        {
            if (s.Round.Phase == RoundPhase.MatchOver) return;
            float depth = FighterAnimator.WindedFor(s.Round, player + 1, f, 0f);
            if (depth <= 0f) return;
            float breaths = s.Frame / (float)Simulation.TicksPerSecond * FighterAnimator.WinnerPace / (BreathFrames / (float)Simulation.TicksPerSecond);
            int breath = Mathf.FloorToInt(breaths);
            if ((breaths - breath) * BreathFrames / FighterAnimator.WinnerPace > Late || !_once(SoundMemory.Key(breath, player, Calm))) return;
            _breath[player] = _play("BreathCalm", GameSound.Db(-14f) * depth, at);
        }
    }
}
