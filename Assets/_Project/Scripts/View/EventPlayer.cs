using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Hit feel from sim events: sparks at the contact point (sized by damage, coloured by result), camera
    /// shake on heavy hits, Drive Impact and KO, and a screen flash when a super starts. Each event is played
    /// once: under rollback the same event can come back after a re-simulation, so events are keyed by
    /// (frame, type, player, value) and a key already played is skipped (NETWORKING.md section 5.6).
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour
    {
        const int Remembered = 128;
        const int PoolSize = 24;

        [SerializeField] MonoBehaviour eventSource;
        [SerializeField] FightCamera fightCamera;
        [Tooltip("Additive particle material for sparks.")]
        [SerializeField] Material sparkMaterial;
        [Tooltip("Fighter roots, for the camera push-in on a super.")]
        [SerializeField] Transform p1, p2;

        [Header("Feel")]
        [SerializeField] float heavyHitDamage = 900f;
        [SerializeField] float shakePerDamage = 0.00006f;
        [Tooltip("Matches the sim's super freeze (30 frames).")]
        [SerializeField] float superFlashSeconds = 0.5f;

        IMatchEventSource _source;
        readonly long[] _played = new long[Remembered];
        int _playedNext;
        ParticleSystem[] _pool;
        int _poolNext;
        float _flashUntil;
        Color _flashColor;
        Texture2D _white;

        public void Bind(IMatchEventSource source, FightCamera cam, Material spark, Transform fighter1 = null, Transform fighter2 = null)
        {
            p1 = fighter1;
            p2 = fighter2;
            eventSource = source as MonoBehaviour;
            _source = source;
            fightCamera = cam;
            sparkMaterial = spark;
        }

        void Awake()
        {
            _source ??= eventSource as IMatchEventSource;
            for (int i = 0; i < Remembered; i++) _played[i] = long.MinValue;
        }

        void LateUpdate()
        {
            if (_source == null) return;
            for (int i = 0; i < _source.FrameEventCount; i++)
            {
                var e = _source.FrameEvent(i);
                if (!FirstTime(e)) continue;
                Play(e);
            }
        }

        bool FirstTime(in SimEvent e)
        {
            long key = ((long)e.Frame << 24) ^ ((long)e.Type << 16) ^ ((long)e.Player << 12) ^ (e.Value & 0xFFF);
            for (int i = 0; i < Remembered; i++)
                if (_played[i] == key) return false;
            _played[_playedNext] = key;
            _playedNext = (_playedNext + 1) % Remembered;
            return true;
        }

        void Play(in SimEvent e)
        {
            Vector3 at = SimSpace.ToWorld(e.X, e.Y);
            switch (e.Type)
            {
                case SimEventType.Hit:
                {
                    float size = Mathf.Lerp(0.35f, 1.1f, Mathf.Clamp01(e.Value / 1500f));
                    Spark(at, new Color(1f, 0.65f, 0.2f), size, 10 + e.Value / 60);
                    if (e.Value >= heavyHitDamage) Shake(e.Value * shakePerDamage, 0.18f);
                    break;
                }
                case SimEventType.Block:
                    Spark(at, new Color(0.35f, 0.7f, 1f), 0.45f, 8);
                    break;
                case SimEventType.Parry:
                    Spark(at, new Color(0.3f, 1f, 0.9f), 1.1f, 24);
                    break;
                case SimEventType.Armor:
                    Spark(at, Color.white, 0.8f, 14);
                    Shake(0.05f, 0.12f);
                    break;
                case SimEventType.WallSplat:
                case SimEventType.Crumple:
                    Shake(0.14f, 0.3f);
                    break;
                case SimEventType.KO:
                    Shake(0.22f, 0.45f);
                    Flash(new Color(1f, 1f, 1f, 0.5f), 0.25f);
                    break;
                case SimEventType.SuperStart:
                    Flash(new Color(0f, 0f, 0f, 0.6f), superFlashSeconds);
                    if (fightCamera != null && (e.Player == 0 ? p1 : p2) is Transform who) fightCamera.Focus(who, superFlashSeconds);
                    break;
                case SimEventType.Burnout:
                    Flash(new Color(0.3f, 0.3f, 0.3f, 0.35f), 0.2f);
                    break;
            }
        }

        void Shake(float amplitude, float seconds)
        {
            if (fightCamera != null) fightCamera.Shake(amplitude, seconds);
        }

        void Flash(Color color, float seconds)
        {
            _flashColor = color;
            _flashUntil = Time.unscaledTime + seconds;
        }

        void OnGUI()
        {
            float left = _flashUntil - Time.unscaledTime;
            if (left <= 0f) return;
            if (_white == null) _white = Texture2D.whiteTexture;
            var c = _flashColor;
            c.a *= Mathf.Clamp01(left / 0.15f);
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _white);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ sparks

        void Spark(Vector3 at, Color color, float size, int count)
        {
            if (sparkMaterial == null) return;
            _pool ??= BuildPool();
            var ps = _pool[_poolNext];
            _poolNext = (_poolNext + 1) % PoolSize;
            ps.transform.position = at + new Vector3(0f, 0f, -0.3f);
            var main = ps.main;
            main.startColor = color;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.15f, size * 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f * size, 7f * size);
            ps.Emit(count);

            // A bright core flash for the first frames.
            var core = new ParticleSystem.EmitParams { startColor = Color.Lerp(color, Color.white, 0.6f), startSize = size, startLifetime = 0.08f, velocity = Vector3.zero };
            ps.Emit(core, 1);
        }

        ParticleSystem[] BuildPool()
        {
            var pool = new ParticleSystem[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Spark");
                go.transform.SetParent(transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.5f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                main.gravityModifier = 0.6f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.useUnscaledTime = true;
                main.maxParticles = 64;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.05f;
                var sizeOverLife = ps.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = sparkMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.04f;
                renderer.lengthScale = 1.5f;
                pool[i] = ps;
            }
            return pool;
        }
    }
}
