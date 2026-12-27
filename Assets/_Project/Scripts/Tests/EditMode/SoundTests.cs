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
        public void Echo_ARollbackIsNotHeardTwice_QuickHitsAre()
        {
            const double frame = 1.0 / 60.0;
            var echo = new RollbackEcho();
            object punch = "punch", dash = "dash";
            echo.Heard(dash, 0f, 1, 0);
            echo.Heard(punch, 0.1f, 2, 1.0);
            Assert.IsFalse(echo.Is(punch, 0.1f, 1.0 + 4 * frame, out _), "no rollback: the next hit is a real one");
            echo.RolledBack(5 * frame, 1.0 + 4 * frame);
            Assert.IsFalse(echo.Is(punch, -0.3f, 1.0 + 4 * frame, out _), "the other fighter's");
            Assert.IsFalse(echo.Is(dash, 0f, 1.0 + 4 * frame, out _), "long before the frames that ran again");
            Assert.IsTrue(echo.Is(punch, 0.12f, 1.0 + 6 * frame, out int voice), "the same one two frames later");
            Assert.AreEqual(2, voice);
            Assert.IsFalse(echo.Is(punch, 0.12f, 1.0 + 7 * frame, out _), "one echo each, so the next hit is heard");
            echo.RolledBack(5 * frame, 1.0 + 7 * frame);
            Assert.IsTrue(echo.Is(punch, 0.1f, 1.0 + 7 * frame, out _), "rolled back again");
            echo.RolledBack(5 * frame, 1.0 + 7 * frame);
            Assert.IsFalse(echo.Is(punch, 0.1f, 1.0 + 30 * frame, out _), "long after it");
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
        public void Stems_OfATuneHaveTheSameLength([Values("Menu", "Fight")] string tune)
        {
            var lengths = Bank(SoundArea.Music).entries.Where(e => e.id.StartsWith(tune + "_")).Select(e => e.clips[0].samples).ToList();
            Assert.Greater(lengths.Count, 1);
            Assert.AreEqual(1, lengths.Distinct().Count(), "they would drift apart");
        }
    }
}
