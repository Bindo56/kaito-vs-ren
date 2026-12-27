using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// The music. The menus have a piece for each kind of screen. The fight music is a few stems of the same length that run in step;
    /// how loud each one is depends on <see cref="GameSound.Energy"/>, so it grows from a quiet pulse to the whole band and back
    /// without ever losing the beat. Tunes fade over into each other.
    /// </summary>
    public sealed class GameMusic : MonoBehaviour
    {
        public enum Tune { None, Menu, Select, Options, Fight }

        /// <summary>One layer: silent up to a level of energy, at full from another one on.</summary>
        readonly struct Stem
        {
            public readonly string Id;
            public readonly float From, Full;
            public Stem(string id, float from, float full) { Id = id; From = from; Full = full; }
            public float At(float level) => Full <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(From, Full, level));
        }

        /// <summary>The clip of a menu screen's tune in Audio/Music.</summary>
        public static string ClipOf(Tune tune) => "Tune_" + tune;

        static readonly Stem[] FightStems = { new Stem("Fight_Calm", 0f, 0f), new Stem("Fight_Drive", 0.22f, 0.48f), new Stem("Fight_Peak", 0.58f, 0.82f) };

        /// <summary>Stems start this much later than asked for, all on the same sample.</summary>
        const double Lead = 0.08;
        const float FadeSeconds = 0.7f, Muffled = 700f, Clear = 22000f;
        /// <summary>The whole fight music is this much quieter while nothing happens.</summary>
        const float QuietShare = 0.62f;

        sealed class Band
        {
            public Stem[] Stems;
            public AudioSource[] Sources;
            public AudioLowPassFilter[] Filters;
            public float[] Loud, Own;
            public float Fade;
            public bool Playing;
            /// <summary>Goes on where it stopped when its screen comes back. The fight music starts over.</summary>
            public bool GoesOn;
        }

        static GameMusic _host;
        Band _menu, _select, _options, _fight;
        float _cutoff = Clear;

        /// <summary>What plays now, or fades in.</summary>
        public static Tune Playing { get; private set; }
        /// <summary>Behind a menu, or while a super holds the fight: only the low notes come through.</summary>
        public static bool Muffle { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { _host = null; Playing = Tune.None; Muffle = false; }

        public static void Show(Tune tune)
        {
            if (!Application.isPlaying || tune == Playing) return;
            if (_host == null)
            {
                var go = new GameObject("Game Music");
                DontDestroyOnLoad(go);
                _host = go.AddComponent<GameMusic>();
            }
            Playing = tune;
        }

        /// <summary>How loud a stem of the fight music is at a level of energy: 0 the quiet one, 1 the band, 2 everything.</summary>
        public static float FightStem(int stem, float level) => FightStems[stem].At(level) * Mathf.Lerp(QuietShare, 1f, Mathf.Clamp01(level * 1.2f));

        void Awake()
        {
            _menu = OfAScreen(Tune.Menu);
            _select = OfAScreen(Tune.Select);
            _options = OfAScreen(Tune.Options);
            _fight = Make(FightStems);
        }

        Band OfAScreen(Tune tune)
        {
            var b = Make(new[] { new Stem(ClipOf(tune), 0f, 0f) });
            b.GoesOn = true;
            return b;
        }

        Band Make(Stem[] stems)
        {
            var b = new Band { Stems = stems, Sources = new AudioSource[stems.Length], Filters = new AudioLowPassFilter[stems.Length], Loud = new float[stems.Length], Own = new float[stems.Length] };
            for (int i = 0; i < stems.Length; i++)
            {
                var entry = GameSound.EntryOf(SoundArea.Music, stems[i].Id);
                if (entry == null) continue;
                var go = new GameObject(stems[i].Id); // a filter works on everything on its object
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = true;
                s.clip = entry.clips[0];
                s.priority = 0;
                s.outputAudioMixerGroup = GameSound.GroupOf(SoundArea.Music);
                b.Sources[i] = s;
                b.Filters[i] = go.AddComponent<AudioLowPassFilter>();
                b.Filters[i].cutoffFrequency = Clear;
                b.Own[i] = entry.volume;
            }
            return b;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _cutoff = Mathf.Lerp(_cutoff, Muffle ? Muffled : Clear, 1f - Mathf.Exp(-dt / (Muffle ? 0.05f : 0.25f)));
            Run(_menu, Playing == Tune.Menu, dt);
            Run(_select, Playing == Tune.Select, dt);
            Run(_options, Playing == Tune.Options, dt);
            Run(_fight, Playing == Tune.Fight, dt);
        }

        void Run(Band b, bool on, float dt)
        {
            if (on && !b.Playing)
            {
                b.Playing = true;
                b.Fade = 0f;
                double at = AudioSettings.dspTime + Lead;
                foreach (var s in b.Sources) if (s != null) { s.volume = 0f; if (!b.GoesOn) s.timeSamples = 0; s.PlayScheduled(at); }
            }
            if (!b.Playing) return;
            b.Fade = Mathf.MoveTowards(b.Fade, on ? 1f : 0f, dt / FadeSeconds);
            if (!on && b.Fade <= 0f)
            {
                b.Playing = false;
                foreach (var s in b.Sources) if (s != null) { if (b.GoesOn) s.Pause(); else s.Stop(); }
                return;
            }
            var energy = GameSound.Energy;
            for (int i = 0; i < b.Stems.Length; i++)
            {
                if (b.Sources[i] == null) continue;
                b.Loud[i] = (b == _fight ? FightStem(i, energy.Level) : 1f) * energy.Room;
                b.Sources[i].volume = b.Own[i] * b.Loud[i] * b.Fade;
                b.Filters[i].cutoffFrequency = _cutoff;
            }
        }
    }
}
