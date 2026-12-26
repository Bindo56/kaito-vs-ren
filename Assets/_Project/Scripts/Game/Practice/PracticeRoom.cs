using System.Collections.Generic;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The Practice scene: starts a training fight at once, with P1 on keyboard or pad against a dummy that
    /// stands and takes hits. F5 opens the menu (<see cref="PracticeMenu"/>) with controls, combos, moves and
    /// dummy settings; R puts both fighters back. The menu can also put the CPU in the dummy's place, with health
    /// that refills, or start a whole match against it with an entrance, rounds and the winner's pose.
    /// </summary>
    public sealed class PracticeRoom : MonoBehaviour
    {
        [SerializeField] MatchRunner runner;
        [SerializeField] FightHud hud;
        [SerializeField] BoxDebugView boxes;
        [SerializeField] InputActionAsset controls;
        [Tooltip("Roster index of the fighter you play. The dummy is the other one.")]
        [SerializeField] int playerCharacter = 1;

        int _p1X, _p2X;
        int _cpuLevel = 4;
        bool _sparring;
        float _speed = 1f;
        bool _showing;

        public MatchRunner Runner => runner;
        public BoxDebugView Boxes => boxes;
        public PracticeInput Input { get; private set; }
        public ComboDrill Drill { get; } = new ComboDrill();
        public List<ComboRoute> Combos { get; private set; } = new List<ComboRoute>();
        public int PlayerCharacter => playerCharacter;

        /// <summary>A whole match against the CPU is on, not practice.</summary>
        public bool InMatch => runner.Setup.Mode == GameMode.VsCpu;
        /// <summary>In practice the CPU fights back in place of the dummy.</summary>
        public bool Sparring
        {
            get => _sparring;
            set { _sparring = value; if (!InMatch) Practise(); }
        }
        /// <summary>1 to 8, for sparring and for matches. A change starts the current one over.</summary>
        public int CpuLevel
        {
            get => _cpuLevel;
            set
            {
                _cpuLevel = Mathf.Clamp(value, 1, 8);
                if (InMatch) StartMatch();
                else if (_sparring) Practise();
            }
        }

        /// <summary>1 is full speed. Slows the fight and its effects together.</summary>
        public float Speed
        {
            get => _speed;
            set
            {
                _speed = Mathf.Clamp(value, 0.1f, 1f);
                runner.Speed = _speed;
                Time.timeScale = _speed;
            }
        }

        public void Bind(MatchRunner matchRunner, FightHud fightHud, BoxDebugView boxView, InputActionAsset actions)
        {
            runner = matchRunner;
            hud = fightHud;
            boxes = boxView;
            controls = actions;
        }

        void Start()
        {
            runner.TrainingTicked += Tick;
            Play(playerCharacter);
            gameObject.AddComponent<PracticeMenu>().Bind(this);
        }

        void OnDestroy()
        {
            if (runner != null) runner.TrainingTicked -= Tick;
            Time.timeScale = 1f;
        }

        void Tick() => Drill.Step(in runner.State, runner.Events);

        /// <summary>Starts over as this fighter against the other one.</summary>
        public void Play(int character)
        {
            playerCharacter = character;
            if (InMatch) StartMatch();
            else Practise();
        }

        /// <summary>Endless practice against the dummy, or against the CPU while sparring.</summary>
        public void Practise()
        {
            Begin(GameMode.Training);
            PlaceApart(runner.Rules.Config.StartDistance);
        }

        /// <summary>
        /// The end of a match won by its character: the film straight away, or the dazed loser and the time to enter the command.
        /// </summary>
        public void TryFinisher(FinisherId id, bool play)
        {
            playerCharacter = NameOf(0) == Finishers.Get(id).Character ? 0 : 1;
            Speed = 1f;
            Practise();
            PlaceApart(Units.Cm(150));
            runner.TryFinisher(play ? id : FinisherId.None);
        }

        /// <summary>Seconds that the last picture of a finisher stands before practice goes on.</summary>
        const float AfterFinisher = 3.5f;

        /// <summary>A whole match against the CPU, as in the game, with the entrance chosen on the runner.</summary>
        public void StartMatch()
        {
            Speed = 1f;
            Begin(GameMode.VsCpu);
        }

        void Begin(GameMode mode)
        {
            int other = playerCharacter == 0 ? 1 : 0;
            runner.Configure(new MatchSetup { Mode = mode, P1Character = playerCharacter, P2Character = other, CpuLevel = _cpuLevel });
            Input = new PracticeInput(runner, controls);
            bool cpu = mode == GameMode.VsCpu || _sparring;
            runner.SetInputSources(Input, cpu
                ? new CpuInputSource(runner, runner.Data, 1, _cpuLevel, (uint)Random.Range(1, int.MaxValue))
                : new TrainingDummyInput(runner, runner.Data, 1, runner.Dummy));
            Combos = PracticeCombos.For(runner.Data.P1, runner.Rules.Config);
            Drill.Set(null);
            _showing = false;
            if (hud != null) hud.SetNames(NameOf(playerCharacter).ToUpperInvariant(), NameOf(other).ToUpperInvariant());
        }

        public string NameOf(int character) => runner.Roster.Get(character).displayName;

        /// <summary>Both fighters around the middle of the stage.</summary>
        public void PlaceApart(int distance) => Place(-distance / 2, distance / 2);

        /// <summary>The dummy's back against the right wall.</summary>
        public void PlaceInCorner(int distance)
        {
            var c = runner.Rules.Config;
            int wall = c.StageHalfWidth - c.StandPushHalfWidth;
            Place(wall - distance, wall);
        }

        void Place(int p1X, int p2X)
        {
            if (InMatch) Begin(GameMode.Training);
            _p1X = p1X;
            _p2X = p2X;
            ResetPositions();
        }

        /// <summary>Back to where the fighters were last placed. A match starts again.</summary>
        public void ResetPositions()
        {
            if (InMatch) { StartMatch(); return; }
            Input.StopDemo();
            _showing = false;
            Drill.Counting = true;
            Drill.Restart();
            runner.ResetTraining(_p1X, _p2X);
        }

        /// <summary>Practise a combo (null for free play), starting from where it works.</summary>
        public void Pick(ComboRoute route)
        {
            if (InMatch)
            {
                Practise();
                if (route != null) route = Combos.Find(r => r.Name == route.Name);
            }
            Drill.Set(route);
            if (route == null) return;
            PracticeCombos.StartPositions(route, runner.Rules.Config, out int me, out int dummy);
            Place(me, dummy);
        }

        /// <summary>Plays the picked combo so it can be watched, then gives the controls back.</summary>
        public void ShowCombo()
        {
            if (Drill.Route == null) return;
            // It is meant for a dummy that stands and takes it.
            if (_sparring)
            {
                string name = Drill.Route.Name;
                Sparring = false;
                Pick(Combos.Find(r => r.Name == name));
            }
            runner.Dummy.Stance = DummyStance.Stand;
            runner.Dummy.Guard = DummyGuard.None;
            ResetPositions();
            Input.Show(Drill.Route);
            _showing = true;
            Drill.Counting = false;
        }

        void Update()
        {
            var kb = Keyboard.current;
            bool reset = kb != null && kb.rKey.wasPressedThisFrame;
            foreach (var pad in Gamepad.all) reset |= pad.selectButton.wasPressedThisFrame;
            // Once the combo has been shown, everyone goes back to the start for the player's try.
            if (reset || (_showing && !Input.Demo)) ResetPositions();
            else if (!InMatch && runner.State.Round.Phase == RoundPhase.MatchOver && runner.State.Round.PhaseFrame > AfterFinisher * Simulation.TicksPerSecond) ResetPositions();
        }
    }
}
