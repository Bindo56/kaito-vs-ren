using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The game outside the fight (TECH_DESIGN section 11): main menu → fighter slot machine → stage (and
    /// CPU level) → VS → fight → results, with a pause menu. Online play opens <see cref="OnlineMenu"/>
    /// instead. The fight itself, round calls included, is the sim's; this only configures
    /// <see cref="MatchRunner"/>, pauses it and shows the screens.
    /// </summary>
    public sealed class GameFlow : MonoBehaviour
    {
        public enum Screen { Title, Options, Online, CharacterSelect, StageSelect, Vs, Fight, Paused, Results }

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
        System.Action _back; // what Esc or B does on the open screen, if anything
        bool _typing;        // in a text box, which those only leave
        bool _drawn;         // the slot machine has given both players a fighter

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
                    if (PausePressed() || BackPressed())
                    {
                        MenuSound.Play("Back");
                        Resume();
                    }
                    break;
                default:
                    if (_back != null && !_typing && BackPressed())
                    {
                        MenuSound.Play("Back");
                        _back();
                    }
                    break;
            }
        }

        void LateUpdate()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _typing = selected != null && selected.TryGetComponent(out InputField field) && field.isFocused;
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

        static bool BackPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonEast.wasPressedThisFrame) return true;
            return false;
        }

        // ------------------------------------------------------------------ screens

        internal RectTransform Open(string name, Screen screen, float shade = 0.82f, bool stacked = true)
        {
            if (_current != null) Destroy(_current.gameObject);
            _back = null;
            Current = screen;
            Tune(screen);
            var bg = UiKit.Shade;
            bg.a = shade;
            _current = UiKit.Screen(_canvas.transform, name, bg, stacked);
            if (hud != null) hud.enabled = screen == Screen.Fight || screen == Screen.Paused || screen == Screen.Results;
            ShowTrainingPanel(screen == Screen.Fight || screen == Screen.Paused);
            return _current;
        }

        /// <summary>A tune for the main menu, one for choosing the fighters and the stage, and a calm one for the options and the online menu.</summary>
        void Tune(Screen screen)
        {
            if (screen is Screen.Vs or Screen.Fight or Screen.Paused) return;
            runner.Sound.InMatch = false;
            runner.HushIntro();
            GameMusic.Muffle = false;
            GameMusic.Show(screen is Screen.CharacterSelect or Screen.StageSelect ? GameMusic.Tune.Select : screen is Screen.Options or Screen.Online ? GameMusic.Tune.Options : GameMusic.Tune.Menu);
        }

        /// <summary>What Esc or B does on the screen that was just opened.</summary>
        internal void BackLeadsTo(System.Action back) => _back = back;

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
            var s = Open("Title", Screen.Title, 1f, false);
            MainMenuScreen.Build(s,
                new MainMenuScreen.Item("VS CPU", "Fight the computer, level 1 to 8", () => ChooseMode(GameMode.VsCpu)),
                new MainMenuScreen.Item("VERSUS", "Two players on this computer", () => ChooseMode(GameMode.Versus)),
                new MainMenuScreen.Item("ONLINE", "Fight another player over the internet", ShowOnline),
                new MainMenuScreen.Item("TRAINING", "Try every move on a dummy", () => ChooseMode(GameMode.Training)),
                new MainMenuScreen.Item("OPTIONS", "Screen, fight text and the controls", ShowOptions),
                new MainMenuScreen.Item("QUIT", "Leave the game", Quit));
        }

        public void ShowOptions()
        {
            var s = Open("Options", Screen.Options, 0.9f);
            _back = ShowTitle;
            UiKit.Label(s, "OPTIONS", 72, UiKit.Accent);
            bool full = UnityEngine.Screen.fullScreen; // the screen itself only changes at the end of the frame
            CycleButton(s, "FULL SCREEN", () => "FULL SCREEN: " + (full ? "ON" : "OFF"), () => UnityEngine.Screen.fullScreen = full = !full);
            AddTextOptions(s);
            var back = UiKit.Button(s, "BACK", ShowTitle);
            UiKit.Label(s, ControlsHelp, 30, UiKit.Ink, 1700f, 120f);
            UiKit.Label(s, MusicCredits, 22, UiKit.Ink, 1700f, 150f);
            UiKit.Select(back);
        }

        public void ShowOnline()
        {
            if (_online == null) _online = OnlineMenu.Create(this);
            _online.Enter();
        }

        /// <summary>The licences of some of the music ask for this. More on it in ArtSource/CREDITS.md.</summary>
        const string MusicCredits =
            "Music of the entrances, shortened: \"Samurai\" by TAD (CC BY 4.0) · \"Blackmoor Ninjas\" by Matthew Pablo (CC BY 3.0) · " +
            "\"Taiko drums\" by jobro, cut by congusbongus (CC BY 3.0)\n" +
            "Music of the menus: \"Japanese Modern loop\" by F_kaiba (CC BY 4.0) · \"Pause Menu Music\" by CleytonKauffman · \"Japanese Lofi HipHop Track\" by pickentcode · Buttons: Kenney, kenney.nl\n" +
            "Music of the rounds, parted into layers: \"Samurai Nights\" by Majadroid (CC BY 4.0) · \"Ninja Anthem EDM Beat\", shortened, sound airyluvs by ISAo, airyluvs.com (OGA-BY 3.0) · \"Boss Battle #9\" by nene\n" +
            "opengameart.org · creativecommons.org/licenses/by/4.0 · creativecommons.org/licenses/by/3.0";

        const string ControlsHelp =
            "P1: WASD move · U I O punches · J K L kicks · P parry · ; Drive Impact · Esc pause\n" +
            "P2: arrows move · numpad 4 5 6 punches · 1 2 3 kicks · + parry · Enter Drive Impact · pads work too";

        void ChooseMode(GameMode mode)
        {
            _setup.Mode = mode;
            ShowCharacterSelect(false);
        }

        /// <summary>The slot machine that gives each player a fighter.</summary>
        /// <param name="keep">Open it with the fighters it gave last time.</param>
        public void ShowCharacterSelect(bool keep)
        {
            runner.Paused = true;
            var s = Open("Character Select", Screen.CharacterSelect, 1f, false);
            string p2 = _setup.P2IsCpu ? "CPU" : _setup.Mode == GameMode.Training ? "DUMMY" : "PLAYER 2";
            var machine = FighterSelectScreen.Build(s, Mathf.Max(FighterCount, 2), NameOf, TaglineOf, MovesOf, p2,
                keep && _drawn ? (_setup.P1Character, _setup.P2Character) : ((int, int)?)null, GiveFighters, ShowTitle);
            _back = machine.Back;
        }

        void GiveFighters(int first, int second)
        {
            _setup.P1Character = first;
            _setup.P2Character = second;
            _drawn = true;
            ShowStageSelect();
        }

        public void ShowStageSelect()
        {
            var s = Open("Stage Select", Screen.StageSelect, 1f, false);
            _back = () => ShowCharacterSelect(true);
            StageSelectScreen.Build(s, _setup.P2IsCpu ? _setup.CpuLevel : 0, level => _setup.CpuLevel = level, ShowVs);
        }

        /// <summary>Three special moves of a fighter with their commands, for the card beside them.</summary>
        string[] MovesOf(int index) => index == 0
            ? new[] { "Ki Blast|236 + P", "Rising Fist|623 + P", "Spear Kick|236 + K" }
            : new[] { "Flame Ki Blast|236 + P", "Flame Rising Fist|623 + P", "Cyclone Kick|214 + K" };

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
            var s = Open("VS", Screen.Vs, 1f, false);
            string p2 = _setup.P2IsCpu ? "CPU LEVEL " + _setup.CpuLevel : _setup.Mode == GameMode.Training ? "DUMMY" : "PLAYER 2";
            string rules = _setup.Mode == GameMode.Training ? "HEALTH AND GAUGES REFILL" : $"FIRST TO {runner.Rules.Config.RoundsToWin} ROUNDS";
            VersusScreen.Build(s, (NameOf(_setup.P1Character), "PLAYER 1", StyleOf(_setup.P1Character)), (NameOf(_setup.P2Character), p2, StyleOf(_setup.P2Character)), rules, vsSeconds);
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
            MenuSound.Play("Pause");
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
            AddTextOptions(s);
            UiKit.Button(s, _setup.Mode == GameMode.Training ? "RESET POSITIONS" : "RESTART MATCH", Rematch);
            UiKit.Button(s, "CHARACTER SELECT", () => ShowCharacterSelect(true));
            UiKit.Button(s, "MAIN MENU", ShowTitle);
            UiKit.Select(resume);
        }

        /// <summary>How the damage numbers and move names in the fight look.</summary>
        void AddTextOptions(Transform s)
        {
            if (hud != null && hud.TextStyle is FightTextStyle style)
            {
                CycleButton(s, "DAMAGE NUMBERS", () => "DAMAGE NUMBERS: " + FightTextOptions.Describe(FightTextOptions.DamageNumbers(style), FightTextOptions.DamageNumberSize(style)),
                    () => FightTextOptions.NextDamageNumbers(style));
                CycleButton(s, "MOVE NAMES", () => "MOVE NAMES: " + FightTextOptions.Describe(FightTextOptions.MoveNames(style), FightTextOptions.MoveNameSize(style)),
                    () => FightTextOptions.NextMoveNames(style));
            }
        }

        /// <summary>A button that changes a setting in place and shows its new value.</summary>
        static void CycleButton(Transform parent, string name, System.Func<string> label, System.Action next)
        {
            Text text = null;
            var b = UiKit.Button(parent, label(), () => { next(); text.text = label(); });
            b.name = "Button " + name;
            b.GetComponent<MenuSound>().Pressed = "Switch";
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
            UiKit.Label(s, "MATCH OVER", 80, UiKit.Accent); // the winner's name is painted beside them
            if (winner != null && r.MatchWinner == 2 && _setup.P2IsCpu) UiKit.Label(s, $"CPU level {_setup.CpuLevel}", 32, UiKit.Ink);
            UiKit.Label(s, $"Rounds  {r.P1Wins} - {r.P2Wins}", 40, UiKit.Ink);
            if (online)
            {
                _online.AddResultButtons(s);
                return;
            }
            var again = UiKit.Button(s, "REMATCH", Rematch);
            UiKit.Button(s, "CHARACTER SELECT", () => ShowCharacterSelect(true));
            UiKit.Button(s, "MAIN MENU", ShowTitle);
            UiKit.Select(again);
        }

        void Rematch()
        {
            runner.ResetMatch();
            runner.Sound.InMatch = true; // the results screen brought the tune of the menus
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

        /// <summary>The fighting style, from its line in the profile.</summary>
        string StyleOf(int index)
        {
            foreach (var line in ProfileOf(index).Split('\n'))
                if (line.TrimStart().StartsWith("Style")) return line.Trim().Substring(5).Trim().ToUpperInvariant();
            return "";
        }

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
