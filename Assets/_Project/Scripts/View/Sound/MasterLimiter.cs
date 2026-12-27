using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// Sits on the ears of the game and turns the whole mix down for a moment when it would get too loud, as on a K.O., where the call,
    /// the blow and the burst fall on one frame. Below the ceiling it changes nothing. <see cref="GameSound"/> puts it there.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        readonly Limiter _limiter = new Limiter();

        void OnAudioFilterRead(float[] data, int channels) => _limiter.Process(data, channels);
    }

    /// <summary>
    /// Looks a little ahead, so it is down before the peak arrives and nothing is cut off. The sound comes out <see cref="Ahead"/>
    /// samples later. Runs on the audio thread and makes no garbage.
    /// </summary>
    public sealed class Limiter
    {
        /// <summary>About -1 dB.</summary>
        public const float Ceiling = 0.89f;
        /// <summary>Two milliseconds at 48 kHz.</summary>
        public const int Ahead = 96;
        /// <summary>How much of the way back up it goes with every sample: some 80 ms.</summary>
        const float Release = 1f / 3800f;

        float[] _late = Array.Empty<float>();
        int _channels, _at, _hold;
        float _gain = 1f, _target = 1f, _step;

        public void Process(float[] data, int channels)
        {
            if (channels != _channels)
            {
                _channels = channels;
                _late = new float[Ahead * channels];
                _at = 0;
            }
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++) peak = Math.Max(peak, Math.Abs(data[i + c]));
                if (peak > Ceiling)
                {
                    float need = Ceiling / peak;
                    if (need < _target) _target = need;
                    // fast enough to be there when this sample comes out
                    if (_gain > need) _step = Math.Max(_step, (_gain - need) / Ahead);
                    _hold = Ahead + 1;
                }
                if (_hold > 0)
                {
                    _hold--;
                    _gain = Math.Max(_target, _gain - _step);
                }
                else
                {
                    _target = 1f;
                    _step = 0f;
                    _gain += (1f - _gain) * Release;
                }
                for (int c = 0; c < channels; c++)
                {
                    float now = data[i + c];
                    data[i + c] = Math.Clamp(_late[_at + c] * _gain, -Ceiling - 0.01f, Ceiling + 0.01f); // the clamp only takes rounding
                    _late[_at + c] = now;
                }
                _at = (_at + channels) % _late.Length;
            }
        }
    }
}
