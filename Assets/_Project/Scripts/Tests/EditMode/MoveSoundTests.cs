using System;
using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Sound;
using NUnit.Framework;
using UnityEngine;
using AiStep = ConceptHaus.Fighting.AI.Step;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Fights are run as in the game, and what <see cref="MoveSounds"/> asks for is written down instead of played.</summary>
    public class MoveSoundTests
    {
        struct Note
        {
            public int Tick;
            public string Id;
            public float Volume, Skip, Pitch;
            public override string ToString() => $"{Tick} {Id} {Volume:0.000} {Skip:0.000}";
        }

        sealed class Listener : MoveSounds.IOut
        {
            public readonly List<Note> Notes = new List<Note>();
            public int Tick;
            public SoundHandle Play(string id, float volume, Vector3 at, float skip, float pitch)
            {
                Notes.Add(new Note { Tick = Tick, Id = id, Volume = volume, Skip = skip, Pitch = pitch });
                return default;
            }
        }

        /// <summary>A fight with its ears on: every tick is a picture.</summary>
        sealed class Stage
        {
            public readonly SimData Data;
            public readonly Listener Out = new Listener();
            public GameState State;
            readonly MoveSounds _sounds;
            readonly SimEvents _events = new SimEvents();
            readonly HashSet<long> _heard = new HashSet<long>();
            readonly FighterState[] _before = new FighterState[2];
            readonly KneelSound _kneel;
            /// <summary>What <see cref="KneelSound"/> plays in the same fight, as MatchRunner has it, with the side it comes from.</summary>
            public readonly List<(int Tick, string Id, float X)> Kneel = new List<(int, string, float)>();

            public Stage(string p1, string p2, int cm = 100)
            {
                Data = new SimData(RulesTable.CreateDefault(), TestCharacters.ByName(p1), TestCharacters.ByName(p2));
                State = GameState.CreateFighting(Data.Rules);
                State.P1.X = -Units.Cm(cm) / 2; State.P2.X = Units.Cm(cm) / 2;
                State.P1.Super = State.P2.Super = Data.Rules.Config.SuperBar * Data.Rules.Config.SuperBars;
                _sounds = new MoveSounds(Out, () => Data);
                _kneel = new KneelSound(new SoundMemory().First, (id, volume, at) => { Kneel.Add((State.Frame, id, at.x)); return default; });
            }

            public void Tick(InputFrame a, InputFrame b)
            {
                _events.Clear();
                Simulation.Step(ref State, a, b, Data, _events);
                Show();
            }

            /// <summary>The state as it is now, with the events of the last tick that were not heard yet, like EventPlayer.</summary>
            void Show()
            {
                Out.Tick = State.Frame;
                if (State.Round.Finisher != FinisherId.None) return; // the film has the picture and the sound to itself
                _kneel.Picture(State, Vector3.left, Vector3.right);
                for (int i = 0; i < _events.Count; i++)
                {
                    var e = _events[i];
                    if (_heard.Add(SoundMemory.Key(e))) _sounds.Heard(e, Data.Character(e.Player).Name, null, 0, Vector3.zero, State);
                }
                _sounds.Picture(State, _before, null, null);
                _before[0] = State.P1; _before[1] = State.P2;
            }

            public string Move(int player) => (player == 0 ? State.P1 : State.P2) is { InMove: true } f ? Data.Character(player).Moves[f.MoveIndex].Id : null;
            public IEnumerable<string> Ids => Out.Notes.Select(n => n.Id);
        }

        static IEnumerable<TestCaseData> EveryMove() =>
            from name in new[] { "Kaito", "Ren" } from m in TestCharacters.ByName(name).Moves select new TestCaseData(name, m.Id);

        /// <summary>Runs the move with pad inputs and gives the tick of every picture on which it is out, by its own frame.</summary>
        static Stage Perform(string name, string id, int cm, Func<Stage, InputFrame> guard, out Dictionary<int, int> tickOf, int ticks = 170, Action<Stage> set = null)
        {
            var s = new Stage(name, name == "Kaito" ? "Ren" : "Kaito", cm);
            set?.Invoke(s);
            if (id == "CA") s.State.P1.Health = s.Data.Rules.Config.CriticalArtHealth;
            var info = new ActionLibrary(s.Data.P1, s.Data.Rules.Config).Find(id);
            Assert.IsNotNull(info, id);
            var hands = new InputScript();
            hands.Begin(new[] { id.StartsWith("j.") ? AiStep.JumpIn(info) : AiStep.Press(info) }, 1, 0);
            tickOf = new Dictionary<int, int>();
            uint rng = 1;
            for (int i = 0; i < ticks; i++)
            {
                s.Tick(hands.Next(s.State.P1, s.State.P2, s.Data.P1, s.Data.Rules.Config, ref rng, 0), guard(s));
                if (s.Move(0) == id && !tickOf.ContainsKey(s.State.P1.ActionFrame)) tickOf[s.State.P1.ActionFrame] = s.State.Frame;
            }
            Assert.IsNotEmpty(tickOf, "the move never came out");
            return s;
        }

        static InputFrame Stand(Stage s) => default;
        static InputFrame Guard(Stage s) => InputFrame.FromNumpad(4, s.State.P2.Facing);
        static InputFrame LowGuard(Stage s) => InputFrame.FromNumpad(1, s.State.P2.Facing);

        // ---- swings

        [TestCaseSource(nameof(EveryMove))]
        public void Swing_IsLoudestOnTheFirstFrameThatStrikes(string name, string id)
        {
            var s = Perform(name, id, 420, Stand, out var tickOf);
            var m = s.Data.P1.Moves.First(x => x.Id == id);
            string swing = MoveSounds.SwingOf(m, out int peak);
            var heard = s.Out.Notes.Where(n => n.Id == (swing ?? "Rise")).ToList();
            Assert.AreEqual(1, heard.Count, "swings heard");
            float loudest = heard[0].Tick + (swing == null ? 0f : peak - heard[0].Skip * 60f);
            Assert.AreEqual(tickOf[MoveSounds.StrikesAt(m)], loudest, 1.01f);
        }

        [Test]
        public void Swing_IsSilentWhenTheMoveIsStoppedBefore_AndDoesNotComeLater()
        {
            var s = new Stage("Kaito", "Ren");
            var sounds = new MoveSounds(s.Out, () => s.Data);
            int row = s.Data.P1.IndexOf("5HK");
            var before = new FighterState[2];
            s.State.P1.Action = (short)((int)ActionId.FirstMove + row);
            s.State.P1.ActionFrame = 1;
            sounds.Heard(new SimEvent { Type = SimEventType.MoveStart, Frame = 1, Value = row }, "Kaito", "5HK", 2, Vector3.zero, s.State);
            sounds.Picture(s.State, before, null, null);
            for (int i = 1; i < 60; i++)
            {
                s.State.Frame++;
                s.State.P1.Action = (short)(i < 30 ? ActionId.Hitstun : ActionId.Stand);
                s.State.P1.ActionFrame = (short)(1 + i % 30);
                sounds.Picture(s.State, before, null, null);
            }
            CollectionAssert.IsEmpty(s.Ids);
        }

        // ---- what lands

        [TestCase("5LP", "HitLight")]
        [TestCase("5MP", "HitMediumBody")]
        [TestCase("5HP", "HitHeavyHead")]
        [TestCase("2HK", "HitHeavyBody")]
        [TestCase("214HK", "HitSpecial")]
        [TestCase("623HP", "HitSpecial")]
        [TestCase("DI", "HitSpecial")]
        [TestCase("Throw", "Grab")]
        public void Hit_SoundsAsHardAsItIs_OnItsVeryFrame(string id, string expected)
        {
            var s = Perform("Kaito", id, 88, Stand, out _);
            var notes = s.Out.Notes.Where(n => n.Id.StartsWith("Hit") || n.Id == "Grab").ToList();
            Assert.AreEqual(1, notes.Count, string.Join(", ", notes));
            Assert.AreEqual(expected, notes[0].Id);
        }

        [TestCase("5LP", "BlockLight")]
        [TestCase("5MP", "BlockMedium")]
        [TestCase("5HP", "BlockHeavy")]
        [TestCase("DI", "BlockHeavy")]
        public void Block_SoundsAsHardAsItIs(string id, string expected)
        {
            var s = Perform("Kaito", id, 88, Guard, out _);
            CollectionAssert.AreEqual(new[] { expected }, s.Ids.Where(n => n.StartsWith("Block") || n.StartsWith("Hit")).ToArray());
        }

        [Test]
        public void Strengths_AllHaveASoundOfTheirOwnSize()
        {
            foreach (HitStrength strength in Enum.GetValues(typeof(HitStrength)))
            {
                foreach (bool head in new[] { true, false }) CollectionAssert.Contains(Known, MoveSounds.HitId(strength, head));
                CollectionAssert.Contains(Known, MoveSounds.BlockId(strength));
            }
            Assert.AreEqual("HitMediumHead", MoveSounds.HitId(HitStrength.Medium, true));
            Assert.AreEqual("HitHeavyBody", MoveSounds.HitId(HitStrength.SpecialLight, false));
        }

        [TestCase("Kaito", "SA3")]
        [TestCase("Ren", "SA3")]
        public void Super_ThreeQuickOnesAndOneThatEndsIt(string name, string id)
        {
            var s = Perform(name, id, 95, Stand, out _, 260);
            CollectionAssert.AreEqual(new[] { "HitRapid", "HitRapid", "HitRapid", "HitFinish" }, s.Ids.Where(n => n.StartsWith("Hit")).ToArray());
            Assert.AreEqual(1, s.Ids.Count(n => n == name + "Shout"));
        }

        [Test]
        public void Ball_IsQuieterThanAFist_AndIsShoutedAsItLeaves()
        {
            var s = Perform("Ren", "236HP", 300, Stand, out var tickOf);
            var hit = s.Out.Notes.Single(n => n.Id.StartsWith("Hit"));
            Assert.AreEqual("HitMediumBody", hit.Id);
            Assert.Less(hit.Volume, GameSound.Db(-2.9f));
            int leaves = s.Data.P1.Moves.First(m => m.Id == "236HP").Projectile.SpawnFrame;
            Assert.AreEqual(tickOf[leaves], s.Out.Notes.Single(n => n.Id == "RenShout").Tick);
        }

        // ---- floors and voices

        [Test]
        public void Throw_GrabsAndSlamsInTheFrameOfThePause()
        {
            var s = Perform("Kaito", "Throw", 75, Stand, out _, 90);
            var slam = s.Out.Notes.Single(n => n.Id == "SlamFloor");
            var again = Perform("Kaito", "Throw", 75, Stand, out _, 0 + slam.Tick);
            Assert.AreEqual(s.Data.Rules.Config.PauseThrow, again.State.P2.Hitstop, 1, "the pause of the throw has just begun");
            Assert.AreEqual(ActionId.Knockdown, again.State.P2.ActionId);
            CollectionAssert.DoesNotContain(s.Ids, "FallFloor");
        }

        /// <summary>The pause and the slow motion hold the frame of the slam for a long time.</summary>
        [Test]
        public void Throw_ThatEndsTheRoundSlamsOnce()
        {
            var s = Perform("Kaito", "Throw", 75, Stand, out _, 200, st => st.State.P2.Health = 1);
            Assert.AreEqual(1, s.Ids.Count(n => n == "SlamFloor"));
            Assert.AreEqual(1, s.Ids.Count(n => n == "RenKo"));
        }

        [TestCase("2HK")]
        [TestCase("214HK")]
        [TestCase("623HP")]
        public void Fall_IsHeardOnceAndAfterTheBlow(string id)
        {
            var s = Perform("Kaito", id, 88, Stand, out _, 240);
            var floor = s.Out.Notes.Single(n => n.Id == "FallFloor");
            Assert.Greater(floor.Tick, s.Out.Notes.First(n => n.Id.StartsWith("Hit")).Tick + 8);
            Assert.AreEqual(1, s.Ids.Count(n => n == "Cloth"), "one getup");
        }

        /// <summary>The knee, the breath and the fall on the face are heard from the finishers.</summary>
        [TestCase("5HP", "HitFinish")]
        [TestCase("623HP", "HitFinish")]
        [TestCase("Throw", "SlamFloor")]
        public void Knockout_ThatDecidesTheMatchIsSilentFromTheKneeOn(string id, string blow)
        {
            int knee = 0, face = 0, winnerLands = 0;
            var s = Perform("Kaito", id, 75, st =>
            {
                if (st.State.P1.Airborne) winnerLands = st.State.Frame + 1;
                if (knee == 0 && st.State.P2.ActionId == ActionId.Dazed) knee = st.State.Frame;
                if (face == 0 && st.State.P2.ActionId == ActionId.KO && st.State.P2.HitZone == HitZone.Slumped) face = st.State.Frame;
                return default;
            }, out _, 1100, st => { st.State.Round.P1Wins = 1; st.State.P2.Health = 1; });
            Assert.Greater(knee, 0, "went down on the knee");
            Assert.Greater(face, knee + FinishWindow(s), "and fell on the face, as nothing was entered");
            Assert.AreEqual(1, s.Ids.Count(n => n == blow), "the blow is still heard");
            Assert.AreEqual(1, s.Ids.Count(n => n == "RenKo"), "and the voice");
            CollectionAssert.IsEmpty(s.Out.Notes.Where(n => n.Tick >= knee && !(n.Id == "Land" && n.Tick == winnerLands)).Select(n => n.ToString()));
        }

        /// <summary>Both listen to the same end of a match: whatever the beaten one does is told by one of them, and once.</summary>
        [Test]
        public void Knockout_NothingIsToldByTheMovesAndTheFinishersAtOnce([Values("5HP", "2HK", "623HP", "Throw")] string id, [Values(0, 4)] int back)
        {
            var s = Perform("Kaito", id, 75, Stand, out _, 60, st => { st.State.Round.P1Wins = 1; st.State.P2.Health = 1; });
            int knee = 0, face = 0;
            var states = new List<GameState>();
            for (int i = 0; i < 1100; i++)
            {
                states.Add(s.State);
                s.Tick(default, default);
                if (knee == 0 && s.State.P2.ActionId == ActionId.Dazed) knee = s.State.Frame;
                if (face == 0 && s.State.P2.ActionId == ActionId.KO && s.State.P2.HitZone == HitZone.Slumped) face = s.State.Frame;
                if (back == 0 || i % 11 != 10) continue;
                s.State = states[i - back + 1];
                for (int n = 0; n < back; n++) s.Tick(default, default);
            }
            Assert.Greater(knee, 0, "went down on the knee");
            Assert.Greater(face, knee, "and fell on the face");

            foreach (string once in new[] { "KneeGive", "KneeDrop", "BodyFall" }) Assert.AreEqual(1, s.Kneel.Count(n => n.Id == once), once);
            Assert.IsTrue(s.Kneel.Any(n => n.Id == "BreathHard"), "he fights for air");
            CollectionAssert.IsEmpty(s.Kneel.Where(n => n.X > 0f && n.Tick < knee), "the finishers wait for the knee");
            var fromTheMoves = new[] { "Knees", "Knee", "FallFloor", "SlamFloor", "Cloth", "Step", "RenKo", "RenHurtLight", "RenHurtHeavy" };
            CollectionAssert.IsEmpty(s.Out.Notes.Where(n => n.Tick >= knee && fromTheMoves.Contains(n.Id)).Select(n => n.ToString()), "the moves are done with him");
            Assert.AreEqual(1, s.Ids.Count(n => n == "RenKo"));
            Assert.LessOrEqual(s.Ids.Count(n => n == "FallFloor" || n == "SlamFloor"), 1, "one fall before the knee at most");
        }

        /// <summary>A whole K.O. with its hit pause and slow motion, won from either side, with the command entered or not: one start of each sound.</summary>
        [Test]
        public void Knockout_EverySoundOfTheKneeStartsOnce([Values("Kaito", "Ren")] string winner, [Values(false, true)] bool second, [Values(false, true)] bool finisher)
        {
            string loser = winner == "Kaito" ? "Ren" : "Kaito";
            var s = new Stage(second ? loser : winner, second ? winner : loser, 75);
            if (second) { s.State.Round.P2Wins = 1; s.State.P1.Health = 1; } else { s.State.Round.P1Wins = 1; s.State.P2.Health = 1; }
            var def = Finishers.All.First(d => d.Character == winner);
            int knee = 0, fall = 0, entered = 0, waited = 0;
            for (int i = 0; i < 1100; i++)
            {
                var pad = i == 5 ? new InputFrame(InputBits.HP) : default;
                if (finisher && s.State.Round.Phase == RoundPhase.Finish) pad = Finishers.Entry(def, entered++, (second ? s.State.P2 : s.State.P1).Facing);
                int was = (second ? s.State.P1 : s.State.P2).ActionFrame;
                s.Tick(second ? default : pad, second ? pad : default);
                var beaten = second ? s.State.P1 : s.State.P2;
                if (beaten.ActionId == ActionId.Dazed)
                {
                    if (knee == 0) knee = s.State.Frame;
                    else if (beaten.ActionFrame == was) waited++;
                }
                if (fall == 0 && beaten.ActionId == ActionId.KO && beaten.HitZone == HitZone.Slumped) fall = s.State.Frame;
            }
            Assert.Greater(knee, 0, "went down on the knee");
            Assert.Greater(waited, 5, "the slow motion of the blow reaches into the kneeling, or this shows nothing");
            Assert.AreEqual(finisher ? def.Id : FinisherId.None, s.State.Round.Finisher);
            float side = second ? -1f : 1f;
            Assert.AreEqual(1, s.Kneel.Count(n => n.Id == "KneeGive"));
            Assert.AreEqual(1, s.Kneel.Count(n => n.Id == "KneeDrop"));
            Assert.AreEqual(finisher ? 0 : 1, s.Kneel.Count(n => n.Id == "BodyFall"));
            Assert.IsTrue(s.Kneel.All(n => n.X == (n.Id == "BreathCalm" ? -side : side)), "each at the one it belongs to");
            // a breath each time the chest goes round, the first after the fall comes a whole breath later
            Apart("BreathHard", KneelSound.BreathFrames - 1);
            Apart("BreathCalm", (int)(KneelSound.BreathFrames / View.FighterAnimator.WinnerPace) - 12);
            if (!finisher) Assert.AreEqual(3, s.Kneel.Count(n => n.Id == "BreathHard" && n.Tick >= fall));

            void Apart(string id, int frames)
            {
                var ticks = s.Kneel.Where(n => n.Id == id).Select(n => n.Tick).ToArray();
                Assert.Greater(ticks.Length, 0, id);
                for (int i = 1; i < ticks.Length; i++) Assert.GreaterOrEqual(ticks[i] - ticks[i - 1], frames, id + " " + string.Join(" ", ticks));
            }
        }

        /// <summary>A round that does not decide the match has no knee: the fall is told by the moves alone.</summary>
        [Test]
        public void Knockout_OfAnOrdinaryRoundIsLeftToTheMoves([Values("5HP", "2HK")] string id)
        {
            var s = Perform("Kaito", id, 75, Stand, out _, 200, st => st.State.P2.Health = 1);
            Assert.AreEqual(1, s.Ids.Count(n => n == "FallFloor"));
            CollectionAssert.IsEmpty(s.Kneel.Where(n => n.Id != "BreathCalm").Select(n => n.Id));
        }

        static int FinishWindow(Stage s) => s.Data.Rules.Config.FinishWindowFrames;

        [TestCase(HitZone.Slumped, 0)]
        [TestCase(HitZone.Head, 1)]
        public void Knockout_FallsAreHeardButTheOneOnTheFace(HitZone zone, int falls)
        {
            var s = new Stage("Kaito", "Ren");
            var sounds = new MoveSounds(s.Out, () => s.Data);
            var before = new FighterState[2];
            s.State.P2.Action = (short)ActionId.KO;
            s.State.P2.HitZone = zone;
            sounds.Heard(new SimEvent { Type = SimEventType.Land, Player = 1, Frame = s.State.Frame }, "Ren", null, 0, Vector3.zero, s.State);
            for (int i = 0; i < 30; i++) { s.State.Frame++; s.State.P2.ActionFrame++; sounds.Picture(s.State, before, null, null); }
            CollectionAssert.AreEqual(Enumerable.Repeat("FallFloor", falls), s.Ids);
        }

        [Test]
        public void Voice_OfTheOneWhoIsHitWaitsForTheBlow()
        {
            var s = Perform("Kaito", "5HP", 88, Stand, out _);
            int blow = s.Out.Notes.Single(n => n.Id.StartsWith("Hit")).Tick, voice = s.Out.Notes.Single(n => n.Id == "RenHurtHeavy").Tick;
            Assert.That(voice - blow, Is.InRange(4, 6));
        }

        [Test]
        public void Voices_AreLowerForTheSecondOfTwoAlike()
        {
            var s = Fight("Ren", "Ren", 5, 5000, 0);
            foreach (var n in s.Out.Notes) Assert.That(n.Pitch, Is.EqualTo(1f).Or.EqualTo(0.94f));
            Assert.IsTrue(s.Out.Notes.Any(n => n.Pitch < 1f && n.Id.StartsWith("Ren")));
            Assert.IsFalse(Fight("Kaito", "Ren", 5, 5000, 0).Out.Notes.Any(n => n.Pitch < 1f));
        }

        // ---- whole fights

        /// <summary>Two players who press at random. Every so often the last frames are taken back and run again, as online.</summary>
        static Stage Fight(string p1, string p2, uint seed, int ticks, int back)
        {
            var s = new Stage(p1, p2);
            var states = new GameState[ticks + 1];
            var pads = new (InputFrame, InputFrame)[ticks];
            InputFrame a = default, b = default;
            for (int i = 0; i < ticks; i++)
            {
                if (SimRng.Range(ref seed, 5) == 0) a = InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & 0x3FF));
                if (SimRng.Range(ref seed, 5) == 0) b = InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & 0x3FF));
                pads[i] = (a, b);
                states[i] = s.State;
                s.Tick(a, b);
                if (back == 0 || i % 11 != 10) continue;
                s.State = states[i - back + 1];
                for (int n = i - back + 1; n <= i; n++) s.Tick(pads[n].Item1, pads[n].Item2);
            }
            return s;
        }

        [Test]
        public void Rollback_PlaysNothingTwiceAndLeavesNothingOut([Values(1u, 2u, 3u)] uint seed, [Values(1, 4, 7)] int back)
        {
            var straight = Fight("Kaito", "Ren", seed, 3000, 0).Out.Notes.Select(n => n.ToString()).ToArray();
            Assert.Greater(straight.Length, 60);
            CollectionAssert.AreEqual(straight, Fight("Kaito", "Ren", seed, 3000, back).Out.Notes.Select(n => n.ToString()).ToArray());
        }

        [Test]
        public void Listening_LeavesTheFightAsItIs()
        {
            var s = Fight("Kaito", "Ren", 9, 3000, 0);
            uint seed = 9;
            var alone = new Stage("Kaito", "Ren").State;
            var events = new SimEvents();
            InputFrame a = default, b = default;
            for (int i = 0; i < 3000; i++)
            {
                if (SimRng.Range(ref seed, 5) == 0) a = InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & 0x3FF));
                if (SimRng.Range(ref seed, 5) == 0) b = InputFrame.Clean((InputBits)(SimRng.Next(ref seed) & 0x3FF));
                events.Clear();
                Simulation.Step(ref alone, a, b, s.Data, events);
            }
            Assert.AreEqual(GameState.Hash(ref alone), GameState.Hash(ref s.State));
        }

        // ---- steps

        [Test]
        public void Step_IsHeardOncePerFootThatComesDown()
        {
            var foot = new MoveSounds.StepFinder();
            int steps = 0;
            for (int i = 0; i < 120; i++) if (foot.Plants(0.08f + Mathf.Max(0f, 0.12f * Mathf.Sin(i * Mathf.PI / 15f)))) steps++;
            Assert.AreEqual(4, steps);
        }

        // ---- the bank

        static readonly string[] Known = new[]
        {
            "HitLight", "HitMediumHead", "HitMediumBody", "HitHeavyHead", "HitHeavyBody", "HitSpecial", "HitRapid", "HitFinish",
            "BlockLight", "BlockMedium", "BlockHeavy", "Grab", "Break", "SlamFloor", "FallFloor", "Knees", "Wall", "Knee", "Land", "Jump", "Dash", "Step", "Cloth",
            "SwingPunchLight", "SwingPunchMedium", "SwingPunchHeavy", "SwingKickLight", "SwingKickMedium", "SwingKickHeavy", "Spin", "Rise",
        }.Concat(new[] { "Kaito", "Ren" }.SelectMany(n => new[] { "EffortLight", "EffortHeavy", "Shout", "HurtLight", "HurtHeavy", "Ko" }.Select(v => n + v))).ToArray();

        [Test]
        public void Bank_HasEverySoundThatIsAskedFor_AndNoOther() =>
            CollectionAssert.AreEquivalent(Known, Resources.Load<SoundBank>("Sound/Moves").entries.Select(e => e.id));

        [Test]
        public void Fights_AskOnlyForWhatIsKnown() =>
            CollectionAssert.IsSubsetOf(Fight("Kaito", "Ren", 4, 6000, 0).Ids.Distinct(), Known);
    }
}
