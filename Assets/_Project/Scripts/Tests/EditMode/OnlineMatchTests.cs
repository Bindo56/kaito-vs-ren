using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>What an online match adds on top of the rollback session: a tag per match and events played once.</summary>
    public class OnlineMatchTests
    {
        const double TickMs = 1000.0 / Simulation.TicksPerSecond;

        static SimData Data() => new SimData(RulesTable.CreateDefault(), TestCharacters.Kaito, TestCharacters.Ren);

        /// <summary>P1 walks in and jabs; P2 stands still, then blocks and jabs back in turns.</summary>
        static InputFrame Scripted(int side, int frame)
        {
            var bits = side == 1 ? InputBits.Right : (frame / 45) % 2 == 0 ? InputBits.None : InputBits.Right;
            if (frame % (side == 1 ? 24 : 37) < 3) bits |= InputBits.LP;
            return InputFrame.Clean(bits);
        }

        [Test]
        public void MatchLink_PassesItsOwnPackets_AndDropsAnotherMatchs()
        {
            var net = new LoopbackNetwork();
            var oldMatch = new MatchLink(net.A, 111);
            var newMatch = new MatchLink(net.A, 222);
            var receiver = new MatchLink(net.B, 222);
            oldMatch.Send(new byte[] { 9, 9 }, false);
            newMatch.Send(new byte[] { 1, 2, 3 }, false);

            var buffer = new byte[16];
            Assert.IsTrue(receiver.TryReceive(buffer, out int length));
            Assert.AreEqual(3, length);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, buffer.AsSpan(0, 3).ToArray());
            Assert.IsFalse(receiver.TryReceive(buffer, out _));
        }

        [Test]
        public void MatchLink_IgnoresJunk()
        {
            var net = new LoopbackNetwork();
            net.A.Send(new byte[] { 1 }, false);
            net.A.Send(ReadOnlySpan<byte>.Empty, false);
            Assert.IsFalse(new MatchLink(net.B, 5).TryReceive(new byte[16], out int length));
            Assert.AreEqual(0, length);
        }

        [Test]
        public void Rematch_IgnoresPacketsStillInFlightFromTheLastMatch()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 120);
            RollbackSession Session(IPeerLink link, int side, uint seed) => new RollbackSession(new MatchLink(link, seed), side,
                RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules, seed), data));
            void Run(RollbackSession a, RollbackSession b)
            {
                for (int t = 0; t < 600; t++)
                {
                    net.Advance(TickMs);
                    a.Advance(Scripted(1, a.NextLocalFrame));
                    b.Advance(Scripted(2, b.NextLocalFrame));
                }
            }
            Run(Session(net.A, 1, 10), Session(net.B, 2, 10));
            var second1 = Session(net.A, 1, 20);
            var second2 = Session(net.B, 2, 20);
            Run(second1, second2);
            Assert.AreEqual(0, second1.Stats.Desyncs + second2.Stats.Desyncs);
            Assert.Greater(second1.Stats.HashesCompared, 20);
            Assert.Less(second1.Stats.ConfirmedFrame, second1.Frame + RollbackSettings.Default.MaxPrediction);
        }

        [Test]
        public void EveryOfflineHitIsPlayed_AndNoneTwice()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 100, jitterMs: 10, loss: 0.02);
            var settings = RollbackSettings.Default;
            var runner = new SimRunner(GameState.Create(data.Rules), data);
            var a = new RollbackSession(net.A, 1, settings, runner);
            var b = new RollbackSession(net.B, 2, settings, new SimRunner(GameState.Create(data.Rules), data));

            var played = new List<(int frame, SimEventType type, byte player, int value)>();
            for (int t = 0; t < 1800; t++)
            {
                net.Advance(TickMs);
                a.Advance(Scripted(1, a.NextLocalFrame));
                b.Advance(Scripted(2, b.NextLocalFrame));
                foreach (var e in runner.FreshEvents) played.Add((e.Frame, e.Type, e.Player, e.Value));
                runner.ClearFreshEvents();
            }
            Assert.Greater(a.Stats.Rollbacks, 0, "the script must cause rollbacks for this test to mean anything");
            CollectionAssert.AllItemsAreUnique(played);

            var state = GameState.Create(data.Rules);
            var events = new SimEvents();
            int hits = 0, confirmed = Math.Min(a.Frame, a.Stats.ConfirmedFrame);
            for (int f = 0; f < confirmed; f++)
            {
                events.Clear();
                bool delayed = f < settings.InputDelay;
                Simulation.Step(ref state, delayed ? InputFrame.Neutral : Scripted(1, f),
                    delayed ? InputFrame.Neutral : Scripted(2, f), data, events);
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    if (e.Type != SimEventType.Hit && e.Type != SimEventType.Block) continue;
                    hits++;
                    CollectionAssert.Contains(played, (e.Frame, e.Type, e.Player, e.Value));
                }
            }
            Assert.Greater(hits, 5);
        }

        [Test]
        public void Greeting_LetsBothBeginWithinOneTrip_ThoughOneHearsOfTheMatchLate()
        {
            var net = new LoopbackNetwork(roundTripMs: 100, jitterMs: 10, loss: 0.05);
            var host = new MatchGreeting(net.A, 7);
            MatchGreeting guest = null;
            int hostAt = -1, guestAt = -1;
            for (int t = 0; t < 200 && (hostAt < 0 || guestAt < 0); t++)
            {
                net.Advance(TickMs);
                if (t == 60) guest = new MatchGreeting(net.B, 7); // the ticket reaches the guest a second later
                if (hostAt < 0 && host.Heard()) hostAt = t;
                if (guest != null && guestAt < 0 && guest.Heard()) guestAt = t;
            }
            Assert.GreaterOrEqual(guestAt, 60);
            Assert.GreaterOrEqual(hostAt, 60);
            Assert.LessOrEqual(Math.Abs(hostAt - guestAt), 6);
        }

        [Test]
        public void WhoeverEndsTheEntranceFirst_TakesTheOtherAlong([Values(1, 2)] int first)
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 100);
            var a = new RollbackSession(net.A, 1, RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules), data));
            var b = new RollbackSession(net.B, 2, RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules), data));
            const int Skips = 90;
            int began = -1;
            var (early, late) = first == 1 ? (a, b) : (b, a);
            void Play(RollbackSession s) => s.Advance(Scripted(s.LocalSide, s.NextLocalFrame));
            for (int t = 0; t < 900; t++)
            {
                net.Advance(TickMs);
                if (t < Skips) early.Idle();
                else { if (t == Skips) early.FitInputDelay(); Play(early); }
                if (began < 0)
                {
                    late.Idle();
                    if (late.RemoteStarted) { began = t; late.FitInputDelay(); }
                }
                else Play(late);
            }
            Assert.That(began - Skips, Is.InRange(1, 6));
            Assert.AreEqual(0, a.Stats.Desyncs + b.Stats.Desyncs);
            Assert.Greater(a.Stats.HashesCompared, 30);
            Assert.AreEqual(2, a.Settings.InputDelay);
        }

        [Test]
        public void InputDelayFollowsTheRoundTrip_AndTheSidesMayDiffer()
        {
            var data = Data();
            foreach (var (ms, delay) in new[] { (30, 1), (90, 2), (180, 3) })
            {
                var net = new LoopbackNetwork(roundTripMs: ms);
                var a = new RollbackSession(net.A, 1, RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules), data));
                var b = new RollbackSession(net.B, 2, RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules), data));
                for (int t = 0; t < 120; t++)
                {
                    net.Advance(TickMs);
                    a.Idle();
                    b.Idle();
                }
                a.FitInputDelay(); // the other side keeps the usual 2
                Assert.AreEqual(delay, a.Settings.InputDelay, ms + " ms");
                for (int t = 0; t < 900; t++)
                {
                    net.Advance(TickMs);
                    a.Advance(Scripted(1, a.NextLocalFrame));
                    b.Advance(Scripted(2, b.NextLocalFrame));
                }
                Assert.AreEqual(0, a.Stats.Desyncs + b.Stats.Desyncs, ms + " ms");
                Assert.Greater(a.Stats.HashesCompared, 30);
            }
        }

        [Test]
        public void FramesUpToTheFinalOne_AreNeverRunAgain()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 120, jitterMs: 20, loss: 0.03);
            var a = new RollbackSession(net.A, 1, RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules), data));
            var b = new RollbackSession(net.B, 2, RollbackSettings.Default, new SimRunner(GameState.Create(data.Rules), data));
            int final = -1, rollbacks = 0;
            for (int t = 0; t < 1200; t++)
            {
                net.Advance(TickMs);
                a.Advance(Scripted(1, a.NextLocalFrame));
                b.Advance(Scripted(2, b.NextLocalFrame));
                if (a.Stats.Rollbacks > rollbacks) Assert.Greater(a.RolledBackTo, final);
                rollbacks = a.Stats.Rollbacks;
                final = a.FinalFrame;
            }
            Assert.Greater(rollbacks, 5);
        }

        [Test]
        public void Fingerprint_IsStable_AndTellsOtherMoveDataApart()
        {
            string code = SimFingerprint.Of(Data());
            Assert.AreEqual(8, code.Length);
            Assert.AreEqual(code, SimFingerprint.Of(Data()));
            Assert.AreNotEqual(code, SimFingerprint.Of(new SimData(RulesTable.CreateDefault(), TestCharacters.Ren, TestCharacters.Kaito)));
        }

        [Test]
        public void Chance_IsTheSameForTheSameMatch_AndSpreadsEvenly()
        {
            uint before = MatchChance.Seed;
            try
            {
                int what = MatchChance.Of("HitHeavyBody");
                var counts = new int[4];
                var first = new int[2000];
                MatchChance.Seed = 1234;
                for (int f = 0; f < first.Length; f++) counts[first[f] = MatchChance.Pick(4, what, f)]++;
                foreach (int n in counts) Assert.That(n, Is.InRange(420, 580));
                int other = 0, again = 0;
                for (int f = 0; f < first.Length; f++) if (MatchChance.Pick(4, what, f) == first[f]) again++;
                MatchChance.Seed = 1235;
                for (int f = 0; f < first.Length; f++) if (MatchChance.Pick(4, what, f) != first[f]) other++;
                Assert.AreEqual(first.Length, again);
                Assert.Greater(other, 1300);
                for (int f = 0; f < 500; f++) Assert.That(MatchChance.Range(-1.5f, 1.1f, 1, f, 2), Is.InRange(-1.5f, 1.1f));
            }
            finally { MatchChance.Seed = before; }
        }
    }
}
