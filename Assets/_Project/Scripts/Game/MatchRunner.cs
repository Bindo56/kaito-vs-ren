using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Stage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The only MonoBehaviour in the gameplay loop. Runs the sim at a fixed 60 Hz from an accumulator in
    /// Update (at most 4 catch-up ticks per rendered frame, so a hitch slows the game instead of spiralling),
    /// samples each input source once per tick, then hands the newest state to the views.
    /// In SyncTest mode every tick is also rolled back and re-simulated to prove determinism. In loopback
    /// rollback mode both players run their own <see cref="RollbackSession"/> over a simulated network with
    /// latency, jitter and loss, and the screen shows P1's machine: online play without a second PC.
    /// An online match runs one session over the real connection, with this machine's player on either side.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MatchRunner : MonoBehaviour, IMatchStateProvider, IMatchStateSource, IMatchEventSource
    {
        const double TickSeconds = 1.0 / Simulation.TicksPerSecond;
        const int MaxTicksPerFrame = 4;

        [SerializeField] GameRules rules;
        [SerializeField] CharacterData p1Character;
        [SerializeField] CharacterData p2Character;
        [SerializeField] InputActionAsset controls;
        [SerializeField] string p1Scheme = "KeyboardP1";
        [SerializeField] string p2Scheme = "KeyboardP2";

        [Tooltip("0: P2 is played from the keyboard. 1 to 8: P2 is the CPU at that level.")]
        [Range(0, 8)] [SerializeField] int p2CpuLevel;
        [Tooltip("Selectable fighters, for Configure (character select).")]
        [SerializeField] CharacterRoster roster;
        [Tooltip("Start fighting as soon as the scene loads (test stage). Off when a menu flow configures the match.")]
        [SerializeField] bool autoStart = true;

        [Header("Views")]
        [SerializeField] FighterView p1View;
        [SerializeField] FighterView p2View;
        [SerializeField] FightCamera fightCamera;

        [Header("Presentation")]
        [Tooltip("Play the walk-in (both fighters walk up to the camera, close-ups, VS) before round 1.")]
        [SerializeField] bool playIntro = true;
        [Tooltip("Which of the two entrances plays: a random one for every match, or always the same one (for trying it out). Online it is always random, and the same for both players.")]
        [SerializeField] MatchIntro.Choice introChoice = MatchIntro.Choice.Random;
        [Tooltip("The music under the entrance: another piece for every match, or always the same one.")]
        [SerializeField] MatchIntro.Music introMusic = MatchIntro.Music.Random;
        [Tooltip("Main light strength during the walk-in, as a share of its normal strength.")]
        [Range(0f, 1f)] [SerializeField] float introLightScale = 0.45f;
        [Tooltip("Sim frames after a deciding K.O. or time over before the winner strikes a victory pose.")]
        [Range(0, 120)] [SerializeField] int winPoseDelayFrames = 60;
        [Tooltip("Seconds the camera stays pushed in on the match winner.")]
        [SerializeField] float winFocusSeconds = 6f;

        [Header("Debug")]
        [Tooltip("Roll back and re-simulate every tick, logging any state hash mismatch.")]
        [SerializeField] bool syncTest;
        [Range(1, 16)] [SerializeField] int syncTestDepth = 8;

        [Header("Rollback test (two machines in one, over a fake network)")]
        [SerializeField] bool loopbackRollback;
        [Range(0, 300)] [SerializeField] int netRoundTripMs = 100;
        [Range(0, 50)] [SerializeField] int netJitterMs = 10;
        [Range(0f, 0.2f)] [SerializeField] float netLoss = 0.02f;
        [Range(0, 6)] [SerializeField] int netInputDelay = 2;

        RulesTable _rules;
        SimData _data;
        GameState _state;
        SimEvents _events;
        SyncTester _syncTester;
        IInputSource _p1Input, _p2Input;
        double _accumulator;
        int _loggedMismatches;
        MatchSetup _setup;
        MatchSound _sound;
        readonly SimEvent[] _frameEvents = new SimEvent[256];
        int _frameEventCount;
        bool _running;
        float _introElapsed = -1f;
        Light _sun;
        readonly IntroBacklight _backlight = new IntroBacklight();
        readonly IntroSilhouette _silhouette = new IntroSilhouette();
        readonly IntroRoom _room = new IntroRoom();
        IntroSplit _split;
        MatchIntro _intro = MatchIntro.First;
        SoundCues _introSound;
        MatchIntro.Music _music;
        int _introFrame;
        readonly System.Collections.Generic.List<(ConceptHaus.Fighting.View.Vfx.VfxEffect effect, IntroPaint paint)> _introPaint =
            new System.Collections.Generic.List<(ConceptHaus.Fighting.View.Vfx.VfxEffect, IntroPaint)>();
        ConceptHaus.Fighting.View.Vfx.VfxSpawner _vfx;
        ConceptHaus.Fighting.View.Vfx.VfxEffect _haze;
        bool _vsFired, _cutFired;
        int _hazeFrom = -1;
        readonly ConceptHaus.Fighting.View.Vfx.VfxEffect[] _vsPaint = new ConceptHaus.Fighting.View.Vfx.VfxEffect[2];
        float _sunIntensity;
        int _winner;
        float _winStart = -1f;
        LoopbackNetwork _network;
        SimRunner _netP1, _netP2;
        RollbackSession _sessionP1, _sessionP2; // online: only the first, for whichever side is local
        IOnlineLink _online;
        int _onlineSide;
        uint _onlineSeed;
        bool _desyncLogged;

        public ref readonly GameState State
        {
            get
            {
                if (_netP1 != null) return ref _netP1.State;
                if (_syncTester != null) return ref _syncTester.State;
                return ref _state;
            }
        }
        public ref readonly GameState CurrentState => ref State;
        public RulesTable Rules => _rules;
        /// <summary>P2's CPU brain when P2 is CPU-controlled, otherwise null.</summary>
        public ConceptHaus.Fighting.AI.CpuBrain P2Cpu => (_p2Input as CpuInputSource)?.Brain;
        public SimData Data => _data;
        public SimEvents Events => _netP1 != null ? _netP1.Events : _syncTester != null ? _syncTester.Events : _events;
        public uint StateHash { get; private set; }
        public int SyncMismatches => _syncTester?.Mismatches ?? 0;
        public bool SyncTestEnabled => _syncTester != null;
        /// <summary>This machine's rollback session: online, or P1's in loopback mode. Otherwise null.</summary>
        public RollbackSession Session => _sessionP1;
        public LoopbackNetwork Network => _network;
        /// <summary>Training dummy behaviour, changed from the pause menu.</summary>
        public DummySettings Dummy { get; } = new DummySettings();
        /// <summary>Training readout: startup, frame advantage and damage.</summary>
        public FrameMeter Meter { get; } = new FrameMeter();

        /// <summary>Raised after every Training tick, while its state and events are current.</summary>
        public event System.Action TrainingTicked;
        /// <summary>Training only: P1 refills to the health that unlocks the Critical Art instead of to full.</summary>
        public bool TrainingLowHealth { get; set; }
        /// <summary>Offline game speed for practice, 1 is normal. The caller slows Unity's clock to match.</summary>
        public float Speed { get; set; } = 1f;

        /// <summary>Whether offline matches begin with an entrance, and which one. Read when a match starts.</summary>
        public bool PlayIntro { get => playIntro; set => playIntro = value; }
        public MatchIntro.Choice IntroChoice { get => introChoice; set => introChoice = value; }
        public MatchIntro.Music IntroMusic { get => introMusic; set => introMusic = value; }

        public int FrameEventCount => _frameEventCount;
        public SimEvent FrameEvent(int index) => _frameEvents[index];
        public int RanAgainFrom { get; private set; } = int.MaxValue;
        /// <summary>The phase the round is in is certain. Online a K.O. can turn out to have been blocked, for as long as inputs of its frame are under way.</summary>
        public bool PhaseIsFinal => _sessionP1 == null || _phaseSince - 1 <= _sessionP1.FinalFrame;
        RoundPhase _phase;
        int _phaseSince; // the frame the phase was first seen on, or the one of the last rollback behind that
        public CharacterRoster Roster => roster;
        /// <summary>The music, the calls and the street.</summary>
        public MatchSound Sound => _sound;
        public MatchSetup Setup => _setup;
        /// <summary>False before the first match is configured, and while paused.</summary>
        public bool Running => _running && !Paused;
        public bool Paused { get; set; }
        /// <summary>Online, a menu cannot pause the other player, so the local fighter just stands still.</summary>
        public bool InputMuted { get; set; }

        /// <summary>True while the round 1 intro plays; the sim waits at frame 0 until it ends or is skipped.</summary>
        public bool InIntro => _introElapsed >= 0f;
        /// <summary>Intro progress from 0 to 1 (1 once it is over).</summary>
        public float IntroTime => InIntro ? _introElapsed : _intro.Length;
        /// <summary>The entrance of this match.</summary>
        public MatchIntro Intro => _intro;
        /// <summary>The film of the finisher that plays, or whose last picture stands until a new match; null in a fight.</summary>
        public FinisherFilm Film => InIntro || _data == null ? null : FinisherFilm.Of(State.Round.Finisher);
        /// <summary>Seconds into <see cref="Film"/>: on the clock of the sim, so that it pauses and rolls back with it.</summary>
        public float FilmTime
        {
            get
            {
                var r = State.Round;
                return ((r.Phase == RoundPhase.Finisher ? 0 : Finishers.Get(r.Finisher).Frames) + r.PhaseFrame) / FinisherFilm.Fps;
            }
        }
        /// <summary>A player (1 or 2) who sits at this machine: not the CPU, and not the one at the other end of the line.</summary>
        public bool PlaysHere(int player) => _online != null ? player == _onlineSide : player == 1 || !(_p2Input is CpuInputSource || _setup.Mode == GameMode.Training);

        /// <summary>1 or 2 while that player's victory pose plays at the end of the match, otherwise 0.</summary>
        public int PosingWinner => _winStart >= 0f ? _winner : 0;

        /// <summary>Replaces the input sources (CPU, replay, remote). Call before or during the match.</summary>
        public void SetInputSources(IInputSource p1, IInputSource p2)
        {
            DisposeSource(_p1Input);
            DisposeSource(_p2Input);
            _p1Input = p1;
            _p2Input = p2;
        }

        void Awake()
        {
            Application.targetFrameRate = Simulation.TicksPerSecond;
            _rules = rules != null ? rules.Bake() : RulesTable.CreateDefault();
            _data = new SimData(_rules,
                p1Character != null ? p1Character.Bake() : null,
                p2Character != null ? p2Character.Bake() : null);
            _events = new SimEvents();
            if (GetComponent<CpuOverlay>() == null) gameObject.AddComponent<CpuOverlay>(); // F3
            _sound = GetComponent<MatchSound>();
            if (_sound == null) _sound = gameObject.AddComponent<MatchSound>();
            _sound.InMatch = autoStart;
            ResetMatch();
            _running = autoStart;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) { _sun = light; _sunIntensity = light.intensity; break; }
            if (!_running) EndIntro(); // the menus start it when a match is configured
            _setup = new MatchSetup { Mode = p2CpuLevel > 0 ? GameMode.VsCpu : GameMode.Versus, CpuLevel = p2CpuLevel, P2Character = 1 };

            if (_p1Input == null && controls != null)
                SetInputSources(new DeviceInputSource(controls, p1Scheme),
                    p2CpuLevel > 0 ? new CpuInputSource(this, _data, 1, p2CpuLevel) : new DeviceInputSource(controls, p2Scheme));

            if (fightCamera != null)
            {
                float halfWidth = SimSpace.ToMeters(_rules.Config.StageHalfWidth);
                fightCamera.SetStageLimits(-halfWidth, halfWidth);
            }
        }

        /// <summary>
        /// Sets up a new match from the menus: both fighters from the roster (with an alternate colour for
        /// P2 in a mirror match), the CPU or a second player on P2, then resets and starts it.
        /// </summary>
        public void Configure(MatchSetup setup)
        {
            _online = null;
            ConfigureMatch(setup);
        }

        /// <summary>Sets up and starts a match against the player at the other end of the link.</summary>
        /// <param name="side">1 or 2: the side this machine plays.</param>
        public void ConfigureOnline(MatchSetup setup, IOnlineLink link, int side, uint seed)
        {
            setup.Mode = GameMode.Online;
            _online = link;
            _onlineSide = side;
            _onlineSeed = seed;
            ConfigureMatch(setup);
        }

        /// <summary>Tells builds apart that must not fight each other online: see <see cref="SimFingerprint"/>.</summary>
        public string Fingerprint()
        {
            CharacterTable Table(int i) => roster != null && roster.Get(i)?.character != null ? roster.Get(i).character.Bake() : null;
            return SimFingerprint.Of(new SimData(_rules, Table(0), Table(1)));
        }

        /// <summary>Drops the online match, leaving the last frame on screen.</summary>
        public void StopOnline()
        {
            Paused = true;
            _online = null;
            InputMuted = false;
        }

        /// <summary>Puts the two chosen fighters on the stage, without starting a match: they stand behind the title.</summary>
        public void ShowFighters(MatchSetup setup)
        {
            var e1 = roster != null ? roster.Get(setup.P1Character) : null;
            var e2 = roster != null ? roster.Get(setup.P2Character) : null;
            if (e1 != null && p1View != null) p1View.SetCharacter(e1.model, e1.animations, e1.greyboxColor, Color.white);
            if (e2 != null && p2View != null)
                p2View.SetCharacter(e2.model, e2.animations, setup.Mirror ? e2.greyboxColor * e2.alternateTint : e2.greyboxColor,
                    setup.Mirror ? e2.alternateTint : Color.white);
        }

        void ConfigureMatch(MatchSetup setup)
        {
            _setup = setup;
            var e1 = roster != null ? roster.Get(setup.P1Character) : null;
            var e2 = roster != null ? roster.Get(setup.P2Character) : null;
            if (e1 != null) p1Character = e1.character;
            if (e2 != null) p2Character = e2.character;
            _data = new SimData(_rules,
                p1Character != null ? p1Character.Bake() : null,
                p2Character != null ? p2Character.Bake() : null);

            ShowFighters(setup);

            if (_online != null)
                SetInputSources(controls != null ? new KeyboardOrPadInput(controls, p1Scheme) : null, null);
            else if (controls != null)
            {
                IInputSource p2 = setup.P2IsCpu
                    ? new CpuInputSource(this, _data, 1, Mathf.Clamp(setup.CpuLevel, 1, 8), (uint)Random.Range(1, int.MaxValue))
                    : setup.Mode == GameMode.Training ? new TrainingDummyInput(this, _data, 1, Dummy) : new DeviceInputSource(controls, p2Scheme);
                SetInputSources(new DeviceInputSource(controls, p1Scheme), p2);
            }
            ResetMatch();
            Paused = false;
            _running = true;
            _sound.InMatch = true;
        }

        public void ResetMatch()
        {
            _state = _setup.Mode == GameMode.Training ? GameState.CreateFighting(_rules)
                : GameState.Create(_rules, _online != null ? _onlineSeed : 1);
            Meter.Reset();
            _syncTester = syncTest && !loopbackRollback && _online == null ? new SyncTester(_state, _data, syncTestDepth) : null;
            _network = null;
            _netP1 = _netP2 = null;
            _sessionP1 = _sessionP2 = null;
            _rollbacks = 0;
            _knockOut = null;
            _phase = _state.Round.Phase;
            _phaseSince = 0;
            RanAgainFrom = int.MaxValue;
            if (_online != null) StartOnline();
            else if (loopbackRollback) StartLoopback();
            _accumulator = 0;
            _loggedMismatches = 0;
            StateHash = GameState.Hash(ref _state);
            GameSound.CutFight();
            MatchChance.Seed = _online != null ? _onlineSeed : (uint)Random.Range(1, int.MaxValue);
            if (InkStreet.Current != null) InkStreet.Current.Begin();
            StartIntro();
        }

        /// <summary>Training: starts over with both fighters standing at these positions, facing each other.</summary>
        public void ResetTraining(int p1X, int p2X)
        {
            ResetMatch();
            if (_setup.Mode != GameMode.Training || _syncTester != null || _netP1 != null) return;
            _state.P1.X = p1X;
            _state.P2.X = p2X;
            _state.P1.Facing = (sbyte)(p2X >= p1X ? 1 : -1);
            _state.P2.Facing = (sbyte)-_state.P1.Facing;
            TrainingUpkeep(ref _state);
            StateHash = GameState.Hash(ref _state);
        }

        /// <summary>Round 1 intro for a fresh match; not in Training, where the fight starts at once.</summary>
        void StartIntro()
        {
            _winStart = -1f;
            _winner = 0;
            bool intro = _online != null || playIntro && _setup.Mode != GameMode.Training && !loopbackRollback; // online both must see the same
            _introElapsed = intro ? 0f : -1f;
            _introFrame = Time.frameCount;
            if (!intro) { EndIntro(); return; }
            uint? shared = _online != null ? _onlineSeed : (uint?)null;
            _intro = MatchIntro.For(introChoice, CharacterName(1) != CharacterName(2), shared, Random.value < 0.5f);
            _music = MatchIntro.MusicFor(introMusic, shared, _music, Random.Range(0, 1000));
            _introSound?.Stop(0f);
            _introSound = new SoundCues(SoundArea.Intros, _intro.SoundsWith(_music));
            _vsFired = _cutFired = false;
            _cue = 0;
            EndStage(); // whatever the last one left standing
            _finisher.Clear(fightCamera);
            _hazeFrom = Time.frameCount + 1;
            var vfx = Vfx;
            if (vfx == null) return;
            // From the menus into the venue: the picture starts under paint, then mist lies over the stage for the walk-in.
            if (vfx.Library != null) ConceptHaus.Fighting.View.Vfx.ScreenFx.Ensure(vfx.Library).Reveal(0.45f);
        }

        ConceptHaus.Fighting.View.Vfx.VfxSpawner Vfx =>
            _vfx != null ? _vfx : (_vfx = FindFirstObjectByType<ConceptHaus.Fighting.View.Vfx.VfxSpawner>());

        /// <summary>The name of a move as written in its data, for the player's fighter (0 or 1) and the move's row.</summary>
        public string MoveName(int player, int row)
        {
            var character = player == 0 ? p1Character : p2Character;
            return character != null && row >= 0 && row < character.moves.Count ? character.moves[row].displayName : "";
        }

        /// <summary>The camera that shows the fight.</summary>
        public Camera Eye => fightCamera != null ? fightCamera.GetComponent<Camera>() : Camera.main;

        /// <summary>A player's fighter in the scene (0 or 1), or null.</summary>
        public Transform Fighter(int player)
        {
            var view = player == 0 ? p1View : p2View;
            return view != null ? view.transform : null;
        }

        /// <summary>The character name ("Kaito", "Ren") a player is fighting as.</summary>
        string CharacterName(int player) => (player == 1 ? _data?.P1 : _data?.P2)?.Name;

        /// <summary>The second player's close-up comes first when they are the one with the headband: Kaito's gestures come before Ren's.</summary>
        public bool IntroP2First => CharacterName(2) == "Kaito" && CharacterName(1) != "Kaito";

        /// <summary>The sound of the entrance goes: it was skipped, or the match was left. At its own end it rings out instead.</summary>
        internal void HushIntro() => _introSound?.Stop(IntroHush);
        const float IntroHush = 0.15f;

        void EndIntro()
        {
            _introElapsed = -1f;
            EndStage();
        }

        /// <summary>Gives the camera, the light, the stage and the faces back as they were.</summary>
        void EndStage()
        {
            ClearIntroPaint();
            if (fightCamera != null) fightCamera.ClearOverride();
            _backlight.Clear();
            _silhouette.Clear();
            _room.Clear();
            Street(InkStreet.Mood.Fight);
            if (_split != null) _split.Clear();
            if (p1View != null) p1View.SetFace(0f, 0f);
            if (p2View != null) p2View.SetFace(0f, 0f);
            if (_sun != null) _sun.intensity = _sunIntensity;
        }

        /// <summary>Camera and lighting for the walk-in at the current intro time.</summary>
        void StageIntro()
        {
            float t = _introElapsed;
            if (!_cutFired && t >= _intro.CutTime - CutSeconds * 0.5f)
            {
                _cutFired = true;
                if (Vfx != null && Vfx.Library != null) ConceptHaus.Fighting.View.Vfx.ScreenFx.Ensure(Vfx.Library).PaintCut(CutSeconds);
            }
            if (fightCamera != null)
            {
                if (_intro.Camera(t, IntroP2First, out var pos, out var rot, out float lens)) fightCamera.SetOverride(pos, rot, lens);
                else fightCamera.ClearOverride();
            }
            if (_intro == MatchIntro.First) StageWalkIn(t);
            else StageRoom(t);
        }

        static void Street(InkStreet.Mood mood)
        {
            if (InkStreet.Current != null) InkStreet.Current.Show(mood);
        }

        /// <summary>The rooms, lamps and paint of the second entrance.</summary>
        void StageRoom(float t)
        {
            if (_split == null && Eye != null && Application.isPlaying)
            {
                _split = new GameObject("Intro Split").AddComponent<IntroSplit>();
                _split.WarmUp(Eye, KicksIntro.RenBack);
            }
            var look = _intro.Look(t);
            _room.Show(look, Eye, _sun, IntroP2First);
            Street(look == null ? InkStreet.Mood.Fight : look.NoFloor ? InkStreet.Mood.Away : InkStreet.Mood.Night);
            for (int i = _introPaint.Count - 1; i >= 0; i--)
            {
                if (t < _introPaint[i].paint.To) continue;
                _introPaint[i].effect.Cut();
                _introPaint.RemoveAt(i);
            }
            var all = _intro.Paint;
            // Not on the frame the match starts: the event player clears the last match's paint at the end of that one.
            if (Vfx != null && Time.frameCount >= _hazeFrom)
                for (; _cue < all.Length && t >= all[_cue].From; _cue++)
                {
                    var paint = all[_cue];
                    if (t >= paint.To) continue;
                    bool left = paint.Left != IntroP2First;
                    var fx = Vfx.Spawn(paint.Id, IntroP2First ? Vector3.Scale(paint.At, new Vector3(-1f, 1f, 1f)) : paint.At, left, silent: true); // heard from the entrance's own list of sounds
                    if (fx == null) continue;
                    fx.transform.localScale = Vector3.Scale(fx.transform.localScale, new Vector3(paint.Size, paint.Turned ? -paint.Size : paint.Size, paint.Size));
                    fx.Advance(Mathf.Max(0f, t - paint.From)); // also with nothing to catch up on: it has just been given its size
                    _introPaint.Add((fx, paint));
                }

            Transform panel = null;
            foreach (var (effect, paint) in _introPaint) if (paint.Id == ConceptHaus.Fighting.View.Vfx.VfxIds.IntroSplit) panel = effect.transform;
            if (panel != null && MatchIntro.Second.SplitCamera(t, IntroP2First, out var pos, out var rot, out float lens))
            {
                if (_split == null) _split = new GameObject("Intro Split").AddComponent<IntroSplit>();
                _split.Show(Eye, panel, pos, rot, lens, KicksIntro.RenBack, IntroP2First);
            }
            else if (_split != null) _split.Clear();
        }

        /// <summary>The mist, the splashes, the storms and the light of the first entrance.</summary>
        void StageWalkIn(float t)
        {
            Street(t < _intro.CutTime ? InkStreet.Mood.Entrance : InkStreet.Mood.Fight);
            // Not on the frame the match starts: the event player clears the last match's paint at the end of that one.
            if (_hazeFrom >= 0 && Time.frameCount >= _hazeFrom)
            {
                _hazeFrom = -1;
                if (t < _intro.CutTime && Vfx != null) _haze = Vfx.Spawn(ConceptHaus.Fighting.View.Vfx.VfxIds.IntroHaze, new Vector3(0f, 0f, 1f), silent: true);
            }
            for (; _cue < Cues.Length && t >= Cues[_cue].Time; _cue++)
                if (t - Cues[_cue].Time < 0.2f) Accent(Cues[_cue]); // not after a hitch: it would sit on another pose
            if (!_vsFired && t >= _intro.CutTime - StormSeconds)
            {
                _vsFired = true;
                // The one further from the camera stands further out, or its paint runs through the VS letters.
                bool p2Far = IntroP2First;
                _vsPaint[0] = Storm(1, new Vector3(p2Far ? -StormOut : -StormFarOut, 0f, StormDepth), false, silent: true);
                _vsPaint[1] = Storm(2, new Vector3(p2Far ? StormFarOut : StormOut, 0f, StormDepth), true, silent: true);
            }
            if (t >= _intro.CutTime) ClearIntroPaint();
            if (fightCamera != null)
            {
                if (_intro.Backlit(t)) _backlight.Show(Eye, _sun, IntroP2First);
                else _backlight.Clear();
                if (_intro.Silhouette(t)) _silhouette.Show();
                else _silhouette.Clear();
            }
            if (_sun != null)
            {
                // Dim for the walk-in, back to full for the VS cut.
                float lit = Mathf.InverseLerp(_intro.CutTime - 0.3f, _intro.CutTime, t);
                _sun.intensity = _sunIntensity * Mathf.Lerp(introLightScale, 1f, lit) * (_silhouette.Shown ? IntroSilhouette.Dark : 1f);
            }
        }

        /// <summary>A splash of the fighter's own paint on a beat of the entrance, at a hand or between both fighters.</summary>
        readonly struct Cue
        {
            public readonly float Time, Size;
            /// <summary>Whose gesture it is; null for the fist bump, which is both fighters'.</summary>
            public readonly string Fighter;
            public Cue(int frame, string fighter, float size) { Time = frame / 60f; Fighter = fighter; Size = size; }
        }

        // Frames of the entrance clips: Ren's fist in his palm, twice, Kaito's hard pull at the headband, the bump, large enough to be seen from far away.
        static readonly Cue[] Cues =
        {
            new Cue(56, "Ren", 0.3f), new Cue(82, "Ren", 0.4f), new Cue(258, "Kaito", 0.6f), new Cue(535, null, 1.8f),
        };
        /// <summary>The flame rises as it goes out: started below the hands it stays under the chin.</summary>
        const float FlameDrop = 0.07f;
        int _cue;

        void Accent(in Cue cue)
        {
            var vfx = Vfx;
            if (vfx == null) return;
            if (cue.Fighter == null)
            {
                Splash(ClashOf(1), WalkInIntro.BumpPoint, false, cue.Size, false);
                Splash(ClashOf(2), WalkInIntro.BumpPoint, true, cue.Size, true);
                return;
            }
            for (int player = 1; player <= 2; player++)
            {
                if (CharacterName(player) != cue.Fighter) continue;
                var model = (player == 1 ? p1View : p2View)?.Model;
                if (model == null || !model.isHuman) continue;
                Transform left = model.GetBoneTransform(HumanBodyBones.LeftHand), right = model.GetBoneTransform(HumanBodyBones.RightHand);
                if (left == null || right == null) continue;
                bool ren = cue.Fighter == "Ren";
                Splash(ren ? ConceptHaus.Fighting.View.Vfx.VfxIds.RenFlameDissipate : ConceptHaus.Fighting.View.Vfx.VfxIds.KaitoKiDissipate,
                    (left.position + right.position) * 0.5f + Vector3.down * (ren ? FlameDrop : 0f), player == 2, cue.Size, false);
            }
        }

        string ClashOf(int player) => CharacterName(player) == "Ren"
            ? ConceptHaus.Fighting.View.Vfx.VfxIds.RenFlameClash : ConceptHaus.Fighting.View.Vfx.VfxIds.KaitoKiClash;

        void Splash(string id, Vector3 at, bool faceLeft, float size, bool turned)
        {
            var fx = Vfx.Spawn(id, at, faceLeft, silent: true);
            // turned half round rather than mirrored, so that two halves do not make a flower
            if (fx != null) fx.transform.localScale = Vector3.Scale(fx.transform.localScale, new Vector3(size, turned ? -size : size, size));
        }

        /// <summary>Seconds of the wipe that hides the cut from the walk-in to the fight.</summary>
        const float CutSeconds = 0.6f;

        /// <summary>The storms start this long before the cut, so they stand at full height when VS lands.</summary>
        const float StormSeconds = 0.75f;

        /// <summary>Where the storms of the VS picture stand, behind the two fighters.</summary>
        const float StormDepth = -0.4f, StormOut = 0.75f, StormFarOut = 1.9f;

        /// <summary>A fighter's own storm rises behind them: Kaito's water or Ren's fire. For the VS picture and the win.</summary>
        ConceptHaus.Fighting.View.Vfx.VfxEffect Storm(int player, Vector3 at, bool faceLeft, Transform follow = null, bool silent = false) =>
            Vfx?.Spawn(CharacterName(player) == "Ren" ? ConceptHaus.Fighting.View.Vfx.VfxIds.WinRen : ConceptHaus.Fighting.View.Vfx.VfxIds.WinKaito,
                at, faceLeft, follow, silent);

        /// <summary>Takes the mist and the two storms away. The wipe covers the picture at that moment.</summary>
        void ClearIntroPaint()
        {
            if (_haze != null) { _haze.Cut(); _haze = null; }
            foreach (var (effect, _) in _introPaint) if (effect != null) effect.Cut();
            _introPaint.Clear();
            for (int i = 0; i < 2; i++)
            {
                if (_vsPaint[i] != null) _vsPaint[i].Cut();
                _vsPaint[i] = null;
            }
        }

        static bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame ||
                               kb.numpadEnterKey.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame) return true;
            return false;
        }

        void StartOnline()
        {
            _desyncLogged = false;
            _netP1 = new SimRunner(_state, _data);
            _sessionP1 = new RollbackSession(new MatchLink(_online, _onlineSeed), _onlineSide, RollbackSettings.Default, _netP1);
            if (Debug.isDebugBuild && GetComponent<NetStatsOverlay>() == null) gameObject.AddComponent<NetStatsOverlay>();
        }

        void StartLoopback()
        {
            _network = new LoopbackNetwork(netRoundTripMs, netJitterMs, netLoss, seed: 1);
            var settings = RollbackSettings.Default;
            settings.InputDelay = netInputDelay;
            _netP1 = new SimRunner(_state, _data);
            _netP2 = new SimRunner(_state, _data);
            _sessionP1 = new RollbackSession(_network.A, 1, settings, _netP1);
            _sessionP2 = new RollbackSession(_network.B, 2, settings, _netP2);
            if (GetComponent<NetStatsOverlay>() == null) gameObject.AddComponent<NetStatsOverlay>();
        }

        void Update()
        {
            _frameEventCount = 0;
            RanAgainFrom = int.MaxValue;
            _online?.Pump();
            if (InIntro) StageIntro();
            if (!Running)
            {
                _accumulator = 0;
                Render();
                return;
            }
            if (InIntro)
            {
                // The sim holds at frame 0 so both machines start the round together whatever the intro did.
                // A long first picture after loading does not swallow the first shot. Online both keep to the real time.
                _introElapsed += _online != null ? Time.unscaledDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                bool skipped = Time.frameCount > _introFrame && SkipPressed(); // not the key that chose REMATCH in this very picture
                // Online the entrance ends for both at once: whoever skips it, or is through first, takes the other along.
                if (_online != null && OtherHasBegun()) skipped = true;
                if (skipped && _introElapsed < _intro.CutTime) HushIntro();
                else _introSound?.Follow(_introElapsed, IntroP2First);
                if (skipped || _introElapsed >= _intro.Length)
                {
                    EndIntro();
                    if (_online != null) _sessionP1.FitInputDelay();
                    _accumulator = 0;
                }
                else StageIntro();
                if (_online == null) _accumulator = 0;
                Render();
                return;
            }
            _accumulator += Time.unscaledDeltaTime * (_online == null ? Speed : 1f);
            int ticks = 0;
            while (_accumulator >= TickSeconds && ticks < MaxTicksPerFrame)
            {
                Tick();
                if (_netP1 == null) CollectEvents(Events);
                _accumulator -= TickSeconds;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) _accumulator = 0; // drop the backlog after a long hitch
            if (_netP1 != null) CollectFreshEvents();

            Render();
        }

        /// <summary>Keeps in touch while the entrance plays. True once the other player's fight has begun.</summary>
        bool OtherHasBegun()
        {
            for (_accumulator += Time.unscaledDeltaTime; _accumulator >= TickSeconds; _accumulator -= TickSeconds) _sessionP1.Idle();
            return _sessionP1.RemoteStarted;
        }

        int _rollbacks;

        /// <summary>Tells the sound that frames have run again.</summary>
        void HearRollback()
        {
            var stats = _sessionP1.Stats;
            if (stats.Rollbacks > _rollbacks)
            {
                GameSound.RolledBack(_sessionP1.RolledBackTo);
                RanAgainFrom = Mathf.Min(RanAgainFrom, _sessionP1.RolledBackTo);
            }
            _rollbacks = stats.Rollbacks;
        }

        void Tick()
        {
            var p1 = _p1Input?.Sample() ?? InputFrame.Neutral;
            var p2 = _p2Input?.Sample() ?? InputFrame.Neutral;

            if (_online != null)
            {
                _sessionP1.Advance(InputMuted ? InputFrame.Neutral : p1);
                HearRollback();
                StateHash = _netP1.Hash();
                if (_sessionP1.Stats.Desyncs > 0 && !_desyncLogged)
                {
                    _desyncLogged = true;
                    Debug.LogError($"[Online] The two machines disagree from frame {_sessionP1.Stats.FirstDesyncFrame}");
                }
            }
            else if (_sessionP1 != null)
            {
                // Each "machine" gets only its own player's input; the other arrives over the fake network.
                _network.RoundTripMs = netRoundTripMs;
                _network.JitterMs = netJitterMs;
                _network.Loss = netLoss;
                _network.Advance(TickSeconds * 1000.0);
                _sessionP1.Advance(p1);
                HearRollback();
                _sessionP2.Advance(p2);
                StateHash = _netP1.Hash();
            }
            else if (_syncTester != null)
            {
                if (!_syncTester.Advance(p1, p2) && _loggedMismatches++ < 10)
                    Debug.LogError($"[SyncTest] State mismatch after rollback at frame {_syncTester.State.Frame}");
                StateHash = GameState.Hash(ref _syncTester.State);
            }
            else
            {
                _events.Clear();
                Simulation.Step(ref _state, p1, p2, _data, _events);
                StateHash = GameState.Hash(ref _state);
                if (_setup.Mode == GameMode.Training)
                {
                    Meter.Step(in _state, _events);
                    TrainingUpkeep(ref _state);
                    TrainingTicked?.Invoke();
                }
            }
        }

        /// <summary>Keeps the events of every tick run this rendered frame, not just the last one.</summary>
        void CollectEvents(SimEvents events)
        {
            for (int i = 0; i < events.Count && _frameEventCount < _frameEvents.Length; i++)
                _frameEvents[_frameEventCount++] = events[i];
        }

        /// <summary>Under rollback a tick may replay frames or wait, so the sim runner says which events are new.</summary>
        void CollectFreshEvents()
        {
            if (State.Round.Phase != _phase || RanAgainFrom < _phaseSince) _phaseSince = State.Frame;
            _phase = State.Round.Phase;
            foreach (var e in _netP1.FreshEvents)
            {
                if (e.Type == SimEventType.KO) _knockOut = e;
                else if (_frameEventCount < _frameEvents.Length) _frameEvents[_frameEventCount++] = e;
            }
            _netP1.ClearFreshEvents();
            if (!(_knockOut is SimEvent ko) || !PhaseIsFinal) return;
            // the last blow was heard and seen at once; its flash and cry cannot be taken back, so they wait until it is certain
            _knockOut = null;
            if (State.Round.Phase != RoundPhase.Fight && _frameEventCount < _frameEvents.Length) _frameEvents[_frameEventCount++] = ko;
        }

        SimEvent? _knockOut;

        /// <summary>
        /// Training mode: once a combo is over, health and gauges refill and the clock stays full. Offline
        /// only, so changing the state outside the sim is safe here.
        /// </summary>
        void TrainingUpkeep(ref GameState s)
        {
            var c = _rules.Config;
            if (s.Round.Phase != RoundPhase.Fight) return; // a finisher is tried
            s.Round.Timer = c.RoundTimerCounts * c.FramesPerTimerCount;
            Refill(ref s.P1, s.P2.ComboHits == 0, TrainingLowHealth ? c.CriticalArtHealth : c.MaxHealth, c);
            Refill(ref s.P2, s.P1.ComboHits == 0, c.MaxHealth, c);
        }

        /// <summary>
        /// Offline only: the last K.O. of a match, won by player 1, to try a finisher. With <paramref name="play"/> its film starts at once,
        /// otherwise the loser stands there dazed and the command has to be entered.
        /// </summary>
        public void TryFinisher(FinisherId play = FinisherId.None)
        {
            if (_syncTester != null || _netP1 != null) return;
            var c = _rules.Config;
            _state.P1.Health = c.MaxHealth;
            _state.P2.Health = 0;
            _state.Round.P1Wins = (byte)(c.RoundsToWin - 1);
            _state.Round.LastWinner = 1;
            _state.Round.PhaseFrame = 0;
            _state.Round.Finisher = play;
            _state.Round.Phase = play == FinisherId.None ? RoundPhase.Fight : RoundPhase.Finisher;
        }

        static void Refill(ref FighterState f, bool comboOver, int health, in RulesConfig c)
        {
            if (!comboOver || f.ActionId.IsReaction()) return;
            f.Health = health;
            f.Super = c.SuperBar * c.SuperBars;
            if (!f.Burnout) f.Drive = c.DriveMax;
        }

        int _drawnFrame = -1;
        readonly HitShotCamera _shots = new HitShotCamera();

        void Render()
        {
            RenderFight();
            if (fightCamera == null) return;
            if (InIntro || Film != null || p1View == null || p2View == null) _shots.Clear(fightCamera);
            else _shots.Follow(fightCamera, State, _data, p1View, p2View, Time.deltaTime);
        }

        void RenderFight()
        {
            ref readonly var s = ref State;
            if (InIntro) FightClock.Reset(); else FightClock.Follow(s);
            UpdateWinPose(s);
            if (ShowFilm(s)) { _kneel.Hush(); return; }
            if (!InIntro && p1View != null && p2View != null) _kneel.Picture(s, p1View.transform.position, p2View.transform.position);
            bool pair = !InIntro && p1View != null && p2View != null;
            bool slow = pair && s.Slow.Active;
            int frame = slow ? (s.Frame - s.Slow.Since) * 1000 + s.Slow.Frames : -1;
            if (slow && frame == _drawnFrame)
            {
                // Between two frames of slow motion nothing new has happened: the picture goes on towards the last one.
                p1View.ShowBetween(1f - FightClock.Behind);
                p2View.ShowBetween(1f - FightClock.Behind);
                return;
            }
            _drawnFrame = frame;
            if (pair) FighterView.Pair(p1View, p2View, s);
            RenderFighter(p1View, 1, s.P1, _data.P1);
            RenderFighter(p2View, 2, s.P2, _data.P2);
            if (pair) FighterView.Interact(p1View, p2View, s, _data);
            if (slow)
            {
                p1View.RememberFrame();
                p2View.RememberFrame();
                p1View.ShowBetween(1f - FightClock.Behind);
                p2View.ShowBetween(1f - FightClock.Behind);
            }
            else if (p1View != null && p2View != null) { p1View.ForgetFrames(); p2View.ForgetFrames(); }
            if (fightCamera == null) return;
            fightCamera.Held = s.P1.Hitstop > 0 || s.P2.Hitstop > 0;
            Vector2? a = p1View != null ? p1View.DownedReach(s.P1) : null, b = p2View != null ? p2View.DownedReach(s.P2) : null;
            fightCamera.Downed = a is Vector2 one && b is Vector2 two ? new Vector2(Mathf.Min(one.x, two.x), Mathf.Max(one.y, two.y)) : a ?? b;
        }

        readonly FinisherStage _finisher = new FinisherStage();
        readonly View.Sound.KneelSound _kneel = new View.Sound.KneelSound();

        /// <summary>The picture of a finisher in place of the fight. False when none plays.</summary>
        bool ShowFilm(in GameState s)
        {
            var film = Film;
            if (film == null || p1View == null || p2View == null)
            {
                if (!_finisher.Shown) return false;
                _finisher.Clear(fightCamera);
                p1View.ForgetFrames();
                p2View.ForgetFrames();
                _drawnFrame = -1;
                return false;
            }
            bool first = s.Round.LastWinner == 1;
            _finisher.Show(film, FilmTime, (first ? s.P1 : s.P2).Facing < 0, first ? p1View : p2View, first ? p2View : p1View,
                CharacterName(first ? 1 : 2), CharacterName(first ? 2 : 1), fightCamera, Vfx);
            return true;
        }

        void RenderFighter(FighterView view, int player, in FighterState f, CharacterTable table)
        {
            if (view == null) return;
            if (InIntro && _intro.Fighter(_introElapsed, player, out var p, IntroP2First))
                view.RenderStaged(p);
            else
            {
                bool posed = PosingWinner == player;
                view.Breathe(InIntro ? 0f : FighterAnimator.WindedFor(State.Round, player, f, posed ? PoseSeconds() : 0f), State.Frame);
                view.Render(f, table, _rules.Config, PoseKey(player), PoseSeconds());
            }
        }

        string PoseKey(int player)
        {
            return PosingWinner == player ? FighterAnimationSet.Keys.Win : null;
        }

        float PoseSeconds() => _winStart >= 0f ? Time.unscaledTime - _winStart : 0f;

        /// <summary>
        /// Starts the winner's victory pose (and a camera push-in) once the deciding round is over and the
        /// winner is back on their feet; ends it when a new match starts. Presentation only: the sim never knows.
        /// </summary>
        void UpdateWinPose(in GameState s)
        {
            var r = s.Round;
            var c = _rules.Config;
            int winner = 0;
            if (Film is FinisherFilm film)
            {
                // the film shows the pose itself, and only leaves the name to be written
                _winner = r.LastWinner;
                WinNameAt = (r.LastWinner == 1 ? s.P1 : s.P2).Facing < 0 ? 1f - film.NameX : film.NameX;
                _winStart = FilmTime >= film.NameAt ? Time.unscaledTime - (FilmTime - film.NameAt) : -1f;
                return;
            }
            if (RoundLogic.EndsInFinish(s, _data) || r.Phase == RoundPhase.Finish) winner = 0;
            else if (r.Phase == RoundPhase.MatchOver && Falling(r.MatchWinner == 1 ? s.P2 : s.P1)) winner = 0;
            else if (r.Phase == RoundPhase.MatchOver) winner = r.MatchWinner is 1 or 2 ? r.MatchWinner : 0;
            else if ((r.Phase == RoundPhase.KO || r.Phase == RoundPhase.TimeOver) && r.PhaseFrame >= winPoseDelayFrames &&
                     (r.LastWinner == 1 && r.P1Wins + 1 >= c.RoundsToWin || r.LastWinner == 2 && r.P2Wins + 1 >= c.RoundsToWin))
                winner = r.LastWinner;

            if (winner == 0 || _setup.Mode == GameMode.Training)
            {
                _winStart = -1f;
                _winner = 0;
                return;
            }
            if (_winStart >= 0f) { FrameWinner(); return; }
            var f = winner == 1 ? s.P1 : s.P2;
            if (!f.ActionId.IsNeutral() || f.Airborne) return;
            _winner = winner;
            _winStart = Time.unscaledTime;
            var view = winner == 1 ? p1View : p2View;
            FrameWinner();
            if (view != null) Storm(winner, view.transform.position, f.Facing < 0, view.transform);
        }

        /// <summary>The loser goes down only now, after nobody entered a finisher: the pose waits for that.</summary>
        static bool Falling(in FighterState loser) => loser.ActionId == ActionId.KO && loser.ActionFrame < 45;

        /// <summary>Seconds that the winner's pose has been in the picture.</summary>
        public float PosedFor => PosingWinner != 0 ? PoseSeconds() : 0f;

        /// <summary>Where the middle of the winner's name goes in the win picture, as a share of its width.</summary>
        public float WinNameAt { get; private set; } = 0.76f;

        /// <summary>Pushes in on the winner with the whole loser in the picture. Followed while the loser may still be falling.</summary>
        void FrameWinner()
        {
            FighterView winner = _winner == 1 ? p1View : p2View, loser = _winner == 1 ? p2View : p1View;
            if (fightCamera == null || winner == null || loser == null || PoseSeconds() > winFocusSeconds) return;
            var body = loser.Outline();
            var shot = WinShot.Frame(winner.transform.position.x, body.xMin, body.xMax, body.yMax < LyingHeight, fightCamera.WidthPerMetre);
            if (PoseSeconds() <= 0f) WinNameAt = shot.NameAt(winner.transform.position.x, fightCamera.WidthPerMetre); // the name stays where it was put
            fightCamera.Focus(shot, 0.5f); // until the next picture asks again
        }

        /// <summary>Metres up to which a body leaves room for the winner's name above it.</summary>
        const float LyingHeight = 0.95f;

        void OnDestroy()
        {
            FightClock.Reset();
            _finisher.Clear();
            SetInputSources(null, null);
            _backlight.Dispose();
            _silhouette.Dispose();
            _room.Dispose();
            if (_split != null) Destroy(_split.gameObject);
        }

        static void DisposeSource(IInputSource source) => (source as System.IDisposable)?.Dispose();
    }
}
