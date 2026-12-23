using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Root of one effect prefab. Plays every particle system and scripted part under it, then reports when it
    /// is done so a pool can take it back. One-shot effects end after <see cref="duration"/>; looping effects
    /// (auras, projectiles, barriers) run until <see cref="Stop"/> and end once their particles have died.
    /// Effects are authored facing +X; <see cref="SetFacing"/> mirrors them for a fighter facing left.
    /// </summary>
    public sealed class VfxEffect : MonoBehaviour
    {
        [SerializeField] float duration = 1f;
        [SerializeField] bool loop;
        [Tooltip("Seconds a looping effect keeps rendering after Stop, so live particles can finish.")]
        [SerializeField] float linger = 0.6f;
        [Tooltip("Where the gallery places this effect relative to a fighter's feet (projectiles float at hand height).")]
        [SerializeField] Vector3 previewOffset;

        ParticleSystem[] _systems;
        VfxAnimated[] _parts;
        float _time;
        float _stopTime = float.PositiveInfinity;
        bool _playing;

        public string Id { get; internal set; }
        public bool Loop => loop;
        public float Duration => duration;
        public bool IsPlaying => _playing;

        /// <summary>Raised once when the effect has finished (pools subscribe to this).</summary>
        public event Action<VfxEffect> Finished;

        public Vector3 PreviewOffset => previewOffset;

        public void Configure(float seconds, bool looping, float lingerSeconds, Vector3 preview)
        {
            duration = seconds;
            loop = looping;
            linger = lingerSeconds;
            previewOffset = preview;
        }

        void Cache()
        {
            _systems ??= GetComponentsInChildren<ParticleSystem>(true);
            _parts ??= GetComponentsInChildren<VfxAnimated>(true);
        }

        public void SetFacing(bool faceLeft)
        {
            transform.rotation = faceLeft ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        }

        public void Play()
        {
            Cache();
            _time = 0f;
            _stopTime = float.PositiveInfinity;
            _playing = true;
            foreach (var ps in _systems)
            {
                ps.Clear(false);
                ps.Play(false);
            }
            foreach (var p in _parts) p.Evaluate(0f, _stopTime);
        }

        /// <summary>Skips ahead, so an effect started this frame is already visible in it.</summary>
        public void Advance(float seconds)
        {
            if (!_playing) return;
            _time += seconds;
            foreach (var ps in _systems)
            {
                ps.Simulate(seconds, false, false, false);
                ps.Play(false);
            }
            foreach (var p in _parts) p.Evaluate(_time, _stopTime);
        }

        /// <summary>Stops emitting. Live particles finish; the effect then reports Finished.</summary>
        public void Stop()
        {
            if (!_playing || !float.IsPositiveInfinity(_stopTime)) return;
            Cache();
            _stopTime = _time;
            foreach (var ps in _systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        void Update()
        {
            if (!_playing) return;
            _time += Time.deltaTime;
            foreach (var p in _parts) p.Evaluate(_time, _stopTime);

            bool done = loop ? _time >= _stopTime + linger : _time >= duration;
            if (done) Finish();
        }

        void Finish()
        {
            _playing = false;
            Finished?.Invoke(this);
        }

        /// <summary>
        /// Puts the effect in the state it has <paramref name="time"/> seconds after Play, without playing it.
        /// Used by the editor gallery to render contact sheets.
        /// </summary>
        public void EvaluateAt(float time)
        {
            Cache();
            foreach (var ps in _systems)
            {
                var main = ps.main;
                main.useUnscaledTime = false;
                ps.Simulate(time, false, true, false);
            }
            foreach (var p in _parts) p.Evaluate(time, float.PositiveInfinity);
        }
    }
}
