using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>A sound that is playing. Safe to keep: once it is over, or its voice plays something else, calls do nothing.</summary>
    public readonly struct SoundHandle
    {
        readonly SoundVoice _voice;
        readonly int _take;
        internal SoundHandle(SoundVoice voice) { _voice = voice; _take = voice.Take; }

        public bool IsPlaying => _voice != null && _voice.Take == _take && _voice.Busy;
        internal bool Loops => IsPlaying && _voice.Entry.loop;
        public void Stop(float fade = 0.1f) { if (IsPlaying) _voice.Leave(fade); }
        /// <summary>Louder or quieter than it was started, 1 being its own volume.</summary>
        public void SetVolume(float volume) { if (IsPlaying) _voice.Volume = volume; }
        public void SetPitch(float pitch) { if (IsPlaying) _voice.Pitch = pitch; }
        /// <summary>The second of the clip it is at. Only for clips played at their own pitch.</summary>
        public float Seconds
        {
            get => IsPlaying ? _voice.Source.time : 0f;
            set { if (IsPlaying && value >= 0f && value < _voice.Source.clip.length) _voice.Source.time = value; }
        }
        public float Length => IsPlaying ? _voice.Source.clip.length : 0f;
        public void MoveTo(Vector3 at) { if (IsPlaying) _voice.Pan = GameSound.PanOf(at); }
        public void SetPan(float pan) { if (IsPlaying) _voice.Pan = pan; }
    }

    /// <summary>One of the pooled players.</summary>
    sealed class SoundVoice
    {
        public AudioSource Source;
        public SoundBank.Entry Entry;
        public SoundArea Area;
        public int Take;
        public bool Busy, Paused;
        public float Volume, Pan, Pitch, Own, Started;
        float _fade, _fadePerSecond;

        public void Begin(SoundBank.Entry entry, SoundArea area, AudioClip clip, AudioMixerGroup group, float volume, float pan, float fadeIn, float chance = 0.5f)
        {
            Take++;
            Entry = entry;
            Area = area;
            Volume = volume;
            Pan = pan;
            Pitch = 1f;
            Own = entry.pitch * (1f + (chance * 2f - 1f) * entry.spread);
            Started = Time.unscaledTime;
            _fade = fadeIn > 0f ? 0f : 1f;
            _fadePerSecond = fadeIn > 0f ? 1f / fadeIn : 0f;
            Busy = true;
            Paused = false;
            Source.clip = clip;
            Source.loop = entry.loop;
            Source.outputAudioMixerGroup = group;
            Apply();
            Source.Play();
        }

        public void Leave(float seconds)
        {
            if (seconds <= 0f || Paused) { End(); return; }
            _fadePerSecond = -1f / seconds;
        }

        public void End()
        {
            Busy = Paused = false;
            if (Source == null) return;
            Source.Stop();
            Source.clip = null;
        }

        public void Step(float seconds, bool paused)
        {
            if (paused != Paused)
            {
                Paused = paused;
                if (paused) Source.Pause(); else Source.UnPause();
            }
            if (Paused) return;
            if (!Source.isPlaying) { End(); return; }
            _fade = Mathf.Clamp01(_fade + _fadePerSecond * seconds);
            if (_fade <= 0f && _fadePerSecond < 0f) { End(); return; }
            Apply();
        }

        /// <summary>How low the pitch of a fight sound goes when the fight nearly stands still.</summary>
        const float Lowest = 0.62f;

        void Apply()
        {
            Source.volume = Entry.volume * Volume * _fade;
            Source.panStereo = Mathf.Clamp(Pan, -1f, 1f);
            Source.pitch = Own * Pitch * (Entry.slows ? Mathf.Lerp(Lowest, 1f, FightClock.Speed) : 1f);
        }
    }

    /// <summary>
    /// Every sound of the game goes through here. Sounds are found by area and id in the banks under Resources/Sound; an id without a
    /// clip is simply silent, so code can ask for a sound before it is made. Pure presentation: nothing here is read by the simulation.
    /// <code>
    /// GameSound.Play(SoundArea.Menu, "Move");
    /// GameSound.PlayAt(SoundArea.Moves, "Punch_Heavy", fist.position);
    /// if (GameSound.Once(SoundMemory.Key(state.Frame, player, 7))) ...   // read from the state instead of an event
    /// var fire = GameSound.Play(SoundArea.Effects, "Ren_Burn");          // a loop, by its sheet
    /// fire.Stop(0.2f);
    /// </code>
    /// </summary>
    [DefaultExecutionOrder(1100)] // after everything that may play a sound in this picture
    public sealed class GameSound : MonoBehaviour
    {
        const int Voices = 40;
        /// <summary>The same effect again within 8 frames, as in a quick row of hits, is 4 dB quieter, so that they do not pile up. Moves set their own levels.</summary>
        const float Repeat = 8.5f / 60f, RepeatShare = 0.63f;

        /// <summary>Frames that have the same take: the other side may hear a sound a frame earlier or later.</summary>
        const int Alike = 16;

        static GameSound _host;
        static readonly string[] AreaNames = System.Enum.GetNames(typeof(SoundArea));

        readonly SoundBank[] _banks = new SoundBank[AreaNames.Length];
        readonly AudioMixerGroup[] _groups = new AudioMixerGroup[AreaNames.Length];
        readonly List<SoundVoice> _voices = new List<SoundVoice>();
        readonly Dictionary<SoundBank.Entry, (float at, int take)> _last = new Dictionary<SoundBank.Entry, (float, int)>();
        readonly Dictionary<SoundBank.Entry, int> _count = new Dictionary<SoundBank.Entry, int>(); // played this match
        readonly SoundMemory _memory = new SoundMemory();
        readonly RollbackEcho _echo = new RollbackEcho();
        AudioMixer _mixer;
        MasterLimiter _limiter;

        /// <summary>How excited the music is; effects and blows push it.</summary>
        public static MusicEnergy Energy { get; } = new MusicEnergy();

        /// <summary>The fight stands still behind a menu, and its sounds with it.</summary>
        public static bool FightPaused { get; set; }

        /// <summary>The area belongs to the fight: it stops with it and is cut when a new one begins.</summary>
        public static bool OfTheFight(SoundArea area) => area >= SoundArea.Moves;

        static GameSound Host
        {
            get
            {
                if (_host != null || !Application.isPlaying) return _host;
                var go = new GameObject("Game Sound");
                DontDestroyOnLoad(go);
                return _host = go.AddComponent<GameSound>();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            _host = null;
            FightPaused = false;
            FightFrame = 0;
            Energy.Floor = 0f;
            Energy.Reset();
        }

        void Awake()
        {
            _mixer = Resources.Load<AudioMixer>("Sound/GameMixer");
            for (int i = 0; i < AreaNames.Length; i++)
            {
                _banks[i] = Resources.Load<SoundBank>("Sound/" + AreaNames[i]);
                var found = _mixer != null ? _mixer.FindMatchingGroups(AreaNames[i]) : null;
                _groups[i] = found != null && found.Length > 0 ? found[0] : null;
            }
        }

        // ---------------------------------------------------------------- playing

        /// <param name="pan">-1 on the left, 1 on the right.</param>
        /// <param name="fadeIn">Seconds, for loops.</param>
        public static SoundHandle Play(SoundArea area, string id, float volume = 1f, float pan = 0f, float fadeIn = 0f)
        {
            var host = Host;
            return host != null ? host.Begin(area, id, volume, pan, fadeIn) : default;
        }

        /// <summary>A volume from decibels: 0 is the sound's own, -6 about half.</summary>
        public static float Db(float db) => Mathf.Pow(10f, db / 20f);

        /// <summary>From where something is in the picture: the camera of a fight cuts and turns, so sounds stand where they are seen.</summary>
        public static SoundHandle PlayAt(SoundArea area, string id, Vector3 at, float volume = 1f, float fadeIn = 0f) =>
            Play(area, id, volume, PanOf(at), fadeIn);

        /// <summary>True the first time this match; see <see cref="SoundMemory.Key(int, int, int)"/>. Needed for whatever is not played from an event.</summary>
        public static bool Once(long key) => Host == null || _host._memory.First(key);

        /// <summary>A clip exists for the id.</summary>
        public static bool Has(SoundArea area, string id) => Host != null && _host._banks[(int)area] != null && _host._banks[(int)area].Get(id) != null;

        /// <summary>A new match: whatever is left of the last fight goes, and every frame may be heard again.</summary>
        public static void CutFight()
        {
            if (_host == null) return;
            foreach (var v in _host._voices) if (v.Busy && OfTheFight(v.Area)) v.End();
            _host._memory.Forget();
            _host._echo.Forget();
            _host._last.Clear();
            _host._count.Clear();
        }

        /// <summary>The last frames of the fight have run again: what they play a second time is not heard twice. For moves and effects alike.</summary>
        /// <param name="from">The first frame of the fight that has run again.</param>
        public static void RolledBack(int from)
        {
            if (_host != null) _host._echo.RolledBack(from);
        }

        /// <summary>The frame of the fight that what is played now belongs to: the event's, or the one in the picture. Set by <see cref="EventPlayer"/>.</summary>
        public static int FightFrame { get; set; }

        public static void StopArea(SoundArea area, float fade = 0.2f)
        {
            if (_host == null) return;
            foreach (var v in _host._voices) if (v.Busy && v.Area == area) v.Leave(fade);
        }

        /// <summary>Half way to one side at the edge of the picture, so that nothing is ever heard on one ear only.</summary>
        internal static float PanOf(Vector3 at)
        {
            var eye = Camera.main;
            if (eye == null) return 0f;
            var seen = eye.WorldToViewportPoint(at);
            return seen.z <= 0f ? 0f : Mathf.Clamp((seen.x - 0.5f) * 1.1f, -0.6f, 0.6f);
        }

        internal static AudioMixerGroup GroupOf(SoundArea area) => Host != null ? _host._groups[(int)area] : null;
        internal static SoundBank.Entry EntryOf(SoundArea area, string id) => Host != null && _host._banks[(int)area] != null ? _host._banks[(int)area].Get(id) : null;

        SoundHandle Begin(SoundArea area, string id, float volume, float pan, float fadeIn)
        {
            var bank = _banks[(int)area];
            var e = bank != null ? bank.Get(id) : null;
            if (e == null || e.clips == null || e.clips.Length == 0) return default;
            bool fight = OfTheFight(area) && !e.loop; // a loop ends with what it belongs to and may begin again
            if (fight && _echo.Is(e, pan, FightFrame, out int heard)) return _voices[heard].Busy && _voices[heard].Entry == e ? new SoundHandle(_voices[heard]) : default;
            _last.TryGetValue(e, out var last);
            if (last.at > 0f && Time.unscaledTime - last.at < e.gap) return default;
            if (area == SoundArea.Effects && last.at > 0f && Time.unscaledTime - last.at < Repeat) volume *= RepeatShare;
            var voice = Free(e);
            if (voice == null) return default;
            // the same take and pitch on both sides of an online match: in the fight by its frame, else by how many there have been
            _count.TryGetValue(e, out int count);
            _count[e] = count + 1;
            int name = MatchChance.Of(e.id), which = fight && area != SoundArea.Intros ? FightFrame / Alike : count;
            int take = MatchChance.Pick(e.clips.Length, name, which);
            if (take == last.take && last.at > 0f) take = (take + 1) % e.clips.Length; // never twice in a row
            _last[e] = (Time.unscaledTime, take);
            voice.Begin(e, area, e.clips[take], _groups[(int)area], volume, pan, fadeIn, MatchChance.Value(name, which, 1));
            if (fight) _echo.Heard(e, pan, _voices.IndexOf(voice), FightFrame);
            Energy.Push(e.push);
            Energy.Duck(e.duck, e.duckSeconds);
            return new SoundHandle(voice);
        }

        /// <summary>A voice for a sound: its own oldest when it has enough already, else a free one, else the oldest of all that is not a loop.</summary>
        SoundVoice Free(SoundBank.Entry e)
        {
            SoundVoice free = null, own = null, oldest = null;
            int playing = 0;
            foreach (var v in _voices)
            {
                if (!v.Busy) { free ??= v; continue; }
                if (v.Entry == e)
                {
                    playing++;
                    if (own == null || v.Started < own.Started) own = v;
                }
                if (!v.Entry.loop && (oldest == null || v.Started < oldest.Started)) oldest = v;
            }
            if (playing >= Mathf.Max(1, e.voices)) { own.End(); return own; }
            if (free != null) return free;
            if (_voices.Count >= Voices) { oldest?.End(); return oldest; }
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            var made = new SoundVoice { Source = source };
            _voices.Add(made);
            return made;
        }

        void LateUpdate()
        {
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            foreach (var v in _voices) if (v.Busy) v.Step(seconds, FightPaused && OfTheFight(v.Area));
            if (!FightPaused) Energy.Step(seconds);
            if (_limiter != null) return;
            var ears = FindFirstObjectByType<AudioListener>();
            if (ears != null) _limiter = ears.gameObject.AddComponent<MasterLimiter>();
        }
    }
}
