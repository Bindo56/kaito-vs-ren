using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// The sounds of a film (an entrance or a finisher) as a list by time. Call <see cref="Follow"/> for every picture with the film's own
    /// clock: it plays what the clock has passed since the last picture, exactly once. A step back of a few frames (rollback) repeats
    /// nothing, a long step ahead (a skip) is passed over in silence, and a film that begins again is heard again.
    /// </summary>
    public sealed class SoundCues
    {
        public readonly struct Cue
        {
            /// <summary>Seconds of the film.</summary>
            public readonly float At;
            public readonly string Id;
            public readonly float Volume, Pan;
            /// <summary>For a loop or a bed: the second at which it fades out, or 0.</summary>
            public readonly float Until;
            /// <summary>A long clip that has to stay in step with the film: put right when the two drift apart, and joined in the middle after a hitch.</summary>
            public readonly bool Bed;
            public Cue(float at, string id, float volume = 1f, float pan = 0f, float until = 0f, bool bed = false) { At = at; Id = id; Volume = volume; Pan = pan; Until = until; Bed = bed; }
        }

        /// <summary>A longer step than this ahead is a skip, a longer one back a new beginning.</summary>
        public const float Skip = 0.35f, Again = 0.5f;
        const float FadeOut = 0.15f;
        /// <summary>A bed may be this far off before it is moved: less is not noticed, and moving it is.</summary>
        const float Drift = 0.08f;

        readonly SoundArea _area;
        readonly Cue[] _cues; // by time
        readonly SoundHandle[] _playing;
        readonly System.Func<Cue, SoundHandle> _play;
        float _reached = float.NegativeInfinity;

        /// <param name="play">How a cue is played; left out, by <see cref="GameSound"/>.</param>
        public SoundCues(SoundArea area, Cue[] cues, System.Func<Cue, SoundHandle> play = null)
        {
            _area = area;
            _cues = (Cue[])cues.Clone();
            System.Array.Sort(_cues, (a, b) => a.At.CompareTo(b.At));
            _playing = new SoundHandle[_cues.Length];
            _play = play ?? (c => GameSound.Play(_area, c.Id, c.Volume, c.Pan));
        }

        /// <param name="mirror">The film is shown from the other side: left and right change places.</param>
        public void Follow(float t, bool mirror = false)
        {
            if (t < _reached - Again) Stop(0.05f);
            if (t <= _reached) return;
            bool begins = float.IsNegativeInfinity(_reached), skipped = !begins && t - _reached > Skip;
            float from = begins ? t - Skip : _reached;
            for (int i = 0; i < _cues.Length; i++)
            {
                var c = _cues[i];
                if (c.Until > 0f && t >= c.Until) { _playing[i].Stop(FadeOut); continue; }
                if (c.At > t) continue;
                if (c.Bed && _playing[i].IsPlaying && Mathf.Abs(_playing[i].Seconds - (t - c.At)) > Drift) _playing[i].Seconds = t - c.At;
                if (c.At <= from) continue;
                if (skipped && c.At < t - Skip * 0.5f && c.Until <= 0f && !c.Bed) continue; // a loop that still runs there is heard all the same
                _playing[i] = _play(mirror ? new Cue(c.At, c.Id, c.Volume, -c.Pan, c.Until, c.Bed) : c);
                if (c.Bed) _playing[i].Seconds = t - c.At;
            }
            _reached = t;
        }

        /// <summary>The film is over or was left: whatever still sounds fades out, and the next call starts anew.</summary>
        public void Stop(float fade = 0.2f)
        {
            for (int i = 0; i < _playing.Length; i++)
            {
                _playing[i].Stop(fade);
                _playing[i] = default;
            }
            _reached = float.NegativeInfinity;
        }
    }
}
