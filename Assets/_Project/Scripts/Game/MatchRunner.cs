using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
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
        readonly SimEvent[] _frameEvents = new SimEvent[256];
        int _frameEventCount;
        bool _running;
        LoopbackNetwork _network;
        SimRunner _netP1, _netP2;
        RollbackSession _sessionP1, _sessionP2;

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
        /// <summary>P1's rollback session in loopback mode, otherwise null.</summary>
        public RollbackSession Session => _sessionP1;
        public LoopbackNetwork Network => _network;
        /// <summary>Training dummy behaviour, changed from the pause menu.</summary>
        public DummySettings Dummy { get; } = new DummySettings();
        /// <summary>Training readout: startup, frame advantage and damage.</summary>
        public FrameMeter Meter { get; } = new FrameMeter();

        public int FrameEventCount => _frameEventCount;
        public SimEvent FrameEvent(int index) => _frameEvents[index];
        public CharacterRoster Roster => roster;
        public MatchSetup Setup => _setup;
        /// <summary>False before the first match is configured, and while paused.</summary>
        public bool Running => _running && !Paused;
        public bool Paused { get; set; }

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
            ResetMatch();
            _running = autoStart;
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
            _setup = setup;
            var e1 = roster != null ? roster.Get(setup.P1Character) : null;
            var e2 = roster != null ? roster.Get(setup.P2Character) : null;
            if (e1 != null) p1Character = e1.character;
            if (e2 != null) p2Character = e2.character;
            _data = new SimData(_rules,
                p1Character != null ? p1Character.Bake() : null,
                p2Character != null ? p2Character.Bake() : null);

            if (e1 != null && p1View != null) p1View.SetCharacter(e1.model, e1.animations, e1.greyboxColor, Color.white);
            if (e2 != null && p2View != null)
                p2View.SetCharacter(e2.model, e2.animations, setup.Mirror ? e2.greyboxColor * e2.alternateTint : e2.greyboxColor,
                    setup.Mirror ? e2.alternateTint : Color.white);

            if (controls != null)
            {
                IInputSource p2 = setup.P2IsCpu
                    ? new CpuInputSource(this, _data, 1, Mathf.Clamp(setup.CpuLevel, 1, 8), (uint)Random.Range(1, int.MaxValue))
                    : setup.Mode == GameMode.Training ? new TrainingDummyInput(this, _data, 1, Dummy) : new DeviceInputSource(controls, p2Scheme);
                SetInputSources(new DeviceInputSource(controls, p1Scheme), p2);
            }
            ResetMatch();
            Paused = false;
            _running = true;
        }

        public void ResetMatch()
        {
            _state = _setup.Mode == GameMode.Training ? GameState.CreateFighting(_rules) : GameState.Create(_rules);
            Meter.Reset();
            _syncTester = syncTest && !loopbackRollback ? new SyncTester(_state, _data, syncTestDepth) : null;
            _network = null;
            _netP1 = _netP2 = null;
            _sessionP1 = _sessionP2 = null;
            if (loopbackRollback) StartLoopback();
            _accumulator = 0;
            _loggedMismatches = 0;
            StateHash = GameState.Hash(ref _state);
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
            if (!Running)
            {
                _accumulator = 0;
                Render();
                return;
            }
            _accumulator += Time.unscaledDeltaTime;
            int ticks = 0;
            while (_accumulator >= TickSeconds && ticks < MaxTicksPerFrame)
            {
                Tick();
                CollectEvents(Events);
                _accumulator -= TickSeconds;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) _accumulator = 0; // drop the backlog after a long hitch

            Render();
        }

        void Tick()
        {
            var p1 = _p1Input?.Sample() ?? InputFrame.Neutral;
            var p2 = _p2Input?.Sample() ?? InputFrame.Neutral;

            if (_sessionP1 != null)
            {
                // Each "machine" gets only its own player's input; the other arrives over the fake network.
                _network.RoundTripMs = netRoundTripMs;
                _network.JitterMs = netJitterMs;
                _network.Loss = netLoss;
                _network.Advance(TickSeconds * 1000.0);
                _sessionP1.Advance(p1);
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
                }
            }
        }

        /// <summary>Keeps the events of every tick run this rendered frame, not just the last one.</summary>
        void CollectEvents(SimEvents events)
        {
            for (int i = 0; i < events.Count && _frameEventCount < _frameEvents.Length; i++)
                _frameEvents[_frameEventCount++] = events[i];
        }

        /// <summary>
        /// Training mode: once a combo is over, health and gauges refill and the clock stays full. Offline
        /// only, so changing the state outside the sim is safe here.
        /// </summary>
        void TrainingUpkeep(ref GameState s)
        {
            var c = _rules.Config;
            s.Round.Timer = c.RoundTimerCounts * c.FramesPerTimerCount;
            Refill(ref s.P1, s.P2.ComboHits == 0, c);
            Refill(ref s.P2, s.P1.ComboHits == 0, c);
        }

        static void Refill(ref FighterState f, bool comboOver, in RulesConfig c)
        {
            if (!comboOver || f.ActionId.IsReaction()) return;
            f.Health = c.MaxHealth;
            f.Super = c.SuperBar * c.SuperBars;
            if (!f.Burnout) f.Drive = c.DriveMax;
        }

        void Render()
        {
            ref readonly var s = ref State;
            if (p1View != null) p1View.Render(s.P1, _data.P1, _rules.Config);
            if (p2View != null) p2View.Render(s.P2, _data.P2, _rules.Config);
        }

        void OnDestroy() => SetInputSources(null, null);

        static void DisposeSource(IInputSource source) => (source as System.IDisposable)?.Dispose();
    }
}
