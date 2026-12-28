using System;
using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Editor.Sound;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Sound;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace ConceptHaus.Fighting.Tests
{
    public class SoundTests
    {
        static IEnumerable<SoundArea> Areas => (SoundArea[])Enum.GetValues(typeof(SoundArea));
        static SoundBank Bank(SoundArea area) => Resources.Load<SoundBank>("Sound/" + area);

        // ---- the banks

        [Test]
        public void Bank_MatchesItsSheetAndClips([ValueSource(nameof(Areas))] SoundArea area)
        {
            var bank = Bank(area);
            Assert.IsNotNull(bank, "run Concept Haus > Sound > Build Banks");
            foreach (var e in bank.entries)
            {
                Assert.IsNotEmpty(e.clips, e.id);
                foreach (var c in e.clips) Assert.IsNotNull(c, e.id);
            }
            var ids = bank.entries.Select(e => e.id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.IsSubsetOf(SoundBankBuilder.Sheet(area).Select(r => r.Id), ids, "the sheet names a sound without a clip");
        }

        [Test]
        public void Mixer_HasAGroupForEveryArea([ValueSource(nameof(Areas))] SoundArea area) =>
            Assert.AreEqual(1, Resources.Load<AudioMixer>("Sound/GameMixer").FindMatchingGroups(area.ToString()).Length);

        [TestCase("Punch_Heavy_12.wav", "Punch_Heavy")]
        [TestCase("Reel_Stop.wav", "Reel_Stop")]
        public void Id_IsTheNameWithoutTheTake(string file, string id) => Assert.AreEqual(id, SoundBankBuilder.IdOf(file));

        // ---- once only

        [Test]
        public void Memory_LetsNothingThroughTwice()
        {
            var m = new SoundMemory(4);
            var hit = new SimEvent { Type = SimEventType.Hit, Player = 1, Frame = 100, Value = 800 };
            Assert.IsTrue(m.First(SoundMemory.Key(hit)));
            Assert.IsFalse(m.First(SoundMemory.Key(hit)), "a rollback plays it again");
            hit.Value = 640;
            Assert.IsFalse(m.First(SoundMemory.Key(hit)), "the same hit after a rollback, with other damage");
            hit.Player = 0;
            Assert.IsTrue(m.First(SoundMemory.Key(hit)), "both hit at once");
            for (int i = 0; i < 4; i++) m.First(SoundMemory.Key(200 + i, 0, 1));
            Assert.IsTrue(m.First(SoundMemory.Key(100, 0, 1)));
            m.Forget();
            Assert.IsTrue(m.First(SoundMemory.Key(203, 0, 1)), "a new match");
        }

        [Test]
        public void Echo_ARollbackIsNotHeardTwice_TheNextHitIs()
        {
            var echo = new RollbackEcho();
            object punch = "punch", dash = "dash";
            echo.Heard(dash, 0f, 1, 40);
            echo.Heard(punch, 0.1f, 2, 100);
            Assert.IsFalse(echo.Is(punch, 0.1f, 101, out _), "no rollback, nothing is held back");
            echo.RolledBack(98);
            Assert.IsFalse(echo.Is(punch, 0.1f, 100 + RollbackEcho.Shift + 1, out _), "the next hit of a super, straight after the rollback");
            Assert.IsFalse(echo.Is(punch, -0.3f, 100, out _), "the other fighter's");
            Assert.IsFalse(echo.Is(dash, 0f, 41, out _), "before the frames that ran again");
            Assert.IsTrue(echo.Is(punch, 0.12f, 102, out int voice), "the same one two frames later");
            Assert.AreEqual(2, voice);
            Assert.IsFalse(echo.Is(punch, 0.12f, 102, out _), "one echo each");
            echo.RolledBack(99);
            Assert.IsTrue(echo.Is(punch, 0.1f, 100, out _), "rolled back again");
        }

        // ---- films

        static (SoundCues cues, List<string> heard) Film(params SoundCues.Cue[] cues)
        {
            var heard = new List<string>();
            return (new SoundCues(SoundArea.Intros, cues, c => { heard.Add(c.Id + (c.Pan < 0f ? "<" : c.Pan > 0f ? ">" : "")); return default; }), heard);
        }

        [Test]
        public void Cues_AreHeardOnceInOrder_AlsoWhenTheClockStepsBack()
        {
            var (cues, heard) = Film(new SoundCues.Cue(1f, "b"), new SoundCues.Cue(0f, "a"), new SoundCues.Cue(1.5f, "c"));
            foreach (float t in new[] { 0f, 0.3f, 0.6f, 0.9f, 1.02f, 0.95f, 1.03f, 1.3f, 1.6f }) cues.Follow(t);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, heard);
        }

        [Test]
        public void Cues_ASkipIsSilent_AndANewBeginningIsNot()
        {
            var (cues, heard) = Film(new SoundCues.Cue(0f, "a"), new SoundCues.Cue(1f, "b"), new SoundCues.Cue(5f, "c"));
            cues.Follow(0f);
            cues.Follow(4.9f);
            cues.Follow(5.01f);
            CollectionAssert.AreEqual(new[] { "a", "c" }, heard);
            cues.Follow(0f);
            Assert.AreEqual(3, heard.Count);
        }

        [Test]
        public void Cues_ABedIsJoinedAfterASkip_AndSidesChangeInTheMirror()
        {
            var (cues, heard) = Film(new SoundCues.Cue(1f, "bed", bed: true), new SoundCues.Cue(4f, "hit", pan: 0.4f));
            cues.Follow(0f, true);
            cues.Follow(3.8f, true);
            cues.Follow(4f, true);
            CollectionAssert.AreEqual(new[] { "bed", "hit<" }, heard);
        }

        // ---- the music

        static void Run(MusicEnergy m, float seconds) { for (float t = 0f; t < seconds; t += 1f / 60f) m.Step(1f / 60f); }

        [Test]
        public void Music_RisesWithABlowAndSinksToItsFloor()
        {
            var m = new MusicEnergy { Floor = 0.12f };
            m.Reset();
            m.Push(FightStir.Push(SimEventType.MoveStart, "SA3", 2));
            m.Push(FightStir.Push(SimEventType.Hit, "SA3", 2));
            Run(m, 1f);
            Assert.Greater(m.Level, 0.6f, "a super is not heard in the music");
            Assert.Greater(GameMusic.FightStem(2, m.Level), 0f);
            Run(m, 20f);
            Assert.AreEqual(0.12f, m.Level, 0.02f);
            Assert.AreEqual(0f, GameMusic.FightStem(1, m.Level));
        }

        [Test]
        public void Music_OneJabDoesNotBringTheBandIn_AComboDoes()
        {
            var m = new MusicEnergy();
            m.Push(FightStir.Push(SimEventType.Hit, "5LP", 0));
            Run(m, 0.5f);
            Assert.AreEqual(0f, GameMusic.FightStem(1, m.Level));
            foreach (var (move, strength) in new[] { ("5MP", 1), ("5HP", 2), ("236HP", 2), ("623HP", 2) })
            {
                m.Push(FightStir.Push(SimEventType.Hit, move, strength));
                Run(m, 0.3f);
            }
            Assert.Greater(GameMusic.FightStem(1, m.Level), 0.5f);
        }

        [Test]
        public void Music_ScrambleKeepsTheTopFree_SuperTakesIt_AndItSinksInAPause()
        {
            var m = new MusicEnergy { Floor = 0.12f };
            m.Reset();
            // half a minute of trading blows: a jab, a heavy and a special every two seconds
            float top = 0f;
            for (int i = 0; i < 15; i++)
                foreach (var (move, strength) in new[] { ("5LP", 0), ("5HP", 2), ("236HP", 2) })
                {
                    m.Push(FightStir.Push(SimEventType.Hit, move, strength));
                    Run(m, 0.66f);
                    top = Mathf.Max(top, m.Level);
                }
            Assert.Less(top, 0.75f, "the music is at its height without a super");
            m.Push(FightStir.Push(SimEventType.SuperStart, "SA3", 0));
            m.Push(FightStir.Push(SimEventType.MoveStart, "SA3", 2));
            Run(m, 1f);
            Assert.Greater(m.Level, top + 0.1f, "a super does not stand out");
            Run(m, 4f);
            Assert.Less(m.Level, 0.35f, "the music does not sink when nothing happens");
        }

        [Test]
        public void Music_MakesRoomAndComesBack()
        {
            var m = new MusicEnergy();
            m.Duck(0.7f, 0.5f);
            Run(m, 0.3f);
            Assert.AreEqual(0.3f, m.Room, 0.02f);
            Run(m, 3f);
            Assert.AreEqual(1f, m.Room, 0.02f);
        }

        [Test]
        public void Music_IsHigherTowardsTheEnd()
        {
            Assert.Less(FightStir.Floor(1f, false, false), FightStir.Floor(0.5f, false, false));
            Assert.Less(FightStir.Floor(0.5f, false, false), FightStir.Floor(0.1f, false, false));
            Assert.Less(FightStir.Floor(0.1f, false, false), FightStir.Floor(0.1f, true, true));
        }

        [Test]
        public void Tunes_OfTheMenusAreThere([Values(GameMusic.Tune.Menu, GameMusic.Tune.Select, GameMusic.Tune.Options)] GameMusic.Tune tune)
        {
            var clip = Bank(SoundArea.Music).Get(GameMusic.ClipOf(tune));
            Assert.IsNotNull(clip);
            Assert.IsTrue(clip.loop);
            Assert.Greater(clip.clips[0].length, 20f);
        }

        [Test]
        public void Buttons_AreHeard([Values("Move", "Select", "Switch", "Back", "Level")] string id) => Assert.IsNotNull(Bank(SoundArea.Menu).Get(id));

        [Test]
        public void Limiter_LeavesTheQuietAloneAndHoldsTheLoudUnderTheCeiling()
        {
            const int channels = 2, block = 1024, blocks = 40;
            var limiter = new Limiter();
            var random = new System.Random(5);
            var before = new List<float>();
            var after = new List<float>();
            for (int b = 0; b < blocks; b++)
            {
                var data = new float[block * channels];
                float loud = b < 10 ? 0.5f : b < 20 ? 2.2f : 0.5f; // some twice as loud as the output can play
                for (int i = 0; i < data.Length; i++) data[i] = loud * (float)(random.NextDouble() * 2.0 - 1.0);
                before.AddRange(data);
                limiter.Process(data, channels);
                after.AddRange(data);
            }
            Assert.LessOrEqual(after.Max(Mathf.Abs), Limiter.Ceiling + 0.002f, "it was down in time, the last clamp is not needed");
            int late = Limiter.Ahead * channels;
            for (int i = 0; i < 9 * block * channels; i++) Assert.AreEqual(before[i], after[i + late], 1e-6f, "quiet sound is changed");
            for (int i = 39 * block * channels; i < before.Count - late; i++) Assert.AreEqual(before[i], after[i + late], 0.01f, "it does not come back up");
        }

        [Test]
        public void EveryRound_HasItsOwnMusicThatGrows([Values(1, 2, 3)] int round)
        {
            for (int stem = 0; stem < 3; stem++) Assert.IsNotNull(Bank(SoundArea.Music).Get(GameMusic.ClipOf(round, stem)), GameMusic.ClipOf(round, stem));
            Assert.Greater(GameMusic.FightStem(0, 1f, round), GameMusic.FightStem(0, 0f, round) * 1.5f);
            Assert.AreEqual(0f, GameMusic.FightStem(1, 0f, round));
            Assert.AreEqual(1f, GameMusic.FightStem(2, 1f, round), 1e-4f);
        }

        [Test]
        public void Rounds_AfterADrawStayOnTheLastMusic()
        {
            Assert.AreEqual(1, GameMusic.MusicOf(0));
            Assert.AreEqual(2, GameMusic.MusicOf(2));
            Assert.AreEqual(3, GameMusic.MusicOf(5));
        }

        [Test]
        public void Stems_OfATuneHaveTheSameLength([Values("Round1", "Round2", "Round3")] string tune)
        {
            var lengths = Bank(SoundArea.Music).entries.Where(e => e.id.StartsWith(tune + "_")).Select(e => e.clips[0].samples).ToList();
            Assert.AreEqual(3, lengths.Count);
            Assert.AreEqual(1, lengths.Distinct().Count(), "they would drift apart");
        }
    }
}
