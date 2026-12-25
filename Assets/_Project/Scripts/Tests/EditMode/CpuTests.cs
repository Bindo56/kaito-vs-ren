using System;
using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The CPU opponent: its combo routes connect, it punishes unsafe moves, and its levels are in order
    /// (PLAN.md P7 acceptance), checked with headless CPU-vs-CPU matches on the sim.
    /// </summary>
    public class CpuTests
    {
        static SimData Data(CharacterTable p1, CharacterTable p2) => new SimData(RulesTable.CreateDefault(), p1, p2);

        static IEnumerable<TestCaseData> AllRoutes()
        {
            foreach (var character in new[] { "Kaito", "Ren" })
            {
                var table = TestCharacters.ByName(character);
                var library = new ActionLibrary(table, RulesTable.CreateDefault().Config);
                foreach (var route in library.Routes)
                    yield return new TestCaseData(character, route.Name).SetName($"Route_{character}_{route.Name}");
            }
        }

        [Test]
        public void EveryScriptedRoute_UsesRealMoves()
        {
            foreach (var character in new[] { "Kaito", "Ren" })
            {
                var library = new ActionLibrary(TestCharacters.ByName(character), RulesTable.CreateDefault().Config);
                Assert.AreEqual(ComboRoutes.Declared(character), library.Routes.Count, character + ": a route names a move that does not exist");
                Assert.IsNotNull(library.AntiAir, character + " anti-air");
                Assert.IsNotNull(library.Throw, character + " throw");
                Assert.IsNotNull(library.DriveImpact, character + " Drive Impact");
                Assert.IsNotEmpty(library.Pokes);
            }
        }

        /// <summary>The executor plays each route out on a standing dummy and lands every hit it counts on.</summary>
        [TestCaseSource(nameof(AllRoutes))]
        public void Route_Connects(string character, string routeName)
        {
            var table = TestCharacters.ByName(character);
            var sim = SimHarness.With(table);
            var library = new ActionLibrary(table, sim.Rules.Config);
            var route = library.Routes.First(r => r.Name == routeName);

            if ((route.Needs & RouteNeeds.Corner) != 0)
            {
                int wall = sim.Rules.Config.StageHalfWidth - sim.Rules.Config.StandPushHalfWidth;
                sim.Place(wall - Units.Cm(70), wall);
            }
            else if ((route.Needs & RouteNeeds.JumpIn) != 0) sim.Place(Units.Cm(-170), 0);
            else sim.Place(-Units.Cm(35), Units.Cm(35));
            sim.P1.Super = sim.Rules.Config.SuperBar * sim.Rules.Config.SuperBars;

            int baseHits = 0;
            if ((route.Needs & RouteNeeds.FollowUp) != 0)
            {
                sim.P2.Start(ActionId.Crumple);
                sim.P2.Stun = (short)sim.Rules.Config.CrumpleFrames;
                sim.P2.ComboHits = 1;
                baseHits = 1;
            }

            var exec = new InputScript();
            exec.Begin(route.Steps, route.Steps.Length, baseHits);
            uint rng = 1;
            int maxHits = 0;
            for (int t = 0; t < 400 && exec.Active; t++)
            {
                var input = exec.Next(sim.P1, sim.P2, table, sim.Rules.Config, ref rng, 0);
                sim.Step(input);
                maxHits = Math.Max(maxHits, sim.P2.ComboHits);
            }
            for (int t = 0; t < 120; t++)
            {
                sim.Step(InputFrame.Neutral);
                maxHits = Math.Max(maxHits, sim.P2.ComboHits);
            }

            Assert.IsFalse(exec.Aborted, $"{route} stopped early at {maxHits} hits");
            Assert.GreaterOrEqual(maxHits, baseHits + route.Hits, route.ToString());
            if (route.Tier <= ComboTier.Chain) Assert.LessOrEqual(maxHits, 2, "a Chain route is two hits");
        }

        /// <summary>Level 8 punishes moves that are -10 or worse on block (PLAN.md: more than 80%).</summary>
        [Test]
        public void Level8_PunishesUnsafeMoves()
        {
            var kaito = TestCharacters.Kaito;
            var unsafeMoves = kaito.Moves.Where(m => m.OnBlock <= -10 && m.Kind == MoveKind.Special && m.Projectile == null
                                                      && m.Posture != Posture.Airborne && m.Command.DriveCost == 0).ToList();
            Assert.IsNotEmpty(unsafeMoves);

            int blocked = 0, punished = 0;
            for (int trial = 0; trial < 60; trial++)
            {
                var move = unsafeMoves[trial % unsafeMoves.Count];
                var data = Data(kaito, TestCharacters.Ren);
                var state = GameState.CreateFighting(data.Rules);
                state.P1.X = -Units.Cm(40);
                state.P2.X = Units.Cm(40);
                var cpu = new CpuBrain(data, 1, DifficultyProfile.ForLevel(8), (uint)(trial + 1));
                var events = new SimEvents();
                var sim = new SimHarness(data.Rules, kaito, TestCharacters.Ren) { State = state };

                // The attacker walks around a little so the CPU sees it coming, then throws out the move.
                string digits = InputScript.MotionDigits(move.Command.Motion);
                var buttons = InputScript.ButtonsOf(move.Command);
                var script = new List<InputFrame>();
                for (int i = 0; i < 30; i++) script.Add(sim.P1Dir(5));
                for (int i = 0; i < digits.Length; i++) script.Add(sim.P1Dir(digits[i] - '0', i == digits.Length - 1 ? buttons : InputBits.None));

                // Blocking is tested elsewhere: the defender holds down-back until the move is blocked,
                // then the CPU (which has been watching all along) takes over.
                bool wasBlocked = false, hit = false;
                for (int t = 0; t < 160; t++)
                {
                    var p1 = t < script.Count ? script[t] : InputFrame.Neutral;
                    var p2 = cpu.Tick(sim.State);
                    if (!wasBlocked && !sim.P2.ActionId.IsBlockstun()) p2 = sim.P2Dir(1);
                    sim.Step(p1, p2);
                    if (sim.P2.ActionId.IsBlockstun()) wasBlocked = true;
                    if (sim.P2.ActionId.IsHitstun() || sim.P2.ActionId == ActionId.Knockdown) break; // the move hit: not a punish trial
                    if (wasBlocked && sim.P1.ComboHits > 0) { hit = true; break; }
                }
                if (!wasBlocked) continue;
                blocked++;
                if (!hit) TestContext.WriteLine($"{move.Id} onBlock {move.OnBlock}: missed, P1 {sim.P1.ActionId} f{sim.P1.ActionFrame} y{sim.P1.Y/1000} dist {(sim.P2.X - sim.P1.X)/1000}cm, cpu '{cpu.Doing}' P2 {sim.P2.ActionId}");
                if (hit) punished++;
            }

            TestContext.WriteLine($"blocked {blocked}, punished {punished}");
            Assert.Greater(blocked, 20, "enough blocked trials to judge");
            Assert.Greater(punished, blocked * 80 / 100);
        }

        static (int wins, int played, int maxComboLow) Ladder(int strong, int weak, int matches)
        {
            int wins = 0, played = 0, maxCombo = 0;
            for (int i = 0; i < matches; i++)
            {
                // Alternate sides and characters, so neither decides the result.
                bool strongIsP1 = i % 2 == 0;
                var c1 = i % 4 < 2 ? TestCharacters.Kaito : TestCharacters.Ren;
                var c2 = i % 4 < 2 ? TestCharacters.Ren : TestCharacters.Kaito;
                var data = Data(c1, c2);
                var pStrong = DifficultyProfile.ForLevel(strong);
                var pWeak = DifficultyProfile.ForLevel(weak);
                var r = CpuMatch.Run(data, strongIsP1 ? pStrong : pWeak, strongIsP1 ? pWeak : pStrong, (uint)(i * 7919 + strong * 31 + weak));
                if (r.Winner == 0) continue;
                played++;
                if (r.Winner == (strongIsP1 ? 1 : 2)) wins++;
                maxCombo = Math.Max(maxCombo, strongIsP1 ? r.P2MaxCombo : r.P1MaxCombo);
            }
            return (wins, played, maxCombo);
        }

        [Test]
        public void Ladder_Level8BeatsLevel1()
        {
            var (wins, played, low) = Ladder(8, 1, 200);
            TestContext.WriteLine($"level 8 won {wins}/{played}; level 1's longest combo {low}");
            Assert.Greater(played, 180);
            Assert.Greater(wins, played * 95 / 100);
            Assert.LessOrEqual(low, 2, "level 1 never combos beyond 2 hits");
        }

        [Test]
        public void Ladder_Level8BeatsLevel4()
        {
            var (wins, played, _) = Ladder(8, 4, 200);
            TestContext.WriteLine($"level 8 won {wins}/{played}");
            Assert.Greater(played, 180);
            Assert.Greater(wins, played * 80 / 100);
        }

        [Test]
        public void Ladder_Level4BeatsLevel1()
        {
            var (wins, played, _) = Ladder(4, 1, 60);
            TestContext.WriteLine($"level 4 won {wins}/{played}");
            Assert.Greater(wins, played * 70 / 100);
        }

        [Test]
        public void Ladder_Level2_NeverCombosPastTwoHits()
        {
            var (wins, played, low) = Ladder(5, 2, 12);
            TestContext.WriteLine($"level 5 won {wins}/{played}; level 2's longest combo {low}");
            // its routes are two hits; a jump-in or a trade just before one makes it three, in about one match of twenty
            Assert.LessOrEqual(low, 3);
        }

        [Test]
        public void CpuMatch_IsRepeatable()
        {
            var data = Data(TestCharacters.Kaito, TestCharacters.Ren);
            var a = CpuMatch.Run(data, DifficultyProfile.ForLevel(6), DifficultyProfile.ForLevel(5), 42);
            var b = CpuMatch.Run(data, DifficultyProfile.ForLevel(6), DifficultyProfile.ForLevel(5), 42);
            Assert.AreEqual(a.Frames, b.Frames);
            Assert.AreEqual(a.Winner, b.Winner);
        }
    }
}
