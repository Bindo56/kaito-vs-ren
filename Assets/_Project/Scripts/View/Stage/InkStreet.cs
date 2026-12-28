using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Stage
{
    /// <summary>
    /// The black and white ink street: what it does while the fight is on. The tram comes past, the crowd gets excited, a hard hit
    /// shakes the signs, blows up birds and pages and leaves paint on the floor, and a super turns the whole street into white
    /// lines on black. Pure presentation: it is told what happened (<see cref="Strike"/>, <see cref="Negative"/>) and never asks the sim.
    /// Nearly all of the motion is in the shader (InkMotion.hlsl); this only sets the few numbers it depends on.
    /// </summary>
    [ExecuteAlways, DefaultExecutionOrder(1050)] // after the camera has moved, before the split picture is taken
    public sealed class InkStreet : MonoBehaviour
    {
        /// <summary>How the street is shown.</summary>
        public enum Mood
        {
            /// <summary>By day, red only high up, so that it stays clear of the fighters.</summary>
            Fight,
            /// <summary>By day, with all of its red: the first entrance.</summary>
            Entrance,
            /// <summary>White lines on black, for an entrance that has lamps of its own.</summary>
            Night,
            /// <summary>Not there: a shot before a plain colour.</summary>
            Away,
        }

        /// <summary>The street of the scene, or null.</summary>
        public static InkStreet Current { get; private set; }

        [SerializeField] GameObject parts;
        [Tooltip("Runs along x; its front is at its own x = 0.")]
        [SerializeField] Transform tram;
        [Tooltip("Parts that the shader moves out of the bounds of their mesh.")]
        [SerializeField] Renderer[] wanderers;
        [SerializeField] Mesh splatMesh;
        [SerializeField] Material splatMaterial;
        [Tooltip("Pitch and yaw of the light the street is drawn in; that of the scene, which entrances turn.")]
        [SerializeField] Vector2 sun = new Vector2(45f, -30f);

        [Header("Feel")]
        [Tooltip("Seconds between two trams, from and to.")]
        [SerializeField] Vector2 tramEvery = new Vector2(14f, 24f);
        [SerializeField] float tramSpeed = 7.5f;
        [Tooltip("Share of the crowd that is on its feet when nothing happens.")]
        [SerializeField, Range(0f, 1f)] float calmCrowd = 0.18f;
        [Tooltip("Strength of a hit, 1 for a Drive Impact, from which birds and pages fly and speed lines are drawn.")]
        [SerializeField] float hardHit = 0.65f;
        [Tooltip("Strength of a hit from which it leaves paint on the floor.")]
        [SerializeField] float paintHit = 0.2f;

        const float TramFrom = -24f, TramTo = 36f, FirstTram = 5f;
        /// <summary>Seconds after which the birds sit again and the next hard hit may send them up.</summary>
        public const float Quiet = 13.5f;
        const float LineSeconds = 0.32f, FarClip = 320f;
        const int Splats = 18;
        const float OutSeconds = 0.10f, DrySeconds = 0.7f;

        static readonly int TimeId = Shader.PropertyToID("_InkTime"), GustId = Shader.PropertyToID("_InkGust"), RattleId = Shader.PropertyToID("_InkRattle"),
            CheerId = Shader.PropertyToID("_InkCheer"), BurstId = Shader.PropertyToID("_InkBurst"), SunId = Shader.PropertyToID("_InkSun"),
            SlideId = Shader.PropertyToID("_InkSlide"), FightId = Shader.PropertyToID("_InkFight"), NightId = Shader.PropertyToID("_InkNight"),
            FlipId = Shader.PropertyToID("_InkFlip"), SpeedId = Shader.PropertyToID("_InkSpeed"),
            MainId = Shader.PropertyToID("_Main"), SecondId = Shader.PropertyToID("_Second"), WhichId = Shader.PropertyToID("_Which"),
            GrowId = Shader.PropertyToID("_Grow"), DryId = Shader.PropertyToID("_Dry");

        struct Splat
        {
            public MeshRenderer Renderer;
            public float Born, Gone;
            public Color Main, Second;
            public int Which;
        }

        readonly List<Splat> _splats = new List<Splat>();
        int _nextSplat;
        MaterialPropertyBlock _block;
        float _time, _gust, _rattle, _cheer, _burst = 1000f, _nextTram = FirstTram;
        int _trams;
        float _lines;
        Vector2 _linesAt;
        bool _negative;
        float _flipped = -1f; // seconds since it began to turn, or since it began to turn back; negative when it is over
        Vector3 _flipFrom;
        Camera _eye;
        Vector3 _eyeAt;
        Quaternion _eyeTurn;
        Vector2 _slide;

        public Mood Shown { get; private set; }
        /// <summary>True while the street is, or is turning, white on black for a super.</summary>
        public bool IsNegative => _negative;
        /// <summary>The share of the crowd that is on its feet, 0 to 1.</summary>
        public float Cheer => Mathf.Max(calmCrowd, _cheer);
        /// <summary>How hard the signs shake, 0 to 1.</summary>
        public float Rattle => _rattle;
        /// <summary>Where the front of the tram is on x while one comes past, otherwise null.</summary>
        public float? TramAt => tram != null && tram.gameObject.activeSelf && Shown == Mood.Fight ? tram.localPosition.x : (float?)null;
        /// <summary>Seconds since birds and pages were last blown up.</summary>
        public float SinceBurst => _burst;
        /// <summary>Splats of paint on the floor right now.</summary>
        public int PaintOnFloor
        {
            get
            {
                int n = 0;
                foreach (var s in _splats) if (s.Renderer != null && s.Renderer.enabled && s.Gone < 0f) n++;
                return n;
            }
        }

        void OnEnable()
        {
            Current = this;
            if (wanderers != null)
                foreach (var r in wanderers)
                    if (r != null) r.localBounds = new Bounds(new Vector3(0f, 5f, 30f), new Vector3(90f, 60f, 110f));
            Send();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        // ---------------------------------------------------------------- what it is told

        /// <summary>A match begins: the street starts its day over, so that it is the same one on both sides of an online match.</summary>
        public void Begin()
        {
            Clean(true);
            _time = _gust = _rattle = _cheer = _lines = 0f;
            _burst = 1000f;
            _nextTram = FirstTram;
            _trams = 0;
            _nextSplat = 0;
        }

        /// <summary>How the street is shown from now on; an entrance calls this for every picture.</summary>
        public void Show(Mood mood)
        {
            if (mood == Shown) return;
            Shown = mood;
            if (parts != null) parts.SetActive(mood != Mood.Away);
            if (mood != Mood.Fight)
            {
                Clean(true);
                _nextTram = _time + FirstTram;
                _negative = false;
                _flipped = -1f;
                _lines = 0f;
            }
            Send();
        }

        /// <summary>
        /// Somebody was hit at a point. <paramref name="strength"/> is 1 for a Drive Impact and about 0.1 for a jab,
        /// <paramref name="ahead"/> the way the blow went on x. A blocked hit moves the street, but leaves no paint.
        /// </summary>
        public void Strike(Vector3 at, float strength, float ahead, Color main, Color second, bool blocked = false, int frame = 0)
        {
            _cheer = Mathf.Clamp01(Mathf.Max(_cheer, calmCrowd) + 0.35f * strength);
            _rattle = Mathf.Max(_rattle, Mathf.Clamp01(strength * 1.1f - 0.15f));
            _gust = Mathf.Max(_gust, Mathf.Clamp01(strength - 0.2f));
            if (strength >= hardHit)
            {
                if (_burst > Quiet) _burst = 0f;
                _lines = Mathf.Clamp01(0.55f + 0.4f * strength);
                if (Eye != null) _linesAt = Eye.WorldToViewportPoint(at);
            }
            if (blocked || strength < paintHit) return;
            int count = strength >= hardHit ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float Chance(float from, float to, int part) => MatchChance.Range(from, to, PaintChance, frame, i * 8 + part);
                float far = i * Chance(0.45f, 0.8f, 0) + Chance(0.1f, 0.5f, 1);
                var floor = new Vector3(at.x + ahead * far, 0f, Chance(-1.5f, 1.1f, 2));
                Paint(floor, Mathf.Clamp(0.35f + 0.75f * strength, 0.4f, 1.3f) * (i == 0 ? 1f : Chance(0.4f, 0.7f, 3)), main, second,
                    Chance(0f, 360f, 4), MatchChance.Pick(4, PaintChance, frame, i * 8 + 5));
            }
        }

        /// <summary>A round has been won: everybody is on their feet.</summary>
        public void KnockOut()
        {
            _cheer = 1.6f; // stays full for a while
            if (_burst > Quiet) _burst = 0f;
        }

        /// <summary>White lines on black while a super lasts, spreading from where it began; call it for every picture.</summary>
        public void Negative(bool on, Vector3 from = default)
        {
            if (on == _negative) return;
            _negative = on;
            _flipped = 0f;
            if (on) _flipFrom = from;
        }

        /// <summary>Takes the paint off the floor: at once, or drying up.</summary>
        public void Clean(bool now = false)
        {
            for (int i = 0; i < _splats.Count; i++)
            {
                var s = _splats[i];
                if (s.Renderer == null || !s.Renderer.enabled) continue;
                if (now) s.Renderer.enabled = false;
                else if (s.Gone < 0f) s.Gone = _time;
                _splats[i] = s;
            }
        }

        // ---------------------------------------------------------------- every picture

        void LateUpdate()
        {
            if (Application.isPlaying) Advance(FightClock.Delta);
            Follow();
            Send();
        }

        /// <summary>Goes on by some seconds of the fight.</summary>
        public void Advance(float seconds)
        {
            _time += seconds;
            _burst += seconds;
            _gust = Mathf.MoveTowards(_gust, 0f, seconds * 0.8f);
            _rattle = Mathf.MoveTowards(_rattle, 0f, seconds * 2.2f);
            _cheer = Mathf.MoveTowards(_cheer, 0f, seconds * 0.16f);
            _lines = Mathf.MoveTowards(_lines, 0f, seconds / LineSeconds);
            if (_flipped >= 0f)
            {
                _flipped += seconds;
                if (!_negative && Spread >= Everywhere) _flipped = -1f;
            }
            MoveTram(seconds);
            DrawSplats();
        }

        const float Everywhere = 900f;
        /// <summary>Metres that the ink has spread: slow enough at the fighters to be seen, at the horizon a moment later.</summary>
        float Spread => Mathf.Min(Everywhere, 0.8f * Mathf.Exp(_flipped * 17f));

        /// <summary>No tram comes past while a finisher plays: it would drive through the picture.</summary>
        public bool TramWaits { get; set; }

        void MoveTram(float seconds)
        {
            if (tram == null) return;
            if (TramWaits) _nextTram = _time + FirstTram;
            bool runs = Shown == Mood.Fight && _time >= _nextTram;
            if (tram.gameObject.activeSelf != runs) tram.gameObject.SetActive(runs);
            if (!runs)
            {
                tram.localPosition = new Vector3(TramFrom, 0f, 0f);
                return;
            }
            float x = tram.localPosition.x + tramSpeed * seconds;
            // the light sway of an old car on its rails
            tram.localPosition = new Vector3(x, 0.012f * Mathf.Abs(Mathf.Sin(_time * 9f)), 0f);
            if (x > TramTo) _nextTram = _time + MatchChance.Range(tramEvery.x, tramEvery.y, TramChance, _trams++);
        }

        Camera Eye
        {
            get
            {
                if (_eye == null)
                {
                    _eye = Camera.main;
                    if (_eye != null)
                    {
                        _eye.farClipPlane = Mathf.Max(_eye.farClipPlane, FarClip); // the sky is further away than an empty room was
                        _eyeAt = _eye.transform.position;
                        _eyeTurn = _eye.transform.rotation;
                    }
                }
                return _eye;
            }
        }

        /// <summary>Dots and hatching go along with the houses when the camera moves, as if they were drawn on them; a cut starts them anew.</summary>
        void Follow()
        {
            if (Eye == null) return;
            const float HouseDistance = 12f;
            var t = _eye.transform;
            Vector3 was = _eye.WorldToViewportPoint(_eyeAt + _eyeTurn * Vector3.forward * HouseDistance);
            var moved = new Vector2((was.x - 0.5f) * _eye.aspect, was.y - 0.5f) * 1080f;
            _slide = was.z > 0f && moved.sqrMagnitude < 200f * 200f ? _slide - moved : Vector2.zero;
            _eyeAt = t.position;
            _eyeTurn = t.rotation;
        }

        void Send()
        {
            Shader.SetGlobalFloat(TimeId, _time);
            Shader.SetGlobalFloat(GustId, _gust);
            Shader.SetGlobalFloat(RattleId, _rattle);
            Shader.SetGlobalFloat(CheerId, Mathf.Clamp01(Cheer));
            Shader.SetGlobalFloat(BurstId, _burst);
            Shader.SetGlobalVector(SunId, -(Quaternion.Euler(sun.x, sun.y, 0f) * Vector3.forward));
            Shader.SetGlobalVector(SlideId, _slide);
            Shader.SetGlobalFloat(FightId, Shown == Mood.Fight ? 1f : 0f);
            Shader.SetGlobalFloat(NightId, Shown == Mood.Night ? 1f : 0f);
            float spread = _flipped < 0f ? 0f : _negative ? Spread : -Spread;
            Shader.SetGlobalVector(FlipId, new Vector4(_flipFrom.x, _flipFrom.y, _flipFrom.z, spread));
            Shader.SetGlobalVector(SpeedId, new Vector4(_linesAt.x, _linesAt.y, _lines, Mathf.Floor(_time * 20f) % 64f));
        }

        // ---------------------------------------------------------------- paint on the floor

        const int PaintChance = 1, TramChance = 2;

        void Paint(Vector3 at, float size, Color main, Color second, float turn, int which)
        {
            if (splatMesh == null || splatMaterial == null) return;
            if (_splats.Count < Splats)
            {
                var go = new GameObject("Floor Paint");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = splatMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = splatMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                _splats.Add(new Splat { Renderer = r });
                _nextSplat = _splats.Count - 1;
            }
            var s = _splats[_nextSplat];
            // each a little higher than the one before it, so that they never fight over the same depth
            var place = new Vector3(at.x, 0.016f + 0.0006f * _nextSplat, at.z);
            s.Renderer.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, turn, 0f));
            s.Renderer.transform.localScale = new Vector3(size, 1f, size);
            s.Renderer.enabled = true;
            s.Born = _time;
            s.Gone = -1f;
            s.Main = main;
            s.Second = second;
            s.Which = which;
            _splats[_nextSplat] = s;
            _nextSplat = (_nextSplat + 1) % Splats;
        }

        void DrawSplats()
        {
            _block ??= new MaterialPropertyBlock();
            for (int i = 0; i < _splats.Count; i++)
            {
                var s = _splats[i];
                if (s.Renderer == null || !s.Renderer.enabled) continue;
                float dry = s.Gone < 0f ? 0f : (_time - s.Gone) / DrySeconds;
                if (dry >= 1f) { s.Renderer.enabled = false; continue; }
                _block.SetColor(MainId, s.Main);
                _block.SetColor(SecondId, s.Second);
                _block.SetFloat(WhichId, s.Which);
                _block.SetFloat(GrowId, Mathf.Clamp01((_time - s.Born) / OutSeconds));
                _block.SetFloat(DryId, dry);
                s.Renderer.SetPropertyBlock(_block);
            }
        }
    }
}
