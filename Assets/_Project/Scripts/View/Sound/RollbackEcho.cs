using System.Collections.Generic;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// After a rollback the last frames run again with the right inputs, and what was already heard comes back: the same hit with other
    /// damage, a dash two frames later. Such a second one is an echo and stays silent. Only what was heard within the frames that ran
    /// again is in doubt, only for a moment, and each sound swallows one echo at most, so quick hits in a row are all heard.
    /// No Unity objects, so it can be tested alone.
    /// </summary>
    public sealed class RollbackEcho
    {
        /// <summary>A picture can be this much later than its frame.</summary>
        const double Slack = 2.0 / 60.0;
        /// <summary>How long after the rollback the corrected one may still come.</summary>
        const double Wait = 6.0 / 60.0;
        /// <summary>Further apart than this from left to right it is the other fighter.</summary>
        const float Near = 0.12f;
        const int Kept = 32;

        struct Play { public object Sound; public float Pan; public int Voice; public double At, DoubtUntil; }

        readonly List<Play> _plays = new List<Play>(Kept);

        /// <param name="voice">Handed back by <see cref="Is"/>.</param>
        public void Heard(object sound, float pan, int voice, double now)
        {
            if (_plays.Count == Kept) _plays.RemoveAt(0);
            _plays.Add(new Play { Sound = sound, Pan = pan, Voice = voice, At = now });
        }

        /// <param name="seconds">How much of the fight has run again.</param>
        public void RolledBack(double seconds, double now)
        {
            for (int i = 0; i < _plays.Count; i++)
            {
                var p = _plays[i];
                if (p.At < now - seconds - Slack) continue;
                p.DoubtUntil = now + Wait;
                _plays[i] = p;
            }
        }

        /// <summary>The sound has been heard already, before the rollback, as this voice.</summary>
        public bool Is(object sound, float pan, double now, out int voice)
        {
            for (int i = 0; i < _plays.Count; i++)
            {
                var p = _plays[i];
                if (p.DoubtUntil < now || p.DoubtUntil <= 0 || !ReferenceEquals(p.Sound, sound) || System.Math.Abs(p.Pan - pan) > Near) continue;
                p.DoubtUntil = 0; // stays in the list: a second rollback puts it in doubt again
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
