using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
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
    }
}
