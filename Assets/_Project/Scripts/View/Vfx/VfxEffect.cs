using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Root of one effect prefab. Plays every particle system and scripted part under it, then reports when it
    /// is done so a pool can take it back. One-shot effects end after <see cref="duration"/>; looping effects
    /// (auras, projectiles, barriers) run until <see cref="Stop"/> and end once their particles have died.
    /// Effects are authored facing +X; <see cref="SetFacing"/> turns them for a fighter facing left.
    /// </summary>
    public sealed class VfxEffect : MonoBehaviour
    {
        [SerializeField] float duration = 1f;
        [SerializeField] bool loop;
        [Tooltip("Seconds a looping effect keeps rendering after Stop, so live particles can finish.")]
        [SerializeField] float linger = 0.6f;
        [Tooltip("Where the gallery places this effect relative to a fighter's feet (projectiles float at hand height).")]
        [SerializeField] Vector3 previewOffset;
        [Tooltip("Facing left mirrors the effect across the screen, so its back layers stay behind the fighter. " +
                 "Off, it is turned half round instead, which swaps front and back.")]
        [SerializeField] bool mirror;
        [Tooltip("For an impact: the frame at which its paint has opened, and the one at which it begins to go. The pause of a hit is spent between the two.")]
        [SerializeField] float opened, leaves;

        ParticleSystem[] _systems;
        VfxAnimated[] _parts;
        VfxPaintPart[] _paint;
        Light[] _lights;
        bool _held;
        float _time, _running, _alive, _pace = 1f, _speed = 1f;
        bool _driven;
        float _stopTime = float.PositiveInfinity;
        bool _playing;

        public string Id { get; internal set; }
        /// <summary>The sound that began with it. Free to be moved, bent or stopped by whoever drives the effect.</summary>
        public Sound.SoundHandle Sound { get; internal set; }
        public bool Loop => loop;
        public float Duration => duration;
        public bool IsPlaying => _playing;
        /// <summary>Seconds since Play, counting on while the effect is held by <see cref="SetTime"/>.</summary>
        public float Running => _running;
        /// <summary>The same for what goes on by itself, such as burning and boiling edges: in slow motion it keeps moving (<see cref="PaintPace"/>).</summary>
        public float Alive => _alive;
        public bool Mirror { get => mirror; set => mirror = value; }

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

        /// <summary>The paint is open from one 60 fps frame to the other, and waits there while a hit stops the fight.</summary>
        public void OpenBetween(float openedFrame, float leavesFrame)
        {
            opened = openedFrame;
            leaves = leavesFrame;
        }

        /// <summary>The frames between which an impact stays open; (0, 0) for effects that do not wait for a hit.</summary>
        public Vector2 Open => new Vector2(opened, leaves);

        /// <summary>
        /// Told in every picture how many frames the hit still stops the fight for. The paint opens at its own speed, then goes
        /// just fast enough to begin to leave when the fighters are let go, however long the pause is.
        /// </summary>
        public void Wait(int framesLeft)
        {
            if (!_playing || !float.IsPositiveInfinity(_stopTime)) return;
            SetPace(PaceFor(_time * 60f, opened, leaves, framesLeft));
        }

        /// <summary>Share of its own speed at which an impact goes on, <paramref name="frame"/> frames after it began.</summary>
        public static float PaceFor(float frame, float opened, float leaves, int framesLeft) =>
            framesLeft <= 0 || leaves <= opened || frame < opened ? 1f : Mathf.Clamp01((leaves - frame) / framesLeft);

        void SetPace(float pace)
        {
            if (Mathf.Approximately(pace, _pace) && _speed == FightClock.Speed) return;
            _pace = pace;
            _speed = FightClock.Speed;
            foreach (var ps in _systems)
            {
                var main = ps.main;
                main.simulationSpeed = pace * _speed; // what flies hangs in the air as well
            }
        }

        void Cache()
        {
            _systems ??= GetComponentsInChildren<ParticleSystem>(true);
            _parts ??= GetComponentsInChildren<VfxAnimated>(true);
            _paint ??= GetComponentsInChildren<VfxPaintPart>(true);
            _lights ??= GetComponentsInChildren<Light>(true);
        }

        public void SetFacing(bool faceLeft)
        {
            transform.rotation = faceLeft && !mirror ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            if (mirror) transform.localScale = new Vector3(faceLeft ? -1f : 1f, 1f, 1f);
        }

        /// <summary>Paints the effect's solid paint parts and lights in a fighter's colours.</summary>
        public void SetColors(in PaintColors colors)
        {
            Cache();
            foreach (var p in _paint)
            {
                p.SetColors(colors);
                if (_playing) p.Evaluate(_time, _stopTime); // the first picture is already on screen
            }
            foreach (var drops in GetComponentsInChildren<VfxInColors>(true)) drops.SetColors(colors);
            foreach (var l in _lights)
                if (!l.TryGetComponent<VfxLightFlash>(out var flash) || !flash.ownColor) l.color = colors.main;
        }

        /// <summary>
        /// Turns the paint that follows the strike: 0 is level, positive goes up. Call it before <see cref="Fit"/>.
        /// </summary>
        public void Aim(float degrees)
        {
            Cache();
            foreach (var p in _paint) p.Aim(degrees);
        }

        /// <summary>
        /// Suits the paint to what the camera shows from here, near a stage wall above all. Done once, right after the
        /// effect is spawned, and from view data only.
        /// </summary>
        public void Fit(FightCamera view)
        {
            Cache();
            foreach (var p in _paint)
            {
                p.Fit(view);
                if (_playing) p.Evaluate(_time, _stopTime);
            }
        }

        /// <summary>
        /// Puts the scripted parts at a time given by the caller, until <see cref="Stop"/>. An effect tied to a move
        /// follows the move's own frame this way, so it holds during hitstop and freezes with it.
        /// </summary>
        public void SetTime(float seconds)
        {
            if (!_playing || !float.IsPositiveInfinity(_stopTime)) return;
            _driven = true;
            _time = seconds;
            foreach (var p in _parts) p.Evaluate(_time, _stopTime);
        }

        /// <summary>Stops everything about it where it is, drawings, edges and particles, while a hit stops its fighter.</summary>
        public void Hold(bool on)
        {
            if (_held == on) return;
            _held = on;
            foreach (var ps in _systems)
                if (on) ps.Pause(false);
                else if (_playing) ps.Play(false);
        }

        public void Play()
        {
            Cache();
            _held = false;
            SetPace(1f);
            _time = _running = _alive = 0f;
            _driven = false;
            _stopTime = float.PositiveInfinity;
            _playing = true;
            foreach (var ps in _systems)
            {
                ps.Clear(false);
                ps.Play(false);
            }
            foreach (var p in _parts) p.Evaluate(0f, _stopTime);
        }

        /// <summary>Takes the effect off the screen at once.</summary>
        public void Cut()
        {
            if (_playing) Finish();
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

        /// <summary>
        /// Shows one drawing of every paint part for this picture, whatever the time is, so that the graphics card has all of
        /// them before the effect is first needed.
        /// </summary>
        public void WarmDrawing(int index)
        {
            if (!_playing) return;
            foreach (var p in _paint) p.WarmDrawing(index);
        }

        /// <summary>Stops emitting. Live particles finish; the effect then reports Finished.</summary>
        public void Stop()
        {
            if (!_playing || !float.IsPositiveInfinity(_stopTime)) return;
            Cache();
            Hold(false);
            SetPace(1f);
            _stopTime = _time;
            _driven = false;
            Silence();
            foreach (var ps in _systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        void Update()
        {
            if (!_playing) return;
            SetPace(_pace); // slows down with the fight
            if (!_held) { _running += FightClock.Delta; _alive += PaintPace.Delta; }
            if (_driven) return;
            _time += FightClock.Delta * _pace;
            foreach (var p in _parts) p.Evaluate(_time, _stopTime);

            bool done = loop ? _time >= _stopTime + linger : _time >= duration;
            if (done) Finish();
        }

        /// <summary>Ends a looping sound with the effect; one that is played once rings out.</summary>
        internal void Silence()
        {
            if (Sound.Loops) Sound.Stop(0.15f);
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
            _running = _alive = time;
            foreach (var p in _parts) p.Evaluate(time, float.PositiveInfinity);
        }
    }
}
