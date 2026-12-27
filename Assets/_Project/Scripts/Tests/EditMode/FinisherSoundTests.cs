using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Sound;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>What is heard from the last blow to the end of a finisher.</summary>
    public class FinisherSoundTests
    {
        static readonly FinisherId[] All = { FinisherId.WashedAway, FinisherId.BurntPage, FinisherId.FrozenSolid };
        static SoundBank Bank => Resources.Load<SoundBank>("Sound/" + SoundArea.Finishers);

        // ---- the films

        [Test]
        public void Film_EverySoundHasAClipAndItsPlace([ValueSource(nameof(All))] FinisherId id)
        {
            var film = FinisherFilm.Of(id);
            int last = 0;
            foreach (var s in film.Sounds)
            {
                var entry = Bank.Get(s.Id);
                Assert.IsNotNull(entry, s.Id);
                Assert.AreEqual(s.Until > 0, entry.loop, s.Id + ": a loop needs an end, and only a loop");
                Assert.GreaterOrEqual(s.Frame, last, s.Id + " is out of order");
                Assert.LessOrEqual(s.Db, 0f, s.Id);
                Assert.LessOrEqual(Mathf.Abs(s.Side), 0.6f, s.Id);
                last = s.Frame;
            }
            Assert.Less(last, Finishers.Get(id).Frames);
        }

        [Test]
        public void Film_IsHeardOnceFromEndToEnd_AlsoWithRollbacks([ValueSource(nameof(All))] FinisherId id)
        {
            var film = FinisherFilm.Of(id);
            var heard = new List<string>();
            var cues = new SoundCues(SoundArea.Finishers, film.Cues(), c => { heard.Add(c.Id); return default; });
            for (int frame = 0; frame <= Finishers.Get(id).Frames; frame++)
            {
                cues.Follow(frame / FinisherFilm.Fps);
                if (frame % 7 == 0) cues.Follow((frame - 5) / FinisherFilm.Fps);
            }
            CollectionAssert.AreEqual(film.Sounds.Select(s => s.Id), heard);
        }

        [Test]
        public void Film_BreaksOnItsLoudestSound([ValueSource(nameof(All))] FinisherId id)
        {
            var film = FinisherFilm.Of(id);
            var last = film.Sounds.OrderByDescending(s => s.Db).First();
            Assert.AreEqual(film.BreakAt, last.Frame / FinisherFilm.Fps, 0.011f, last.Id);
        }

        // ---- the knee, the breath and the fall

        readonly List<(int frame, string id, float volume, float x)> _heard = new List<(int, string, float, float)>();
        SimHarness _h;
        KneelSound _kneel;

        void Start()
        {
            _heard.Clear();
            _h = new SimHarness(null, TestCharacters.ByName("Kaito"), TestCharacters.ByName("Ren"));
            _h.Place(-Units.Cm(60), Units.Cm(60));
            _h.State.Round.P1Wins = 1;
            var memory = new SoundMemory();
            _kneel = new KneelSound(memory.First, (id, volume, at) => { _heard.Add((_h.State.Frame, id, volume, at.x)); return default; });
        }

        void Picture() => _kneel.Picture(_h.State, Vector3.left, Vector3.right);

        void Run(int frames, int perPicture = 1)
        {
            for (int i = 0; i < frames; i++)
            {
                _h.Step(1);
                if (i % perPicture == 0) Picture();
            }
        }

        [TestCase(1)]
        [TestCase(4, Description = "15 pictures a second")]
        public void Knee_LandsOnItsFrameAndTheBreathFollowsTheChest(int perPicture)
        {
            Start();
            _h.P2.Health = 0;
            int down = -1;
            for (int i = 0; i < 400 && _h.State.Round.Phase != RoundPhase.Finish; i++)
            {
                _h.Step(1);
                if (down < 0 && _h.P2.ActionId == ActionId.Dazed) down = _h.State.Frame - _h.P2.ActionFrame + 1;
                if (i % perPicture == 0) Picture();
            }
            Assert.Greater(down, 0);
            Run(200, perPicture);
            var knee = _heard.Single(h => h.id == "KneeDrop");
            Assert.That(knee.frame - down, Is.InRange(KneelSound.KneeLands, KneelSound.KneeLands + perPicture));
            Assert.AreEqual(1f, knee.x, "at the one who kneels");
            Assert.AreEqual(1, _heard.Count(h => h.id == "KneeGive"));
            var breaths = _heard.Where(h => h.id == "BreathHard").ToList();
            Assert.Greater(breaths.Count, 2);
            for (int i = 0; i < breaths.Count; i++) Assert.That(breaths[i].frame - down - i * KneelSound.BreathFrames, Is.InRange(0, perPicture));
            Assert.Less(breaths[0].volume, breaths[2].volume, "the breath comes on");
            Assert.IsTrue(_heard.Any(h => h.id == "BreathCalm" && h.x == -1f), "the winner breathes too");
        }

        [Test]
        public void NoFinisher_HeFallsOnceAndHisBreathDiesAway()
        {
            Start();
            _h.P2.Health = 0;
            Run(1200);
            Assert.AreEqual(RoundPhase.MatchOver, _h.State.Round.Phase);
            int fall = _heard.FindIndex(h => h.id == "BodyFall");
            Assert.GreaterOrEqual(fall, 0);
            Assert.AreEqual(1, _heard.Count(h => h.id == "BodyFall"));
            var after = _heard.Skip(fall + 1).Where(h => h.id == "BreathHard").ToList();
            Assert.AreEqual(3, after.Count);
            Assert.Less(after[0].volume, _heard.Take(fall).Where(h => h.id == "BreathHard").Max(h => h.volume) * 0.5f);
        }

        [Test]
        public void TheHitPause_RepeatsNothing([Values(1, 5, KneelSound.KneeLands + 1, KneelSound.BreathFrames + 1)] int pausesOn)
        {
            Start();
            _h.P2.Health = 0;
            for (int i = 0; i < 200; i++)
            {
                _h.Step(1);
                Picture();
                if (_h.P2.ActionId != ActionId.Dazed || _h.P2.ActionFrame != pausesOn) continue;
                for (int k = 0; k < 16; k++) { _h.State.Frame++; Picture(); } // the fight counts on, the fighter stands still
            }
            Assert.AreEqual(1, _heard.Count(h => h.id == "KneeGive"));
            Assert.AreEqual(1, _heard.Count(h => h.id == "KneeDrop"));
            Assert.AreEqual(3, _heard.Count(h => h.id == "BreathHard"));
        }

        [Test]
        public void ARollback_RepeatsNothing()
        {
            Start();
            _h.P2.Health = 0;
            for (int i = 0; i < 300; i++)
            {
                _h.Step(1);
                Picture();
                if (i % 6 != 5) continue;
                var now = _h.State;
                var before = now;
                before.Frame -= 4;
                if (before.P2.ActionFrame > 4) before.P2.ActionFrame -= 4;
                _h.State = before;
                Picture();
                _h.State = now;
            }
            foreach (string id in new[] { "KneeGive", "KneeDrop" }) Assert.AreEqual(1, _heard.Count(h => h.id == id), id);
            var frames = _heard.Where(h => h.id == "BreathHard").Select(h => h.frame).ToList();
            for (int i = 1; i < frames.Count; i++) Assert.Greater(frames[i] - frames[i - 1], KneelSound.BreathFrames - 10);
        }

        [Test]
        public void AnOrdinaryRound_HasNoKneelingSounds()
        {
            Start();
            _h.State.Round.P1Wins = 0;
            _h.P2.Health = 0;
            _h.P2.Start(ActionId.KO); // as from a blow
            Run(200);
            CollectionAssert.IsEmpty(_heard.Where(h => h.id != "BreathCalm").Select(h => h.id));
        }
    }
}
