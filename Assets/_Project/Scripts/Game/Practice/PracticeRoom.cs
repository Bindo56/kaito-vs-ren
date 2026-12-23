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
    /// dummy settings; R puts both fighters back.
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
        float _speed = 1f;
        bool _showing;

        public MatchRunner Runner => runner;
        public BoxDebugView Boxes => boxes;
        public PracticeInput Input { get; private set; }
        public ComboDrill Drill { get; } = new ComboDrill();
        public List<ComboRoute> Combos { get; private set; } = new List<ComboRoute>();
        public int PlayerCharacter => playerCharacter;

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
            int dummy = character == 0 ? 1 : 0;
            runner.Configure(new MatchSetup { Mode = GameMode.Training, P1Character = character, P2Character = dummy });
            Input = new PracticeInput(runner, controls);
            runner.SetInputSources(Input, new TrainingDummyInput(runner, runner.Data, 1, runner.Dummy));
            Combos = PracticeCombos.For(runner.Data.P1, runner.Rules.Config);
            Drill.Set(null);
            if (hud != null) hud.SetNames(NameOf(character).ToUpperInvariant(), NameOf(dummy).ToUpperInvariant());
            PlaceApart(runner.Rules.Config.StartDistance);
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
            _p1X = p1X;
            _p2X = p2X;
            ResetPositions();
        }

        /// <summary>Back to where the fighters were last placed.</summary>
        public void ResetPositions()
        {
            Input.StopDemo();
            _showing = false;
            Drill.Counting = true;
            Drill.Restart();
            runner.ResetTraining(_p1X, _p2X);
        }

        /// <summary>Practise a combo (null for free play), starting from where it works.</summary>
        public void Pick(ComboRoute route)
        {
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
        }
    }
}
