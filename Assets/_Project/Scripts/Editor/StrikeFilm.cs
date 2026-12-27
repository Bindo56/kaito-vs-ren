using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Films moves and combos in the Main scene, played with real inputs, one picture per tick at 1920x1080,
    /// close in on single moves and from the fight camera for combos. Each line of the script is
    ///   name|attacker|distance in cm|none, block, parry, low, tech, crouch, crouchblock or move:id:frames|step step step
    /// where move:id:frames has the defender do a move of their own that many frames after the start (a counter, a punish, a
    /// projectile clash). The steps are press:id, jump:id, hold:direction:frames, hit, recover:n, land and rush. After the distance, r attacks
    /// from the right, c puts the defender in the corner and b the attacker ("150rc"). Written to the output folder:
    ///   {name}/c0000.jpg, w0000.jpg   the closer view, or the fight camera's for names with "combo"
    ///   {name}/c0000.jpg             follows the projectile to its end, for names with "ball"
    ///   {name}/a0000.jpg             the attacker from in front and a little above as well, for names with "angle"
    ///   {name}/h0000.jpg             the attacker's hand close up as well, for names ending in "handL" or "handR"
    ///   {name}/s0000.jpg             the pictures right after the match was reset as well, for names with "reset"; what the
    ///                                scene before left behind is not cleared away for these
    /// Names with "swap" set the fighters up anew first and are filmed like "reset"; names with "round" play a real round that the
    /// next hit ends, on into the round after it. With "round" as well: "win" ends the match, "final" starts the last round,
    /// "time" lets the clock run out, "double" knocks both out, "hurt" is no perfect round, "burnout" empties the defender's Drive;
    /// "match" films a whole match between two CPU players, from the walk-in to the winner: name|||level level|seconds at most.
    /// With a file after the name, "match" plays the exchanges written there instead: name|file|||seconds at most, see <see cref="MatchDirector"/>.
    /// "intro" films the end of the walk-in and the start of round 1 instead.
    /// Names with "rise" go on until the defender is back on their feet.
    /// Names with "cut34" stop at that tick, in the middle of whatever goes on, for a "reset" to follow.
    /// CH_HUD=1 films from the fight camera with the HUD and the screen effects; CH_SIZE=1728x1080 is another picture size.
    ///   film.csv                             name, tick, in a move, hitstop, hits so far, clips on both fighters
    ///   done.txt                             when finished
    ///   log.jsonl, moves.jsonl               with CH_LOG=1: what is in each picture, for placing sound (<see cref="FilmLog"/>)
    /// "match" with "opening" in the name films the first round only, from its call to the start of the second, and picks one of ordinary length.
    /// "drained" with "round": the defender has next to no Drive left, so that the next block is a Burnout.
    /// </summary>
    [InitializeOnLoad]
    public static class StrikeFilm
    {
        const string Pending = "ConceptHaus.StrikeFilm";

        static StrikeFilm()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                string job = SessionState.GetString(Pending, "");
                if (change != PlayModeStateChange.EnteredPlayMode || job == "") return;
                SessionState.EraseString(Pending);
                var parts = job.Split('|');
                new StrikeFilmCapture(parts[0], parts[1]).Begin();
            };
        }

        /// <summary>For batch mode: the script and the output folder come from CH_SCRIPT and CH_OUT; CH_BUILD=fire rebuilds the fire first, ki the ki, trails those of the strikes, supers and moves theirs (strikes trails and supers, new all three), 1 the hit sparks too, all everything.</summary>
        public static void RenderBatch()
        {
            string build = System.Environment.GetEnvironmentVariable("CH_BUILD");
            bool all = build == "all";
            if (all) Vfx.VfxLibraryBuilder.BuildDriveImpact();
            if (all || build == "1") Vfx.VfxLibraryBuilder.BuildHitSparks();
            if (all || build == "1" || build == "fire") Vfx.VfxLibraryBuilder.BuildFire();
            if (all || build == "ki") Vfx.VfxLibraryBuilder.BuildKi();
            if (all || build == "trails" || build == "strikes" || build == "new") Vfx.VfxLibraryBuilder.BuildStrikeTrails();
            if (build == "text") Vfx.VfxLibraryBuilder.BuildFightText();
            if (all || build == "supers" || build == "strikes" || build == "new") Vfx.VfxLibraryBuilder.BuildSupers();
            if (all || build == "moves" || build == "new") Vfx.VfxLibraryBuilder.BuildMoves();
            if (all || build == "intro") Vfx.VfxLibraryBuilder.BuildIntro();
            Render(System.Environment.GetEnvironmentVariable("CH_SCRIPT"), System.Environment.GetEnvironmentVariable("CH_OUT"));
        }

        public static void Render(string script, string folder)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(TestStageBuilder.MainScenePath);
            SessionState.SetString(Pending, $"{script}|{folder}");
            EditorApplication.EnterPlaymode();
        }
    }

    sealed class StrikeFilmCapture
    {
        sealed class Script : IInputSource
        {
            public InputFrame Now;
            public InputFrame Sample() => Now;
        }

        struct BeforeScripts { }
        struct AfterScripts { }

        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly int Width = Size(0, 1920), Height = Size(1, 1080);
        static readonly bool Hud = System.Environment.GetEnvironmentVariable("CH_HUD") == "1";
        const int Settle = 40, LeadIn = 14, LeadOut = 26, Longest = 420, LandingOut = 56;

        readonly string _script, _dir;
        readonly Script _p1 = new Script(), _p2 = new Script();
        readonly StringBuilder _csv = new StringBuilder("name,tick,inMove,hitstop,hits,attackerClip,victimClip\n");
        readonly SemaphoreSlim _writers = new SemaphoreSlim(4);
        FilmLog _log;
        MatchRunner _runner;
        FieldInfo _state, _accumulator;
        FighterView _view1, _view2;
        Camera _cam, _over;
        RenderTexture _hud;
        Texture2D _hudTex;
        RenderTexture _rt;
        Texture2D _tex;
        IEnumerator<bool> _steps;
        string _shot;
        int _tick, _hits, _settling = -1, _drawn, _sinceIntro = -1;
        float _middle, _tall;
        /// <summary>The first pictures a fresh editor draws lack textures and colours, so they are drawn and thrown away.</summary>
        const int Discarded = 10;

        static int Size(int which, int usual)
        {
            string size = System.Environment.GetEnvironmentVariable("CH_SIZE");
            return string.IsNullOrEmpty(size) ? usual : int.Parse(size.Split('x')[which]);
        }

        public StrikeFilmCapture(string script, string dir) { _script = script; _dir = dir; }

        public void Begin()
        {
            Directory.CreateDirectory(_dir);
            Time.captureFramerate = Simulation.TicksPerSecond;
            EditorSettings.asyncShaderCompilation = false;
            _runner = Object.FindFirstObjectByType<MatchRunner>();
            _state = typeof(MatchRunner).GetField("_state", Private);
            _accumulator = typeof(MatchRunner).GetField("_accumulator", Private);
            _cam = Camera.main;
            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _cam.targetTexture = _rt; // also gives the fight camera the right aspect
            _cam.enabled = false;
            _tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Object.FindFirstObjectByType<GameFlow>().gameObject.SetActive(false);
            if (Hud) Object.FindFirstObjectByType<FightHud>(FindObjectsInactive.Include).enabled = true;
            else foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
            if (System.Environment.GetEnvironmentVariable("CH_LOG") == "1") _log = new FilmLog(_dir, _runner);
            _steps = Steps();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            StrikeReviewCapture.Hook<UnityEngine.PlayerLoop.Update, BeforeScripts>(ref loop, Step, null);
            StrikeReviewCapture.Hook<UnityEngine.PlayerLoop.PostLateUpdate, AfterScripts>(ref loop, Photograph, "FinishFrameRendering");
            PlayerLoop.SetPlayerLoop(loop);
        }

        void Step()
        {
            if (_steps == null) return;
            string end = "done";
            try { if (_steps.MoveNext()) return; }
            catch (System.Exception e) { Debug.LogException(e); end = e.ToString(); }
            _steps = null;
            _log?.Close();
            for (int i = 0; i < 4; i++) _writers.Wait();
            File.WriteAllText(Path.Combine(_dir, "film.csv"), _csv.ToString());
            File.WriteAllText(Path.Combine(_dir, "done.txt"), end);
            EditorSettings.asyncShaderCompilation = true;
            Time.captureFramerate = 0;
            if (Application.isBatchMode) EditorApplication.Exit(end == "done" ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }

        IEnumerator<bool> Steps()
        {
            yield return true;
            _view1 = (FighterView)typeof(MatchRunner).GetField("p1View", Private).GetValue(_runner);
            _view2 = (FighterView)typeof(MatchRunner).GetField("p2View", Private).GetValue(_runner);
            string attacker = null;
            ActionLibrary moves = null, theirs = null;
            InputScript hands = new InputScript(), others = new InputScript();
            foreach (var line in File.ReadAllLines(_script))
            {
                if (line.Trim() == "") continue;
                var part = line.Split('|');
                if (part[0].StartsWith("match"))
                {
                    foreach (var _ in Match(part[0], part[1], part[3], int.Parse(part[4]))) yield return true;
                    attacker = null;
                    continue;
                }
                bool round = part[0].Contains("round");
                if (part[1] != attacker || part[0].Contains("swap") || round)
                {
                    attacker = round ? null : part[1];
                    int me = part[1] == "Ren" ? 1 : 0;
                    typeof(MatchRunner).GetField("introChoice", Private).SetValue(_runner, part[0].Contains("second") ? MatchIntro.Choice.Second : MatchIntro.Choice.First);
                    _runner.Configure(new MatchSetup { Mode = round ? GameMode.Versus : GameMode.Training, P1Character = me, P2Character = 1 - me });
                    if (Hud)
                    {
                        var flow = Object.FindFirstObjectByType<GameFlow>(FindObjectsInactive.Include);
                        typeof(GameFlow).GetField("_setup", Private).SetValue(flow, _runner.Setup);
                        typeof(GameFlow).GetMethod("SetHudNames", Private).Invoke(flow, null);
                    }
                    _runner.SetInputSources(_p1, _p2);
                    moves = new ActionLibrary(_runner.Data.P1, _runner.Rules.Config);
                    theirs = new ActionLibrary(_runner.Data.P2, _runner.Rules.Config);
                    foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                        smr.forceMatrixRecalculationPerRender = true;
                }
                Directory.CreateDirectory(Path.Combine(_dir, part[0]));
                if (part[0].Contains("intro"))
                {
                    var clock = typeof(MatchRunner).GetField("_introElapsed", Private);
                    _tick = 0;
                    for (int i = 0; i < (part[0].Contains("whole") ? 870 : 220); i++)
                    {
                        // held, so that the clock is exactly the picture's however long the last one took: a slow start would skip the first splashes
                        float at = (part[0].Contains("whole") ? 0f : _runner.Intro.CutTime - 0.8f) + i / 60f;
                        _runner.Paused = _runner.InIntro && at < _runner.Intro.Length;
                        if (_runner.InIntro) clock.SetValue(_runner, at);
                        else _sinceIntro++;
                        OneTick();
                        _shot = part[0];
                        yield return true;
                    }
                    _sinceIntro = -1;
                    attacker = null;
                    continue;
                }
                bool reset = part[0].Contains("reset") || part[0].Contains("swap");
                Place(part[2], !reset);
                if (round) LastBreath(part[0]);
                for (int i = 0; i < Settle; i++)
                {
                    _p1.Now = _p2.Now = default;
                    OneTick();
                    _settling = i;
                    _shot = reset ? part[0] : null;
                    yield return true;
                }
                _settling = -1;

                var steps = Parse(part[4], moves);
                var answer = part[3].StartsWith("move:") ? part[3].Split(':') : null;
                others.Clear();
                bool critical = part[4].Contains("press:CA");
                _tick = _hits = 0;
                int quiet = 0;
                var cut = System.Text.RegularExpressions.Regex.Match(part[0], @"cut(\d+)");
                int longest = cut.Success ? int.Parse(cut.Groups[1].Value) : Longest;
                for (int i = 0; i < longest && quiet < (part[0].Contains("win") ? 190 : round ? 125 : part[0].Contains("land") ? LandingOut : LeadOut); i++)
                {
                    if (critical && !_runner.State.P1.InMove && _hits == 0) Weaken();
                    if (i == LeadIn) hands.Begin(steps, steps.Length, 0);
                    uint rng = 1;
                    var g = _runner.State;
                    _p1.Now = i < LeadIn ? default : hands.Next(g.P1, g.P2, _runner.Data.P1, _runner.Rules.Config, ref rng, 0);
                    if (answer != null && i == LeadIn + int.Parse(answer[2])) others.Begin(ConceptHaus.Fighting.AI.Step.Press(Known(theirs, answer[1])));
                    _p2.Now = answer != null ? others.Next(g.P2, g.P1, _runner.Data.P2, _runner.Rules.Config, ref rng, 0) : Defend(part[3], g, i - LeadIn);
                    OneTick();
                    _shot = part[0];
                    yield return true;
                    bool busy = round && _runner.State.Round.Round < 2 && _runner.State.Round.Phase != RoundPhase.MatchOver || InTheAir() || _runner.State.P1.InMove || _runner.State.P1.Airborne || hands.Active || _runner.State.P1.ActionId == ActionId.ThrowHold
                        || part[0].Contains("rise") && (_runner.State.P2.Airborne || _runner.State.P2.ActionId is ActionId.Knockdown or ActionId.Crumple or ActionId.WallSplat or ActionId.Thrown);
                    quiet = i > LeadIn + 4 && !busy ? quiet + 1 : 0;
                }
                if (hands.Aborted) Debug.LogWarning($"Strike film: {part[0]} was cut short");
                _csv.AppendLine($"{part[0]},end,{(hands.Aborted ? "aborted" : "ok")},,{_hits},,");
            }
        }

        /// <summary>
        /// A whole match, nothing cut, from the walk-in to the winner's pose: between two CPU players with nothing set up, or
        /// with the pad inputs of a written plan, for which both start each round with full Super gauges.
        /// </summary>
        IEnumerable<bool> Match(string name, string plan, string levels, int longest)
        {
            bool opening = name.Contains("opening");
            int[] level = plan == "" ? levels.Split(' ').Select(int.Parse).ToArray() : new[] { 5, 5 };
            Directory.CreateDirectory(Path.Combine(_dir, name));
            typeof(MatchRunner).GetField("introChoice", Private).SetValue(_runner, name.Contains("second") ? MatchIntro.Choice.Second : MatchIntro.Choice.First);
            _runner.Configure(new MatchSetup { Mode = GameMode.VsCpu, CpuLevel = level[1], P1Character = 0, P2Character = 1 });
            MatchDirector director = null;
            if (plan != "")
            {
                director = new MatchDirector(_runner.Data, File.ReadAllLines(plan), line => _csv.AppendLine($"# {_tick},{line}"));
                _runner.SetInputSources(_p1, _p2);
            }
            else
            {
                uint seed = opening ? Opening(level[0], level[1]) : Lively(level[0], level[1], longest);
                _runner.SetInputSources(new CpuInputSource(_runner, _runner.Data, 0, level[0], seed), new CpuInputSource(_runner, _runner.Data, 1, level[1], seed + 1000));
            }
            typeof(GameFlow).GetMethod("SetHudNames", Private).Invoke(Object.FindFirstObjectByType<GameFlow>(FindObjectsInactive.Include), null);
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
            FieldInfo intro = typeof(MatchRunner).GetField("_introElapsed", Private), win = typeof(MatchRunner).GetField("_winStart", Private);
            _tick = 0;
            int posing = 0;
            for (int i = 0; posing < 210 && i < longest * 60 + 700; i++)
            {
                // these two clocks run on real time: pinned to the pictures
                if (_runner.InIntro) intro.SetValue(_runner, Mathf.Max(0f, i / 60f - Time.unscaledDeltaTime));
                if (_runner.PosingWinner != 0) win.SetValue(_runner, Time.unscaledTime - posing++ / 60f);
                if (director != null)
                {
                    var g = _runner.State;
                    if (MatchDirector.FillSuper(ref g, _runner.Rules.Config)) _state.SetValue(_runner, g);
                    director.Tick(g, out _p1.Now, out _p2.Now);
                }
                OneTick();
                _shot = opening && _runner.InIntro ? null : name;
                yield return true;
                if (opening && _runner.State.Round is { Round: 2, Phase: RoundPhase.Fight, PhaseFrame: > 40 }) yield break;
            }
        }

        /// <summary>Plays first rounds without pictures and picks the one with the most different moves among those that end within 25 to 32 seconds.</summary>
        uint Opening(int level1, int level2)
        {
            uint best = 1;
            int most = -1;
            var events = new SimEvents();
            for (uint seed = 1; seed <= 120; seed++)
            {
                var g = _runner.State;
                CpuBrain a = new CpuBrain(_runner.Data, 0, DifficultyProfile.ForLevel(level1), seed), b = new CpuBrain(_runner.Data, 1, DifficultyProfile.ForLevel(level2), seed + 1000);
                var seen = new HashSet<string>();
                int t = 0;
                for (; t < 33 * 60 && g.Round.Phase is RoundPhase.Ready or RoundPhase.Fight; t++)
                {
                    events.Clear();
                    InputFrame p1 = a.Tick(g), p2 = b.Tick(g);
                    Simulation.Step(ref g, p1, p2, _runner.Data, events);
                    for (int i = 0; i < events.Count; i++) seen.Add(events[i].Type.ToString());
                    if (g.P1.InMove) seen.Add("1" + _runner.Data.P1.Moves[g.P1.MoveIndex].Id);
                    if (g.P2.InMove) seen.Add("2" + _runner.Data.P2.Moves[g.P2.MoveIndex].Id);
                }
                if (g.Round.Phase != RoundPhase.KO || t < 25 * 60) continue;
                if (seen.Count > most) { most = seen.Count; best = seed; Debug.Log($"Opening film: seed {seed}, {t / 60} s, {string.Join(" ", seen)}"); }
            }
            return best;
        }

        /// <summary>Plays some matches without pictures and picks the one that shows the most different moves in the time.</summary>
        uint Lively(int level1, int level2, int longest)
        {
            uint best = 1;
            int most = -1;
            var events = new SimEvents();
            for (uint seed = 1; seed <= 40; seed++)
            {
                var g = _runner.State;
                CpuBrain a = new CpuBrain(_runner.Data, 0, DifficultyProfile.ForLevel(level1), seed), b = new CpuBrain(_runner.Data, 1, DifficultyProfile.ForLevel(level2), seed + 1000);
                var seen = new HashSet<string>();
                int t = 0;
                for (; t < longest * 60 && g.Round.Phase != RoundPhase.MatchOver; t++)
                {
                    events.Clear();
                    InputFrame p1 = a.Tick(g), p2 = b.Tick(g);
                    Simulation.Step(ref g, p1, p2, _runner.Data, events);
                    if (g.P1.InMove) seen.Add("1" + _runner.Data.P1.Moves[g.P1.MoveIndex].Id);
                    if (g.P2.InMove) seen.Add("2" + _runner.Data.P2.Moves[g.P2.MoveIndex].Id);
                }
                if (g.Round.Phase != RoundPhase.MatchOver) continue;
                int score = seen.Count + 6 * seen.Count(m => m.Contains("SA") || m.Contains("CA") || m.Contains("DI"));
                if (score > most) { most = score; best = seed; Debug.Log($"Match film: seed {seed}, {t / 60} s, {string.Join(" ", seen)}"); }
            }
            return best;
        }

        /// <summary>A projectile is still flying: it is filmed to its end.</summary>
        bool InTheAir()
        {
            var set = _runner.State.Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
                if (ProjectileSet.At(ref set, i).Active) return true;
            return false;
        }

        const float BallTall = 2.3f;

        /// <summary>Where the projectile in the air is on the lane.</summary>
        float? Ball()
        {
            var set = _runner.State.Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
                if (ProjectileSet.At(ref set, i) is { Active: true } p) return SimSpace.ToWorld(p.X, p.Y).x;
            return null;
        }

        static ConceptHaus.Fighting.AI.Step[] Parse(string text, ActionLibrary moves)
        {
            var list = new List<ConceptHaus.Fighting.AI.Step>();
            foreach (var word in text.Split(' '))
            {
                var p = word.Split(':');
                switch (p[0])
                {
                    case "press": list.Add(ConceptHaus.Fighting.AI.Step.Press(Known(moves, p[1]))); break;
                    case "jump": list.Add(ConceptHaus.Fighting.AI.Step.JumpIn(Known(moves, p[1]))); break;
                    case "hold": list.Add(ConceptHaus.Fighting.AI.Step.Hold(int.Parse(p[1]), int.Parse(p[2]))); break;
                    case "hit": list.Add(ConceptHaus.Fighting.AI.Step.WaitHit()); break;
                    case "recover": list.Add(ConceptHaus.Fighting.AI.Step.WaitRecovery(int.Parse(p[1]))); break;
                    case "land": list.Add(ConceptHaus.Fighting.AI.Step.WaitLanding()); break;
                    case "rush": list.Add(ConceptHaus.Fighting.AI.Step.DriveRush()); break;
                    default: throw new System.ArgumentException($"unknown step {word}");
                }
            }
            return list.ToArray();
        }

        static MoveInfo Known(ActionLibrary moves, string id) =>
            moves.Find(id) ?? throw new System.ArgumentException($"{moves.Table.Name} has no move {id} (of {moves.Table.Moves.Length})");

        /// <summary>Holds back just before the contact, so the defender does not walk away first.</summary>
        InputFrame Defend(string how, in GameState g, int frame)
        {
            if (how.StartsWith("over:")) return Mathf.Abs(frame - int.Parse(how.Substring(5))) < 4 ? InputFrame.FromNumpad(9, g.P2.Facing, InputBits.None) : default;
            if (how == "tech")
                return g.P2.ActionId == ActionId.Thrown && g.P2.ActionFrame == 3 ? new InputFrame(InputBits.LP | InputBits.LK) : default;
            if (how == "parry") return new InputFrame(InputBits.MP | InputBits.MK);
            if (how == "none") return default;
            if (how == "crouch") return InputFrame.FromNumpad(2, g.P2.Facing, InputBits.None);
            bool close = g.P2.ActionId.IsBlockstun() || g.P1.InMove && g.P1.ActionFrame >= _runner.Data.P1.MoveFor(g.P1.Action).Startup - 2;
            return close ? InputFrame.FromNumpad(how == "low" || how == "crouchblock" ? 1 : 4, g.P2.Facing, InputBits.None)
                : how == "crouchblock" ? InputFrame.FromNumpad(2, g.P2.Facing, InputBits.None) : default;
        }

        /// <summary>The runner adds real time to its clock; pin it so exactly one tick runs per picture.</summary>
        void OneTick() => _accumulator.SetValue(_runner, 1.002 / Simulation.TicksPerSecond - Time.unscaledDeltaTime);

        void Weaken()
        {
            var g = (GameState)_state.GetValue(_runner);
            g.P1.Health = _runner.Rules.Config.CriticalArtHealth;
            _state.SetValue(_runner, g);
        }

        /// <summary>A real round, already under way, that the next hit ends.</summary>
        void LastBreath(string name)
        {
            typeof(MatchRunner).GetMethod("EndIntro", Private).Invoke(_runner, null);
            var g = (GameState)_state.GetValue(_runner);
            g.Round.Phase = RoundPhase.Fight;
            g.P2.Health = 1;
            if (name.Contains("hurt")) g.P1.Health /= 2;
            if (name.Contains("win")) g.Round.P1Wins = 1;
            if (name.Contains("final")) g.Round.P2Wins = 1;
            if (name.Contains("time")) g.Round.Timer = Settle + LeadIn;
            if (name.Contains("double")) g.P1.Health = g.P2.Health = 0;
            if (name.Contains("drained")) { g.P2.Drive = 1; g.P2.Health = _runner.Rules.Config.MaxHealth; }
            if (name.Contains("burnout")) { g.P2.Flags |= FighterFlags.Burnout; g.P2.Drive = 0; g.P2.Health = _runner.Rules.Config.MaxHealth; }
            _state.SetValue(_runner, g);
        }

        void Place(string where, bool clean)
        {
            int cm = int.Parse(where.TrimEnd('r', 'c', 'b')), side = where.Contains("r") ? -1 : 1;
            int wall = _runner.Rules.Config.StageHalfWidth - _runner.Rules.Config.StandPushHalfWidth;
            int victim = where.Contains("c") ? wall : where.Contains("b") ? Units.Cm(cm) - wall : Units.Cm(cm) / 2;
            _runner.ResetMatch();
            var g = (GameState)_state.GetValue(_runner);
            g.P2.X = side * victim; g.P1.X = side * (victim - Units.Cm(cm));
            g.P1.Facing = (sbyte)side; g.P2.Facing = (sbyte)-side;
            g.P1.Super = _runner.Rules.Config.SuperBar * _runner.Rules.Config.SuperBars;
            _state.SetValue(_runner, g);
            if (!clean) return;
            foreach (var fx in Object.FindObjectsByType<ConceptHaus.Fighting.View.Vfx.VfxEffect>(FindObjectsSortMode.None)) fx.Cut();
            // every scene restarts the frame count, so the effects would take its hits for replayed ones
            var player = Object.FindFirstObjectByType<EventPlayer>();
            if (typeof(EventPlayer).GetField("_played", Private)?.GetValue(player) is long[] played)
                for (int i = 0; i < played.Length; i++) played[i] = long.MinValue;
        }

        void Photograph()
        {
            if (_steps == null) return;
            if (_drawn++ < Discarded) _cam.Render();
            if (_shot == null) return;
            string name = _shot;
            _shot = null;
            // the HUD fades in on real time: pinned to the pictures
            if (Hud && _sinceIntro >= 0)
                ((CanvasGroup)typeof(FightHud).GetField("_group", Private).GetValue(Object.FindFirstObjectByType<FightHud>())).alpha = Mathf.Clamp01(_sinceIntro / 20f);
            if (_settling >= 0) { Shoot($"{name}/s{_settling:0000}.jpg"); return; }
            ref readonly var g = ref _runner.State;
            _hits = Mathf.Max(_hits, g.P2.ComboHits);
            _csv.AppendLine($"{name},{_tick},{(g.P1.InMove ? 1 : 0)},{Mathf.Max(g.P1.Hitstop, g.P2.Hitstop)},{g.P2.ComboHits},{_view1.CurrentClipKey},{_view2.CurrentClipKey}");
            _log?.Picture(name, _tick, _cam);
            if (Hud || name.Contains("combo")) Shoot($"{name}/w{_tick:0000}.jpg");
            else
            {
                Vector3 at = _cam.transform.position;
                var turned = _cam.transform.rotation;
                float middle = (_view1.transform.position.x + _view2.transform.position.x) * 0.5f;
                float apart = Mathf.Abs(_view1.transform.position.x - _view2.transform.position.x);
                float lift = Mathf.Max(_view1.transform.position.y, _view2.transform.position.y) * 0.5f;
                float tan = Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float tall = Mathf.Max(2.35f + lift, (apart + 1.6f) * Height / Width);
                if (name.Contains("ball")) { tall = BallTall; middle = Ball() ?? _middle; }
                _middle = _tick == 0 ? middle : Mathf.Lerp(_middle, middle, 0.25f);
                _tall = _tick == 0 ? tall : Mathf.Lerp(_tall, tall, 0.25f);
                _cam.transform.SetPositionAndRotation(new Vector3(_middle, _tall * 0.5f - 0.12f, -_tall * 0.5f / tan), Quaternion.identity);
                Shoot($"{name}/c{_tick:0000}.jpg");
                if (name.Contains("angle")) ShootAngle(name, tan);
                if (name.EndsWith("handL") || name.EndsWith("handR")) ShootHand(name, name.EndsWith("L"));
                _cam.transform.SetPositionAndRotation(at, turned);
            }
            _tick++;
        }

        /// <summary>The attacker from 50 degrees round towards the front, and from above the knee.</summary>
        void ShootAngle(string name, float tan)
        {
            Vector3 at = _view1.transform.position;
            float ahead = _runner.State.P1.Facing;
            var from = Quaternion.Euler(14f, -50f * ahead, 0f);
            _cam.transform.SetPositionAndRotation(new Vector3(at.x + 0.15f * ahead, 0.75f + at.y * 0.6f, 0f) + from * Vector3.back * (1.15f / tan), from);
            Shoot($"{name}/a{_tick:0000}.jpg");
        }

        /// <summary>From where the fight camera stands, zoomed in on the hand so that nothing nearer is cut open, without the effects.</summary>
        void ShootHand(string name, bool left)
        {
            const float High = 0.62f, Away = 4f;
            float wide = _cam.fieldOfView;
            var model = _view1.GetComponentInChildren<Animator>();
            Vector3 hand = model.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
            _cam.transform.SetPositionAndRotation(hand + Vector3.back * Away, Quaternion.identity);
            _cam.fieldOfView = 2f * Mathf.Atan(High * 0.5f / Away) * Mathf.Rad2Deg;
            var hidden = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                bool body = !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)
                            && (r.transform.IsChildOf(_view1.transform) || r.transform.IsChildOf(_view2.transform));
                if (body || !r.enabled) continue;
                r.enabled = false;
                hidden.Add(r);
            }
            Shoot($"{name}/h{_tick:0000}.jpg");
            foreach (var r in hidden) r.enabled = true;
            _cam.fieldOfView = wide;
        }

        /// <summary>The HUD has a camera and a picture of its own, laid over the finished one as in the game: a blurred background must not blur the HUD.</summary>
        Camera Over(Canvas canvas)
        {
            const int Layer = 5;
            foreach (var t in canvas.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            if (_over != null) return _over;
            _over = new GameObject("HUD Eye").AddComponent<Camera>();
            _over.enabled = false;
            _over.cullingMask = 1 << Layer;
            _cam.cullingMask &= ~(1 << Layer);
            _over.nearClipPlane = 0.1f;
            _over.clearFlags = CameraClearFlags.SolidColor;
            _over.backgroundColor = Color.clear;
            _over.allowHDR = false;
            _over.targetTexture = _hud = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _hudTex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            return _over;
        }

        static readonly float[] Linear = Enumerable.Range(0, 256).Select(i => Mathf.GammaToLinearSpace(i / 255f)).ToArray();
        static readonly byte[] Gamma = Enumerable.Range(0, 4097).Select(i => (byte)Mathf.RoundToInt(255f * Mathf.LinearToGammaSpace(i / 4096f))).ToArray();

        /// <summary>Lays the HUD, whose colours carry their own cover, over a picture.</summary>
        static void Lay(byte[] hud, byte[] picture)
        {
            for (int i = 0, n = 0; i < picture.Length; i += 3, n += 4)
            {
                if (hud[n + 3] == 0) continue;
                float left = 1f - hud[n + 3] / 255f;
                for (int c = 0; c < 3; c++) picture[i + c] = Gamma[(int)(Mathf.Min(1f, Linear[hud[n + c]] + Linear[picture[i + c]] * left) * 4096f)];
            }
        }

        void Shoot(string file)
        {
            if (Hud)
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = Over(c);
                        c.planeDistance = 0.12f;
                    }
            _cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            byte[] raw = _tex.GetRawTextureData(), hud = null;
            if (_over != null)
            {
                _over.Render();
                RenderTexture.active = _hud;
                _hudTex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                hud = _hudTex.GetRawTextureData();
            }
            RenderTexture.active = null;
            var format = _tex.graphicsFormat;
            string path = Path.Combine(_dir, file);
            _writers.Wait();
            Task.Run(() =>
            {
                try
                {
                    if (hud != null) Lay(hud, raw);
                    File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(raw, format, (uint)Width, (uint)Height, 0, 92));
                }
                finally { _writers.Release(); }
            });
        }
    }
}
