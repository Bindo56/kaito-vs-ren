using System.Collections.Generic;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// After a rollback the last frames run again with the right inputs, and what was already heard comes back: the same hit with other
    /// damage, a dash two frames later. Such a second one is an echo and stays silent. Only what was heard within the frames that ran
    /// again is in doubt, an echo falls on nearly the same frame of the fight, and each sound swallows one at most: the next hit of a
    /// super, some frames on, is always heard. No Unity objects, so it can be tested alone.
    /// </summary>
    public sealed class RollbackEcho
    {
        /// <summary>The corrected one can come this many frames earlier or later. Less than the time between two hits of any move.</summary>
        public const int Shift = 2;
        /// <summary>Further apart than this from left to right it is the other fighter.</summary>
        const float Near = 0.12f;
        const int Kept = 32;

        struct Play { public object Sound; public float Pan; public int Voice, Frame; public bool Doubt; }

        readonly List<Play> _plays = new List<Play>(Kept);

        /// <param name="voice">Handed back by <see cref="Is"/>.</param>
        /// <param name="frame">The frame of the fight it belongs to.</param>
        public void Heard(object sound, float pan, int voice, int frame)
        {
            if (_plays.Count == Kept) _plays.RemoveAt(0);
            _plays.Add(new Play { Sound = sound, Pan = pan, Voice = voice, Frame = frame });
        }

        /// <param name="from">The first frame of the fight that has run again.</param>
        public void RolledBack(int from)
        {
            for (int i = 0; i < _plays.Count; i++)
            {
                var p = _plays[i];
                if (p.Frame < from) continue;
                p.Doubt = true;
                _plays[i] = p;
            }
        }

        /// <summary>The sound has been heard already, before the rollback, as this voice.</summary>
        public bool Is(object sound, float pan, int frame, out int voice)
        {
            for (int i = 0; i < _plays.Count; i++)
            {
                var p = _plays[i];
                if (!p.Doubt || !ReferenceEquals(p.Sound, sound) || System.Math.Abs(p.Frame - frame) > Shift || System.Math.Abs(p.Pan - pan) > Near) continue;
                p.Doubt = false; // stays in the list: a second rollback puts it in doubt again
                _plays[i] = p;
                voice = p.Voice;
                return true;
            }
            voice = -1;
            return false;
        }

        public void Forget() => _plays.Clear();
    }
}
