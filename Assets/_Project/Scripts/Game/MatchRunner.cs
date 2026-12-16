using ConceptHaus.Fighting.Data;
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
    /// In SyncTest mode every tick is also rolled back and re-simulated to prove determinism.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MatchRunner : MonoBehaviour, IMatchStateProvider
    {
        const double TickSeconds = 1.0 / Simulation.TicksPerSecond;
        const int MaxTicksPerFrame = 4;

        [SerializeField] GameRules rules;
        [SerializeField] CharacterData p1Character;
        [SerializeField] CharacterData p2Character;
        [SerializeField] InputActionAsset controls;
        [SerializeField] string p1Scheme = "KeyboardP1";
        [SerializeField] string p2Scheme = "KeyboardP2";

        [Header("Views")]
        [SerializeField] FighterView p1View;
        [SerializeField] FighterView p2View;
        [SerializeField] FightCamera fightCamera;

        [Header("Debug")]
        [Tooltip("Roll back and re-simulate every tick, logging any state hash mismatch.")]
        [SerializeField] bool syncTest;
        [Range(1, 16)] [SerializeField] int syncTestDepth = 8;

        RulesTable _rules;
        SimData _data;
        GameState _state;
        SimEvents _events;
        SyncTester _syncTester;
        IInputSource _p1Input, _p2Input;
        double _accumulator;
        int _loggedMismatches;

        public ref readonly GameState State => ref (_syncTester != null ? ref _syncTester.State : ref _state);
        public RulesTable Rules => _rules;
        public SimData Data => _data;
        public SimEvents Events => _syncTester != null ? _syncTester.Events : _events;
        public uint StateHash { get; private set; }
        public int SyncMismatches => _syncTester?.Mismatches ?? 0;
        public bool SyncTestEnabled => _syncTester != null;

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

            if (_p1Input == null && controls != null)
                SetInputSources(new DeviceInputSource(controls, p1Scheme), new DeviceInputSource(controls, p2Scheme));

            if (fightCamera != null)
            {
                float halfWidth = SimSpace.ToMeters(_rules.Config.StageHalfWidth);
                fightCamera.SetStageLimits(-halfWidth, halfWidth);
            }
        }

        public void ResetMatch()
        {
            _state = GameState.Create(_rules);
            _syncTester = syncTest ? new SyncTester(_state, _data, syncTestDepth) : null;
            _accumulator = 0;
            _loggedMismatches = 0;
            StateHash = GameState.Hash(ref _state);
        }

        void Update()
        {
            _accumulator += Time.unscaledDeltaTime;
            int ticks = 0;
            while (_accumulator >= TickSeconds && ticks < MaxTicksPerFrame)
            {
                Tick();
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

            if (_syncTester != null)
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
            }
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
