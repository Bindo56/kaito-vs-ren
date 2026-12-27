using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Sound;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The tables of sounds of the two match entrances.</summary>
    public class IntroSoundTests
    {
        const float Step = 1f / 60f;
        static readonly MatchIntro[] Intros = { MatchIntro.First, MatchIntro.Second };
        static readonly MatchIntro.Music[] Pieces = { MatchIntro.Music.Samurai, MatchIntro.Music.Ninjas, MatchIntro.Music.Taiko };
        static SoundBank Bank => Resources.Load<SoundBank>("Sound/Intros");

        /// <summary>Plays an entrance picture by picture, as the match does, up to a second.</summary>
        static List<SoundCues.Cue> Play(SoundCues.Cue[] table, float until, bool mirror = false)
        {
            var heard = new List<SoundCues.Cue>();
            var cues = new SoundCues(SoundArea.Intros, table, c => { heard.Add(c); return default; });
            for (float t = Step; t < until + Step; t += Step) cues.Follow(t, mirror);
            return heard;
        }

        [Test]
        public void EverySound_HasAClip([ValueSource(nameof(Intros))] MatchIntro intro)
        {
            Assert.IsNotEmpty(intro.Sounds);
            var bank = Bank;
            foreach (var c in intro.Sounds) Assert.IsNotNull(bank.Get(c.Id), $"no clip for {c.Id} in the bank");
        }

        [Test]
        public void EveryClip_IsUsed()
        {
            var used = Intros.SelectMany(i => Pieces.SelectMany(i.SoundsWith)).Select(c => c.Id).ToHashSet();
            CollectionAssert.IsEmpty(Bank.entries.Select(e => e.id).Where(id => !used.Contains(id)));
        }

        [Test]
        public void Sounds_StartInOrder_InsideTheEntrance([ValueSource(nameof(Intros))] MatchIntro intro)
        {
            float last = 0f;
            foreach (var c in intro.Sounds)
            {
                Assert.GreaterOrEqual(c.At, last, c.Id);
                Assert.LessOrEqual(c.At, intro.Length, c.Id);
                last = c.At;
            }
        }

        [Test]
        public void EverySound_IsHeardOnce([ValueSource(nameof(Intros))] MatchIntro intro, [Values(false, true)] bool mirror) =>
            Assert.AreEqual(intro.Sounds.Length, Play(intro.Sounds, intro.Length, mirror).Count);

        [Test]
        public void Mirror_TurnsTheSides([ValueSource(nameof(Intros))] MatchIntro intro)
        {
            var plain = Play(intro.Sounds, intro.Length);
            var turned = Play(intro.Sounds, intro.Length, true);
            Assert.IsTrue(plain.Any(c => c.Pan != 0f));
            for (int i = 0; i < plain.Count; i++)
            {
                Assert.AreEqual(plain[i].Id, turned[i].Id);
                Assert.AreEqual(plain[i].Pan, -turned[i].Pan, plain[i].Id);
            }
        }

        [Test]
        public void ASkip_StopsEverythingThatSounds([ValueSource(nameof(Intros))] MatchIntro intro)
        {
            var go = new GameObject("Voices");
            try
            {
                var voices = new List<SoundVoice>();
                var cues = new SoundCues(SoundArea.Intros, intro.Sounds, c =>
                {
                    var e = Bank.Get(c.Id);
                    var source = go.AddComponent<AudioSource>();
                    source.clip = e.clips[0];
                    var voice = new SoundVoice { Source = source, Entry = e, Area = SoundArea.Intros, Take = 1, Busy = true };
                    voices.Add(voice);
                    return new SoundHandle(voice);
                });
                for (float t = Step; t < intro.Length; t += Step) cues.Follow(t);
                Assert.AreEqual(intro.Sounds.Length, voices.Count);
                cues.Stop(0f);
                Assert.IsFalse(voices.Any(v => v.Busy));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ThereIsOneBed_AndItIsThereFromTheStart([ValueSource(nameof(Intros))] MatchIntro intro)
        {
            var bed = intro.Sounds.Single(c => c.Bed);
            Assert.AreEqual(0f, bed.At);
            var e = Bank.Get(bed.Id);
            Assert.AreEqual(0f, e.spread, "at another pitch it does not stay in step");
            Assert.AreEqual(1f, e.pitch);
            Assert.GreaterOrEqual(e.clips[0].length, intro.CutTime);
        }

        [Test]
        public void EveryPiece_StaysInStep_AndLastsUntilTheCut([ValueSource(nameof(Intros))] MatchIntro intro, [ValueSource(nameof(Pieces))] MatchIntro.Music piece)
        {
            var all = intro.SoundsWith(piece);
            Assert.AreEqual(intro.Sounds.Length + 1, all.Length);
            Assert.AreEqual(all.Length, Play(all, intro.Length).Count);
            var score = all.Single(c => c.Id.StartsWith("IntroScore"));
            Assert.IsTrue(score.Bed);
            Assert.AreEqual(0f, score.At);
            var e = Bank.Get(score.Id);
            Assert.IsNotNull(e, score.Id);
            Assert.AreEqual(0f, e.spread, "at another pitch it does not stay in step");
            Assert.AreEqual(1f, e.pitch);
            Assert.GreaterOrEqual(e.clips[0].length, intro.CutTime);
        }

        [Test]
        public void Music_IsDrawnFromAllThree_AndNeverTwiceInARow()
        {
            const MatchIntro.Music any = MatchIntro.Music.Random;
            CollectionAssert.AreEquivalent(Pieces, Enumerable.Range(0, 3).Select(d => MatchIntro.MusicFor(any, null, any, d)));
            foreach (var last in Pieces)
                CollectionAssert.AreEquivalent(Pieces.Where(p => p != last), Enumerable.Range(0, 2).Select(d => MatchIntro.MusicFor(any, null, last, d)));
            foreach (var piece in Pieces) Assert.AreEqual(piece, MatchIntro.MusicFor(piece, null, piece, 1), "a chosen one stays");
        }

        [Test]
        public void Music_OnlineComesOutOfTheSeed_WithEitherEntrance()
        {
            var drawn = new HashSet<(MatchIntro, MatchIntro.Music)>();
            for (uint seed = 0; seed < 60; seed++)
            {
                var host = MatchIntro.MusicFor(MatchIntro.Music.Random, seed, MatchIntro.Music.Taiko, 0);
                Assert.AreEqual(host, MatchIntro.MusicFor(MatchIntro.Music.Samurai, seed, MatchIntro.Music.Random, 1));
                drawn.Add((MatchIntro.For(MatchIntro.Choice.Random, true, seed, true), host));
            }
            Assert.AreEqual(6, drawn.Count);
        }

        [Test]
        public void TheBigHits_FallOnTheContact()
        {
            Assert.AreEqual(WalkInIntro.BumpTime, MatchIntro.First.Sounds.Single(c => c.Id == "IntroFistsMeet").At, 1e-4f);
            Assert.AreEqual(KicksIntro.ContactTime, MatchIntro.Second.Sounds.Single(c => c.Id == "IntroKicksMeet").At, 1e-4f);
        }

        [Test]
        public void ASwellingClip_BeginsAheadOfItsFrame([ValueSource(nameof(Intros))] MatchIntro intro) =>
            Assert.AreEqual(intro.CutTime - 0.3f, intro.Sounds.Single(c => c.Id == "IntroWipe").At, 1e-4f, "the wipe is loudest when the picture is covered");

        [Test]
        public void NoSound_IsLeftOut_WhenTwoComeOneAfterTheOther([ValueSource(nameof(Intros))] MatchIntro intro)
        {
            foreach (var same in intro.Sounds.GroupBy(c => c.Id))
            {
                var e = Bank.Get(same.Key);
                float longest = e.clips.Max(c => c.length);
                var at = same.Select(c => c.At).ToArray();
                for (int i = 0; i < at.Length; i++)
                {
                    if (i > 0) Assert.GreaterOrEqual(at[i] - at[i - 1], e.gap, same.Key);
                    Assert.LessOrEqual(at.Count(t => t <= at[i] && t + longest > at[i]), e.voices, $"{same.Key} at {at[i]:0.00} cuts one off that still sounds");
                }
            }
        }

        [Test]
        public void EveryClip_KeepsTheVolumeOfTheTable()
        {
            // the table balances the clips against each other; a mono clip comes out 3 dB lower than a stereo one
            float level = Bank.Get("IntroStep").volume;
            foreach (var e in Bank.entries)
                foreach (var c in e.clips) Assert.AreEqual(c.channels == 1 ? level : level * 0.708f, e.volume, 1e-3f, e.id);
        }
    }
}
