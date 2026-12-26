using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
    /// Measures frame times of real fighting in the Main scene: play mode, 1920x1080 with 4x MSAA, uncapped, combos and
    /// Drive Rushes played with real inputs at normal speed. Every frame waits for the graphics card, so a time is the
    /// whole cost of that frame. For batch mode; writes CH_OUT/bench.txt.
    /// CH_BENCH=fire plays Ren's fireballs instead: on a burning opponent, up close and against Kaito's ki blast; ki has Kaito throw them.
    /// CH_BENCH=trails plays the strikes that draw a trail, the first half Kaito's and the second half Ren's.
    /// CH_BENCH=stage stands still, then plays a Drive Impact and two supers: what the stage costs when it is quiet and when all of it moves.
    /// CH_BENCH=intro plays the second match entrance over and over and lists it shot by shot.
    /// CH_SECONDS=12 is a shorter run, enough to see the first use of everything.
    /// CH_TEXT=hud leaves the on-screen text out and CH_TEXT=off the whole HUD, to see what they cost.
    /// </summary>
    [InitializeOnLoad]
    public static class FightBench
    {
        const string Pending = "ConceptHaus.FightBench";
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const float WarmUp = 0.35f;
        static float SceneSeconds => Entrance ? MatchIntro.Second.CutTime + 0.2f : Supers || Stage ? 3.2f : 2.2f;
        static readonly float Seconds = float.TryParse(System.Environment.GetEnvironmentVariable("CH_SECONDS"), out float s) ? s : 44f;

        struct AfterScripts { }

        static FightBench()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
                SessionState.EraseBool(Pending);
                Begin();
            };
        }

        public static void RunBatch()
        {
            EditorSceneManager.OpenScene(TestStageBuilder.MainScenePath);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        sealed class Hands : IInputSource
        {
            public readonly InputScript Script = new InputScript();
            public MatchRunner Runner;
            public bool Second;
            public InputFrame Sample()
            {
                uint rng = 1;
                var g = Runner.State;
                return Second ? Script.Next(g.P2, g.P1, Runner.Data.P2, Runner.Rules.Config, ref rng, 0) : Script.Next(g.P1, g.P2, Runner.Data.P1, Runner.Rules.Config, ref rng, 0);
            }
        }

        sealed class Still : IInputSource { public InputFrame Sample() => default; }

        static readonly string[][] Combos =
        {
            new[] { "5MP", "hit", "rush", "5HP", "hit" },
            new[] { "5LP", "hit", "5LP", "hit", "5LP", "hit" },
            new[] { "5MP", "hit", "rush", "5MP", "hit" },
            new[] { "5HP", "hit" },
            new[] { "2MK", "hit", "236MP" },
        };

        static readonly string[][] Fireballs =
        {
            new[] { "236PP", "hit", "236HP", "hit" },
            new[] { "236MP", "hit", "236LP", "hit" },
            new[] { "236LP", "236HP" },
            new[] { "5HP", "hit", "236PP", "hit" },
        };
        static readonly bool Ki = System.Environment.GetEnvironmentVariable("CH_BENCH") == "ki", Fire = Ki || System.Environment.GetEnvironmentVariable("CH_BENCH") == "fire";

        static readonly string[][] Strikes =
        {
            new[] { "623HP", "hit" },
            new[] { "214KK", "hit" },
            new[] { "236HK", "hit" },
            new[] { "5HP", "hit", "623PP", "hit" },
            new[] { "214HK", "hit" },
            new[] { "236KK", "hit" },
        };
        static readonly string[][] SuperArts = { new[] { "CA", "hit" }, new[] { "SA1", "hit" }, new[] { "SA3", "hit" } };
        static readonly string[][] StageScenes = { new string[0], new[] { "DI", "hit" }, new[] { "SA3", "hit" }, new[] { "CA", "hit" } };
        static readonly bool Stage = System.Environment.GetEnvironmentVariable("CH_BENCH") == "stage";
        static readonly bool Supers = System.Environment.GetEnvironmentVariable("CH_BENCH") == "supers";
        static readonly bool Entrance = System.Environment.GetEnvironmentVariable("CH_BENCH") == "intro";
        static readonly bool Trails = System.Environment.GetEnvironmentVariable("CH_BENCH") == "trails";
        static readonly HashSet<string> TrailIds = new HashSet<string> { View.Vfx.VfxIds.KaitoRisingFist, View.Vfx.VfxIds.KaitoCycloneKick, View.Vfx.VfxIds.KaitoSpearKick,
            View.Vfx.VfxIds.RenRisingFlame, View.Vfx.VfxIds.RenCycloneKick, View.Vfx.VfxIds.RenDragonHeel };

        static MatchRunner _runner;
        static Camera _cam;
        static RenderTexture _rt;
        static Texture2D _pixel;
        static Hands _hands, _theirs;
        static ActionLibrary _moves, _theirMoves;
        static float _start, _next;
        static int _scene, _character = -1;
        static long _last;
        static readonly List<(float ms, string what)> Frames = new List<(float, string)>();
        static readonly List<string> Slow = new List<string>();
        const float SlowMs = 11f;
        static int _collections;
        static bool _textOff;

        static void Begin()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            _runner = Object.FindFirstObjectByType<MatchRunner>();
            _cam = Camera.main;
            _rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _cam.targetTexture = _rt;
            _cam.enabled = false;
            _pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            Object.FindFirstObjectByType<GameFlow>().gameObject.SetActive(false);
            Object.FindFirstObjectByType<FightHud>(FindObjectsInactive.Include).enabled = System.Environment.GetEnvironmentVariable("CH_TEXT") != "off";
            _textOff = System.Environment.GetEnvironmentVariable("CH_TEXT") == "hud";
            _hands = new Hands { Runner = _runner };
            _start = Time.realtimeSinceStartup;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            StrikeReviewCapture.Hook<UnityEngine.PlayerLoop.PostLateUpdate, AfterScripts>(ref loop, Frame, "FinishFrameRendering");
            PlayerLoop.SetPlayerLoop(loop);
        }

        static void Frame()
        {
            if (_runner == null) return;
            float now = Time.realtimeSinceStartup - _start;
            if (_textOff && Object.FindFirstObjectByType<FightTextBoard>() is FightTextBoard board) { board.enabled = false; _textOff = false; }
            _cam.Render();
            RenderTexture.active = _rt;
            _pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // waits for the graphics card
            RenderTexture.active = null;
            long stamp = Stopwatch.GetTimestamp();
            float ms = (stamp - _last) * 1000f / Stopwatch.Frequency;
            _last = stamp;
            bool changing = now >= _next;
            if (now < 3f && ms > SlowMs) Slow.Add($"  loading, {now:0.00} s: {ms:0.0} ms");
            if (now > WarmUp && !changing && _character >= 0)
            {
                Frames.Add((ms, Doing()));
                if (ms > SlowMs)
                    Slow.Add($"  {now:0.0} s, scene {_scene}: {ms:0.0} ms, {Doing()}, collected memory: {System.GC.CollectionCount(0) != _collections}, on screen: " +
                        string.Join(" ", Object.FindObjectsByType<View.Vfx.VfxEffect>(FindObjectsSortMode.None).Select(f => $"{f.Id}@{f.Running * 60f:0}")));
            }
            _collections = System.GC.CollectionCount(0);
            if (now > WarmUp + Seconds) { Report(); return; }
            if (!changing) return;
            _next = now + SceneSeconds;
            Next(!Ki && (Fire || now > WarmUp + Seconds * 0.5f) ? 1 : 0);
            _last = Stopwatch.GetTimestamp(); // the reset itself does not count
        }

        static void Next(int character)
        {
            if (Entrance)
            {
                typeof(MatchRunner).GetField("introChoice", Private).SetValue(_runner, MatchIntro.Choice.Second);
                _character = 0;
                _runner.Configure(new MatchSetup { Mode = GameMode.Versus, P1Character = 0, P2Character = 1 });
                _runner.SetInputSources(new Still(), new Still());
                _runner.ResetMatch();
                _scene++;
                return;
            }
            if (_character != character)
            {
                _character = character;
                _runner.Configure(new MatchSetup { Mode = GameMode.Training, P1Character = character, P2Character = 1 - character });
                _theirs = new Hands { Runner = _runner, Second = true };
                _runner.SetInputSources(_hands, Fire ? (IInputSource)_theirs : new Still());
                _theirMoves = new ActionLibrary(_runner.Data.P2, _runner.Rules.Config);
                _moves = new ActionLibrary(_runner.Data.P1, _runner.Rules.Config);
            }
            _runner.ResetMatch();
            var field = typeof(MatchRunner).GetField("_state", Private);
            var g = (GameState)field.GetValue(_runner);
            int apart = Units.Cm(Fire && _scene % 3 != 0 ? 130 : 45);
            g.P1.X = -apart;
            g.P2.X = apart;
            field.SetValue(_runner, g);
            var steps = (Stage ? StageScenes[_scene % StageScenes.Length] : Supers ? SuperArts[_scene % SuperArts.Length] : Fire ? Fireballs[_scene % Fireballs.Length] : Trails ? Strikes[_scene % Strikes.Length] : Combos[_scene % Combos.Length]).Select(w => w == "hit" ? Step.WaitHit() : w == "rush" ? Step.DriveRush() : Step.Press(_moves.Find(w))).ToList();
            steps.Insert(0, Step.Hold(5, 25));
            _hands.Script.Begin(steps.ToArray(), steps.Count, 0);
            _theirs.Script.Clear();
            if (Fire && _scene % 4 == 2) _theirs.Script.Begin(new[] { Step.Hold(5, 25), Step.Press(_theirMoves.Find("236LP")) }, 2, 0);
            _scene++;
        }

        static string Doing()
        {
            if (Entrance) return _runner.InIntro ? _runner.Intro.ShotAt(_runner.IntroTime).ToString() : "the rest";
            if (Stage) return (_scene - 1) % StageScenes.Length == 0 ? "standing" : StageScenes[(_scene - 1) % StageScenes.Length][0];
            var f = _runner.State.P1;
            if (Fire)
            {
                bool burning = false, ball = false;
                foreach (var fx in Object.FindObjectsByType<View.Vfx.VfxEffect>(FindObjectsSortMode.None))
                {
                    burning |= fx.Id == View.Vfx.VfxIds.RenBurn || fx.Id == View.Vfx.VfxIds.KaitoKiHit;
                    ball |= fx.Id == View.Vfx.VfxIds.RenFlameOrb || fx.Id == View.Vfx.VfxIds.KaitoKiOrb;
                }
                return burning && ball ? "burning body and fireball" : burning ? "burning body" : ball ? "fireball" : "the rest";
            }
            if (Supers)
                return Object.FindObjectsByType<View.Vfx.VfxEffect>(FindObjectsSortMode.None).Any(fx => fx.Id == View.Vfx.VfxIds.KaitoSuperAura || fx.Id == View.Vfx.VfxIds.RenSuperAura) ? "super on screen" : "the rest";
            if (Trails)
                return Object.FindObjectsByType<View.Vfx.VfxEffect>(FindObjectsSortMode.None).Any(fx => TrailIds.Contains(fx.Id)) ? "trail on screen" : "the rest";
            bool rush = f.ActionId == ActionId.DriveRush || (f.InMove && (f.Flags & FighterFlags.DriveRushBonus) != 0);
            return rush ? "Drive Rush and its hit" : _runner.State.P2.ComboHits > 0 ? "combo hits" : "the rest";
        }

        static void Report()
        {
            var text = new StringBuilder($"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, 1920x1080 4x MSAA\n");
            foreach (var part in Frames.GroupBy(f => f.what).Select(g => (g.Key, All: g.Select(f => f.ms))).Append(("everything", All: Frames.Select(f => f.ms))))
            {
                var ms = part.All.OrderBy(v => v).ToArray();
                float mean = ms.Average();
                text.AppendLine($"{part.Item1}: {ms.Length} frames, mean {mean:0.0} ms ({1000f / mean:0} fps), 99% {ms[(int)(ms.Length * 0.99f)]:0.0} ms, worst {ms[ms.Length - 1]:0.0} ms, over 16.7 ms: {ms.Count(v => v > 16.7f)}");
            }
            text.AppendLine($"frames over {SlowMs} ms:");
            foreach (string line in Slow) text.AppendLine(line);
            File.WriteAllText(Path.Combine(System.Environment.GetEnvironmentVariable("CH_OUT"), "bench.txt"), text.ToString());
            _runner = null;
            EditorApplication.Exit(0);
        }
    }
}
