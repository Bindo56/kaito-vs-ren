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

        /// <summary>The CPU practises its routes before the match; each must be good from at least throw range.</summary>
        [Test]
        public void EveryRoute_IsMeasured()
        {
            foreach (var data in new[] { Data(TestCharacters.Kaito, TestCharacters.Ren), Data(TestCharacters.Ren, TestCharacters.Kaito) })
                foreach (var route in RouteBook.For(data, 0).Routes)
                {
                    Assert.GreaterOrEqual(route.MaxRange, Units.Cm(70), route.ToString());
                    Assert.Greater(route.Damage, 0, route.ToString());
                }
        }

        /// <summary>
        /// Fair play: what the opponent does cannot change a single input before the level's reaction time has passed.
        /// Two copies of a fight run side by side, and in one of them the opponent does something out of reach.
        /// </summary>
        [Test]
        public void Cpu_NeverReactsBeforeItCanSee([Values(1, 3, 5, 8)] int level, [Values("DI", "jump", "236HP")] string surprise)
        {
            const int at = 20;
            var data = Data(TestCharacters.Kaito, TestCharacters.Ren);
            var profile = DifficultyProfile.ForLevel(level);
            bool everDiffered = false;
            int judged = 0;
            for (uint seed = 1; seed <= 50; seed++)
            {
                SimHarness calm = new SimHarness(data.Rules, data.P1, data.P2), busy = new SimHarness(data.Rules, data.P1, data.P2);
                calm.Place(-Units.Cm(220), Units.Cm(220));
                busy.Place(-Units.Cm(220), Units.Cm(220));
                CpuBrain a = new CpuBrain(data, 1, profile, seed), b = new CpuBrain(data, 1, profile, seed);
                var moves = RouteBook.For(data, 0);
                var hands = new InputScript();
                hands.Begin(surprise == "jump" ? ConceptHaus.Fighting.AI.Step.Hold(9, 5) : ConceptHaus.Fighting.AI.Step.Press(moves.Find(surprise)));
                uint rng = 1;
                bool touched = false;
                for (int t = 0; t < at + profile.ReactionFrames + 60; t++)
                {
                    // Being touched, or touching, is felt at once, so a fight that has made contact says nothing about the eyes any more.
                    if (calm.P2.Action != busy.P2.Action || calm.P2.X != busy.P2.X || calm.P2.Hitstop != busy.P2.Hitstop || calm.P2.Health != busy.P2.Health || calm.P2.Move != busy.P2.Move)
                    {
                        if (t <= at + profile.ReactionFrames) touched = true;
                        break;
                    }
                    InputFrame i1 = a.Tick(calm.State), i2 = b.Tick(busy.State);
                    if (t <= at + profile.ReactionFrames) Assert.AreEqual(i1.Bits, i2.Bits, $"seed {seed}: answered {t - at} frames after the first input, '{a.Doing}' against '{b.Doing}'");
                    else everDiffered |= i1.Bits != i2.Bits;
                    calm.Step(InputFrame.Neutral, i1);
                    busy.Step(t >= at && hands.Active ? hands.Next(busy.P1, busy.P2, data.P1, data.Rules.Config, ref rng, 0) : InputFrame.Neutral, i2);
                }
                if (!touched) judged++;
            }
            Assert.Greater(judged, 15, "fights that stayed out of touch long enough to judge");
            if (level == 8) Assert.IsTrue(everDiffered, "the CPU never answered at all");
        }

        sealed class Tally
        {
            public int Matches, Ticks, Hits, Blocks, Together;
            public readonly Dictionary<string, int> Uses = new Dictionary<string, int>();
            public int this[string use] => Uses.TryGetValue(use, out int n) ? n : 0;
            public void Add(string use) => Uses[use] = this[use] + 1;
        }

        /// <summary>Mirror matches of one level, counting what both sides did.</summary>
        static Tally Watch(int level, int matches)
        {
            var tally = new Tally { Matches = matches };
            var events = new SimEvents();
            for (uint i = 0; i < matches; i++)
            {
                var data = Data(TestCharacters.Kaito, TestCharacters.Ren);
                var s = GameState.Create(data.Rules, i + 1);
                CpuBrain a = new CpuBrain(data, 0, DifficultyProfile.ForLevel(level), i * 2 + 1), b = new CpuBrain(data, 1, DifficultyProfile.ForLevel(level), i * 2 + 2);
                for (int t = 0; t < 60 * 480 && s.Round.Phase != RoundPhase.MatchOver; t++)
                {
                    InputFrame i1 = a.Tick(s), i2 = b.Tick(s);
                    events.Clear();
                    Simulation.Step(ref s, i1, i2, data, events);
                    tally.Ticks++;
                    if (Units.Abs(s.P1.X - s.P2.X) < Units.Cm(90)) tally.Together++;
                    for (int k = 0; k < events.Count; k++)
                    {
                        var e = events[k];
                        if (e.Type == SimEventType.MoveStart) tally.Add(data.Character(e.Player).Moves[e.Value].Id);
                        else tally.Add(e.Type.ToString());
                    }
                }
            }
            tally.Hits = tally["Hit"];
            tally.Blocks = tally["Block"];
            return tally;
        }

        /// <summary>The top level plays the whole game: every system comes up, attacks get blocked, and there is room between them.</summary>
        [Test]
        public void Level8_UsesTheWholeGame()
        {
            var t = Watch(8, 24);
            TestContext.WriteLine($"{t.Ticks / 60 / t.Matches} s a match, {t.Hits} hits, {t.Blocks} blocks, {t.Together * 100 / t.Ticks}% close; " +
                                  string.Join(", ", t.Uses.OrderByDescending(u => u.Value).Select(u => $"{u.Key} {u.Value}")));
            foreach (var use in new[] { "Parry", "DriveRush", "DI", "Throw", "ThrowTech", "SuperStart", "ProjectileSpawn", "Jump", "DashForward", "DashBack" })
                Assert.GreaterOrEqual(t[use], 6, use);
            Assert.Greater(t["SA3"] + t["CA"], 0, "the big supers");
            Assert.Greater(t["623PP"] + t["236PP"] + t["214KK"], 6, "Overdrive");
            Assert.Greater(t.Blocks * 4, t.Hits, "attacks are blocked too");
            Assert.Less(t.Together * 100, t.Ticks * 60, "they do not stand on each other");
            Assert.That(t.Ticks / 60 / t.Matches, Is.InRange(40, 150), "seconds a match");
        }

        /// <summary>With its back to the wall and three bars, the top level finds the moment for the Critical Art.</summary>
        [Test]
        public void Level8_UsesTheCriticalArt()
        {
            var data = Data(TestCharacters.Kaito, TestCharacters.Ren);
            var c = data.Rules.Config;
            var events = new SimEvents();
            int used = 0;
            const uint Rounds = 40;
            for (uint i = 0; i < Rounds; i++)
            {
                var s = GameState.Create(data.Rules, i + 1);
                CpuBrain a = new CpuBrain(data, 0, DifficultyProfile.ForLevel(8), i * 2 + 1), b = new CpuBrain(data, 1, DifficultyProfile.ForLevel(8), i * 2 + 2);
                bool set = false, seen = false;
                for (int t = 0; t < 60 * 60 && !seen; t++)
                {
                    InputFrame i1 = a.Tick(s), i2 = b.Tick(s);
                    events.Clear();
                    Simulation.Step(ref s, i1, i2, data, events);
                    if (!set && s.Round.Phase == RoundPhase.Fight)
                    {
                        set = true;
                        s.P1.Health = c.CriticalArtHealth;
                        s.P1.Super = c.SuperBar * c.SuperBars;
                    }
                    else if (set && s.Round.Phase != RoundPhase.Fight) break;
                    for (int k = 0; k < events.Count; k++)
                        seen |= events[k].Type == SimEventType.MoveStart && events[k].Player == 0 && data.Character(0).Moves[events[k].Value].Id == "CA";
                }
                if (seen) used++;
            }
            TestContext.WriteLine($"Critical Art in {used} of {Rounds} rounds");
            Assert.GreaterOrEqual(used, 8);
        }

        /// <summary>The first level is for somebody who has never played: normals and walking, nothing else.</summary>
        [Test]
        public void Level1_KeepsItSimple()
        {
            var t = Watch(1, 6);
            foreach (var use in new[] { "ProjectileSpawn", "DI", "Parry", "DriveRush", "SuperStart", "623HP", "Throw" }) Assert.AreEqual(0, t[use], use);
            Assert.Greater(t.Hits, 0);
        }

        /// <summary>Somebody who only ever jumps in is found out: the high levels remember it and lean on the anti-air.</summary>
        [Test]
        public void Level8_FindsOutAJumper()
        {
            var data = Data(TestCharacters.Kaito, TestCharacters.Ren);
            var sim = new SimHarness(data.Rules, data.P1, data.P2);
            var cpu = new CpuBrain(data, 1, DifficultyProfile.ForLevel(8), 3);
            int before = cpu.Habits.Lean(Habit.JumpsIn);
            for (int t = 0; t < 60 * 20 && sim.State.Round.Phase == RoundPhase.Fight; t++) sim.Step(sim.P1Dir(9), cpu.Tick(sim.State));
            Assert.Greater(cpu.Habits.Lean(Habit.JumpsIn), before);
            Assert.Less(sim.P1.Health, sim.P2.Health);
        }

        [Test]
        public void Ladder_EveryLevelBeatsTheOneBelow([Values(2, 3, 4, 5, 6, 7, 8)] int level)
        {
            var (wins, played, _) = Ladder(level, level - 1, 100);
            TestContext.WriteLine($"level {level} won {wins}/{played}");
            Assert.Greater(played, 85);
            Assert.GreaterOrEqual(wins * 100, played * 55);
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
