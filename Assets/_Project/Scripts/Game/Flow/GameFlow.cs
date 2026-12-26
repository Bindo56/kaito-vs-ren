using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The game outside the fight (TECH_DESIGN section 11): Title → mode select → character select (and
    /// CPU level) → VS → fight → results, with a pause menu. Online play opens <see cref="OnlineMenu"/>
    /// instead. The fight itself, round calls included, is the sim's; this only configures
    /// <see cref="MatchRunner"/>, pauses it and shows the screens.
    /// </summary>
    public sealed class GameFlow : MonoBehaviour
    {
        public enum Screen { Title, ModeSelect, Online, CharacterSelect, Vs, Fight, Paused, Results }

        [SerializeField] MatchRunner runner;
        [SerializeField] FightHud hud;
        [Tooltip("Seconds the VS screen stays up.")]
        [SerializeField] float vsSeconds = 2.2f;
        [Tooltip("Sim frames of the winner's victory pose after the match ends, before the results screen.")]
        [SerializeField] int resultsDelayFrames = 150;

        Canvas _canvas;
        RectTransform _current;
        MatchSetup _setup = new MatchSetup { P1Character = 0, P2Character = 1, CpuLevel = 4 };
        float _vsUntil;
        TrainingPanel _training;
        OnlineMenu _online;

        public Screen Current { get; private set; }
        public MatchSetup Setup => _setup;

        public void Bind(MatchRunner matchRunner, FightHud matchHud)
        {
            runner = matchRunner;
            hud = matchHud;
        }

        void Start()
        {
            _canvas = UiKit.CreateCanvas(transform, 10);
            runner.ShowFighters(_setup);
            ShowTitle();
        }

        void Update()
        {
            switch (Current)
            {
                case Screen.Vs:
                    if (Time.unscaledTime >= _vsUntil) StartFight();
                    break;
                case Screen.Fight:
                    if (PausePressed()) ShowPause();
                    else if (MatchOverShown()) ShowResults();
                    break;
                case Screen.Paused:
                    if (PausePressed()) Resume();
                    break;
            }
        }

        /// <summary>The winner's pose and name are seen for at least this long.</summary>
        const float PoseSeconds = 3f;

        /// <summary>The match is over and the winner has had their moment (a draw goes straight to results).</summary>
        bool MatchOverShown()
        {
            var r = runner.State.Round;
            if (r.Phase != RoundPhase.MatchOver) return false;
            // when nobody entered a finisher the pose starts later than after an ordinary last round
            return r.PhaseFrame >= (r.MatchWinner == 3 ? 60 : resultsDelayFrames) && (r.MatchWinner == 3 || runner.PosedFor >= PoseSeconds || r.PhaseFrame > resultsDelayFrames + 240);
        }

        static bool PausePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all)
                if (pad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        // ------------------------------------------------------------------ screens

        internal RectTransform Open(string name, Screen screen, float shade = 0.82f)
        {
            if (_current != null) Destroy(_current.gameObject);
            Current = screen;
            var bg = UiKit.Shade;
            bg.a = shade;
            _current = UiKit.Screen(_canvas.transform, name, bg);
            if (hud != null) hud.enabled = screen == Screen.Fight || screen == Screen.Paused || screen == Screen.Results;
            ShowTrainingPanel(screen == Screen.Fight || screen == Screen.Paused);
            return _current;
        }

        /// <summary>A line of text over the fight. The caller destroys it.</summary>
        internal Text Notice(string message)
        {
            var label = UiKit.Label(_canvas.transform, message, 34, UiKit.Ink);
            var rt = (RectTransform)label.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.7f);
            rt.anchoredPosition = Vector2.zero;
            return label;
        }

        /// <summary>True while one of the named screens is up.</summary>
        internal bool IsOpen(params string[] names) => _current != null && System.Array.IndexOf(names, _current.name) >= 0;

        void Close()
        {
            if (_current != null) Destroy(_current.gameObject);
            _current = null;
        }

        public void ShowTitle()
        {
            runner.Paused = true;
            var s = Open("Title", Screen.Title, 0.6f);
            UiKit.Label(s, "KAITO  VS  REN", 120, UiKit.Accent);
            UiKit.Label(s, "a 1v1 fighting game demo", 32, UiKit.Ink);
            UiKit.Label(s, "", 20, UiKit.Ink);
            var start = UiKit.Button(s, "START", ShowModeSelect);
            UiKit.Button(s, "QUIT", Quit);
            UiKit.Select(start);
        }

        public void ShowModeSelect()
        {
            var s = Open("Mode Select", Screen.ModeSelect);
            UiKit.Label(s, "SELECT MODE", 72, UiKit.Accent);
            var first = UiKit.Button(s, "VERSUS  (2 players)", () => ChooseMode(GameMode.Versus));
            UiKit.Button(s, "VS CPU", () => ChooseMode(GameMode.VsCpu));
            UiKit.Button(s, "ONLINE", ShowOnline);
            UiKit.Button(s, "TRAINING", () => ChooseMode(GameMode.Training));
            UiKit.Button(s, "BACK", ShowTitle);
            UiKit.Label(s, ControlsHelp, 24, UiKit.Ink, 1600f, 120f);
            UiKit.Select(first);
        }

        public void ShowOnline()
        {
            if (_online == null) _online = OnlineMenu.Create(this);
            _online.Enter();
        }

        const string ControlsHelp =
            "P1: WASD move · U I O punches · J K L kicks · P parry · ; Drive Impact · Esc pause\n" +
            "P2: arrows move · numpad 4 5 6 punches · 1 2 3 kicks · + parry · Enter Drive Impact · pads work too";

        void ChooseMode(GameMode mode)
        {
            _setup.Mode = mode;
            ShowCharacterSelect(0);
        }

        /// <summary>Step 0: P1 picks. Step 1: P2 (or the CPU's fighter). Step 2: CPU level.</summary>
        public void ShowCharacterSelect(int step)
        {
            var roster = runner.Roster;
            int count = roster != null ? roster.Count : 0;
            var s = Open("Character Select", Screen.CharacterSelect);
            string who = step == 0 ? "PLAYER 1" : _setup.P2IsCpu ? "CPU" : _setup.Mode == GameMode.Training ? "TRAINING DUMMY" : "PLAYER 2";

            if (step < 2)
            {
                UiKit.Label(s, who + " — CHOOSE YOUR FIGHTER", 60, UiKit.Accent);
                if (step == 1)
                    UiKit.Label(s, "P1: " + NameOf(_setup.P1Character), 30, UiKit.Ink);
                var row = UiKit.Row(s, 1400f, 120f);
                Button first = null;
                int preferred = step == 0 ? _setup.P1Character : (_setup.P1Character == 0 && count > 1 ? 1 : 0);
                for (int i = 0; i < Mathf.Max(count, 1); i++)
                {
                    int index = i;
                    string label = count == 0 ? "DEFAULT" : roster.Get(i).displayName.ToUpperInvariant();
                    if (step == 1 && index == _setup.P1Character) label += "  (alt colour)";
                    var b = UiKit.Button(row, label, () => PickCharacter(step, index), 520f, 110f);
                    if (first == null || index == preferred) first = b;
                }
                UiKit.Button(s, "BACK", () => { if (step == 0) ShowModeSelect(); else ShowCharacterSelect(0); });
                UiKit.Select(first);
                return;
            }

            UiKit.Label(s, "CPU LEVEL", 60, UiKit.Accent);
            UiKit.Label(s, $"{NameOf(_setup.P1Character)}  vs  {NameOf(_setup.P2Character)} (CPU)", 30, UiKit.Ink);
            var levels = UiKit.Row(s, 1500f, 110f);
            Button selected = null;
            for (int level = 1; level <= 8; level++)
            {
                int l = level;
                var b = UiKit.Button(levels, level.ToString(), () => { _setup.CpuLevel = l; ShowVs(); }, 140f, 100f);
                if (level == _setup.CpuLevel) selected = b;
            }
            UiKit.Label(s, "1 = learning the controls · 4 = holds its own · 8 = punishes everything", 26, UiKit.Ink);
            UiKit.Button(s, "BACK", () => ShowCharacterSelect(1));
            UiKit.Select(selected);
        }

        void PickCharacter(int step, int index)
        {
            if (step == 0)
            {
                _setup.P1Character = index;
                ShowCharacterSelect(1);
                return;
            }
            _setup.P2Character = index;
            if (_setup.P2IsCpu) ShowCharacterSelect(2);
            else ShowVs();
        }

        void SetHudNames()
        {
            if (hud == null) return;
            hud.SetNames(NameOf(_setup.P1Character).ToUpperInvariant(), NameOf(_setup.P2Character).ToUpperInvariant(),
                    TaglineOf(_setup.P1Character), TaglineOf(_setup.P2Character));
            hud.SetProfiles(ProfileOf(_setup.P1Character), ProfileOf(_setup.P2Character));
        }

        void ShowVs()
        {
            runner.Configure(_setup);
            runner.Paused = true;
            SetHudNames();
            var s = Open("VS", Screen.Vs, 0.55f);
            string p2 = NameOf(_setup.P2Character) + (_setup.P2IsCpu ? $"  (CPU {_setup.CpuLevel})" : "");
            UiKit.Label(s, NameOf(_setup.P1Character).ToUpperInvariant(), 96, new Color(0.45f, 0.7f, 1f));
            UiKit.Label(s, "VS", 140, UiKit.Accent);
            UiKit.Label(s, p2.ToUpperInvariant(), 96, new Color(1f, 0.45f, 0.4f));
            if (_setup.Mode == GameMode.Training)
                UiKit.Label(s, "TRAINING — health and gauges refill after each combo", 30, UiKit.Ink);
            _vsUntil = Time.unscaledTime + vsSeconds;
        }

        void StartFight()
        {
            Close();
            Current = Screen.Fight;
            if (hud != null) hud.enabled = true;
            ShowTrainingPanel(true);
            runner.Paused = false;
        }

        /// <summary>Fight against the other player in the room, on the side the ticket gives this machine.</summary>
        internal void StartOnlineMatch(MatchTicket ticket, IOnlineLink link, int side)
        {
            _setup.Mode = GameMode.Online;
            _setup.P1Character = FighterIndex(ticket.P1Character);
            _setup.P2Character = FighterIndex(ticket.P2Character);
            runner.ConfigureOnline(_setup, link, side, ticket.Seed);
            SetHudNames();
            StartFight();
        }

        internal MatchRunner Runner => runner;

        int FighterIndex(string fighter)
        {
            for (int i = 0; i < FighterCount; i++)
                if (FighterName(i) == fighter) return i;
            return 0;
        }

        /// <summary>Online the fight goes on behind this menu; only the local fighter stops.</summary>
        void ShowOnlinePause()
        {
            runner.InputMuted = true;
            var s = Open("Pause", Screen.Paused, 0.6f);
            UiKit.Label(s, "MENU", 80, UiKit.Accent);
            UiKit.Label(s, "The fight is still running.", 30, UiKit.Ink);
            var resume = UiKit.Button(s, "RESUME", Resume);
            UiKit.Button(s, "LEAVE MATCH", _online.LeaveRoom);
            UiKit.Select(resume);
        }

        public void ShowPause()
        {
            if (_setup.Mode == GameMode.Online)
            {
                ShowOnlinePause();
                return;
            }
            runner.Paused = true;
            var s = Open("Pause", Screen.Paused, 0.6f);
            UiKit.Label(s, "PAUSED", 80, UiKit.Accent);
            var resume = UiKit.Button(s, "RESUME", Resume);
            if (_setup.Mode == GameMode.Training)
            {
                var d = runner.Dummy;
                CycleButton(s, "DUMMY", () => "DUMMY: " + TrainingPanel.Name(d.Stance).ToUpperInvariant(),
                    () => d.Stance = (DummyStance)(((int)d.Stance + 1) % 3));
                CycleButton(s, "GUARD", () => "GUARD: " + TrainingPanel.Name(d.Guard).ToUpperInvariant(),
                    () => d.Guard = (DummyGuard)(((int)d.Guard + 1) % 4));
            }
            if (hud != null && hud.TextStyle is FightTextStyle style)
            {
                CycleButton(s, "DAMAGE NUMBERS", () => "DAMAGE NUMBERS: " + FightTextOptions.Describe(FightTextOptions.DamageNumbers(style), FightTextOptions.DamageNumberSize(style)),
                    () => FightTextOptions.NextDamageNumbers(style));
                CycleButton(s, "MOVE NAMES", () => "MOVE NAMES: " + FightTextOptions.Describe(FightTextOptions.MoveNames(style), FightTextOptions.MoveNameSize(style)),
                    () => FightTextOptions.NextMoveNames(style));
            }
            UiKit.Button(s, _setup.Mode == GameMode.Training ? "RESET POSITIONS" : "RESTART MATCH", Rematch);
            UiKit.Button(s, "CHARACTER SELECT", () => ShowCharacterSelect(0));
            UiKit.Button(s, "QUIT TO TITLE", ShowTitle);
            UiKit.Select(resume);
        }

        /// <summary>A button that changes a setting in place and shows its new value.</summary>
        static void CycleButton(Transform parent, string name, System.Func<string> label, System.Action next)
        {
            Text text = null;
            var b = UiKit.Button(parent, label(), () => { next(); text.text = label(); });
            b.name = "Button " + name;
            text = b.GetComponentInChildren<Text>();
        }

        void ShowTrainingPanel(bool show)
        {
            show &= _setup.Mode == GameMode.Training;
            if (show && _training == null) _training = TrainingPanel.Create(_canvas.transform, runner);
            if (_training != null) _training.gameObject.SetActive(show);
        }

        void Resume()
        {
            Close();
            Current = Screen.Fight;
            runner.Paused = false;
            runner.InputMuted = false;
        }

        void ShowResults()
        {
            // The other machine may be a few frames behind and still needs our inputs to finish.
            bool online = _setup.Mode == GameMode.Online;
            runner.Paused = !online;
            var r = runner.State.Round;
            string winner = r.MatchWinner == 1 ? NameOf(_setup.P1Character) : r.MatchWinner == 2 ? NameOf(_setup.P2Character) : null;
            var s = Open("Results", Screen.Results, 0.7f);
            UiKit.Label(s, winner != null ? winner.ToUpperInvariant() + " WINS" : "DRAW", 100, UiKit.Accent);
            if (winner != null && r.MatchWinner == 2 && _setup.P2IsCpu) UiKit.Label(s, $"CPU level {_setup.CpuLevel}", 32, UiKit.Ink);
            UiKit.Label(s, $"Rounds  {r.P1Wins} - {r.P2Wins}", 40, UiKit.Ink);
            if (online)
            {
                _online.AddResultButtons(s);
                return;
            }
            var again = UiKit.Button(s, "REMATCH", Rematch);
            UiKit.Button(s, "CHARACTER SELECT", () => ShowCharacterSelect(0));
            UiKit.Button(s, "TITLE", ShowTitle);
            UiKit.Select(again);
        }

        void Rematch()
        {
            runner.ResetMatch();
            StartFight();
        }

        internal int FighterCount => runner.Roster != null ? runner.Roster.Count : 0;
        internal string FighterName(int index) => NameOf(index);

        string NameOf(int index)
        {
            var e = runner.Roster != null ? runner.Roster.Get(index) : null;
            return e != null && !string.IsNullOrEmpty(e.displayName) ? e.displayName : index == 0 ? "Kaito" : "Ren";
        }

        string ProfileOf(int index) => runner.Roster != null ? runner.Roster.Get(index)?.profile ?? "" : "";

        string TaglineOf(int index) => runner.Roster != null ? runner.Roster.Get(index)?.tagline ?? "" : "";

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
