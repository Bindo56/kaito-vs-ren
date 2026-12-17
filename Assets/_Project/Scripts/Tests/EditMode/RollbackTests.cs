using System;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Two <see cref="RollbackSession"/>s in one process over <see cref="LoopbackNetwork"/> (NETWORKING.md
    /// section 7, step 1). Inputs are a pure function of side and frame, so the result can be checked
    /// against the same match played offline.
    /// </summary>
    public class RollbackTests
    {
        const double TickMs = 1000.0 / Simulation.TicksPerSecond;

        static SimData Data()
        {
            var rules = RulesTable.CreateDefault();
            return new SimData(rules, TestCharacters.Kaito, TestCharacters.Ren);
        }

        /// <summary>Held, changing inputs, like a player mashing: a new random input every 6 frames.</summary>
        static InputFrame Scripted(int side, int frame)
        {
            uint x = (uint)(frame / 6) * 0x9E3779B1u ^ (uint)side * 0x85EBCA6Bu;
            x ^= x >> 15; x *= 0x2C1B3C6Du; x ^= x >> 12; x *= 0x297A2D39u; x ^= x >> 15;
            var bits = (InputBits)(x & 0x3FF);
            if ((x >> 12) % 3 != 0) bits &= InputBits.Directions; // mostly movement, buttons a third of the time
            return InputFrame.Clean(bits);
        }

        sealed class Peer
        {
            public readonly SimRunner Runner;
            public readonly RollbackSession Session;

            public Peer(IPeerLink link, int side, SimData data, RollbackSettings settings, uint seed = 1)
            {
                Runner = new SimRunner(GameState.Create(data.Rules, seed), data);
                Session = new RollbackSession(link, side, settings, Runner);
            }

            public int Tick() => Session.Advance(Scripted(Session.LocalSide, Session.NextLocalFrame));
        }

        static void Run(LoopbackNetwork net, Peer a, Peer b, int ticks, int bLateBy = 0)
        {
            for (int t = 0; t < ticks; t++)
            {
                net.Advance(TickMs);
                a.Tick();
                if (t >= bLateBy) b.Tick();
            }
        }

        /// <summary>The hash at the start of <paramref name="frame"/> when the match is played offline.</summary>
        static uint OfflineHash(SimData data, int frame, int delay)
        {
            var state = GameState.Create(data.Rules);
            var events = new SimEvents();
            for (int f = 0; f < frame; f++)
            {
                var p1 = f < delay ? InputFrame.Neutral : Scripted(1, f);
                var p2 = f < delay ? InputFrame.Neutral : Scripted(2, f);
                Simulation.Step(ref state, p1, p2, data, events);
            }
            return GameState.Hash(ref state);
        }

        /// <summary>Lets both sides catch up and confirm everything, then loads a common frame on both.</summary>
        static void AssertMatchesOffline(Peer a, Peer b, SimData data, int delay)
        {
            int frame = Math.Min(a.Session.Stats.ConfirmedFrame, b.Session.Stats.ConfirmedFrame);
            frame = Math.Min(frame, Math.Min(a.Session.Frame, b.Session.Frame)) - 1;
            Assert.Greater(frame, 0);
            a.Runner.Load(frame);
            b.Runner.Load(frame);
            uint expected = OfflineHash(data, frame, delay);
            Assert.AreEqual(expected, a.Runner.Hash(), $"P1's machine differs from offline at frame {frame}");
            Assert.AreEqual(expected, b.Runner.Hash(), $"P2's machine differs from offline at frame {frame}");
        }

        [Test]
        public void Packets_RoundTrip()
        {
            var p = new InputPacket
            {
                SenderFrame = 1234, FirstFrame = 1230, Count = 3, Ack = 1228, Advantage = -3, Stamp = 65000, Echo = 7,
                Inputs = new InputFrame[InputPacket.MaxInputs],
            };
            p.Inputs[0] = new InputFrame(InputBits.Down | InputBits.LK);
            p.Inputs[1] = new InputFrame(InputBits.Right);
            p.Inputs[2] = new InputFrame(InputBits.HP | InputBits.HK);
            var buffer = new byte[InputPacket.MaxSize];
            int length = p.Write(buffer);
            Assert.AreEqual(19 + 6, length);

            var q = new InputPacket();
            Assert.IsTrue(q.Read(new ReadOnlySpan<byte>(buffer, 0, length)));
            Assert.AreEqual(p.SenderFrame, q.SenderFrame);
            Assert.AreEqual(p.FirstFrame, q.FirstFrame);
            Assert.AreEqual(3, q.Count);
            Assert.AreEqual(p.Ack, q.Ack);
            Assert.AreEqual(p.Advantage, q.Advantage);
            Assert.AreEqual(p.Stamp, q.Stamp);
            Assert.AreEqual(p.Echo, q.Echo);
            for (int i = 0; i < 3; i++) Assert.AreEqual(p.Inputs[i], q.Inputs[i]);

            Assert.IsFalse(q.Read(new ReadOnlySpan<byte>(buffer, 0, 10)), "a truncated packet is rejected");

            var h = new HashPacket { Frame = 4096, Hash = 0xDEADBEEF };
            Assert.AreEqual(HashPacket.Size, h.Write(buffer));
            var h2 = new HashPacket();
            Assert.IsTrue(h2.Read(buffer));
            Assert.AreEqual(4096, h2.Frame);
            Assert.AreEqual(0xDEADBEEF, h2.Hash);
        }

        [Test]
        public void NoLatency_NeverRollsBack_AndMatchesOffline()
        {
            var data = Data();
            var net = new LoopbackNetwork();
            var settings = RollbackSettings.Default;
            var a = new Peer(net.A, 1, data, settings);
            var b = new Peer(net.B, 2, data, settings);
            Run(net, a, b, 600);

            Assert.AreEqual(0, a.Session.Stats.Rollbacks + b.Session.Stats.Rollbacks);
            Assert.Greater(a.Session.Frame, 590);
            Assert.AreEqual(0, a.Session.Stats.Desyncs + b.Session.Stats.Desyncs);
            Assert.Greater(a.Session.Stats.HashesCompared, 30);
            AssertMatchesOffline(a, b, data, settings.InputDelay);
        }

        /// <summary>The ladder's loopback gate: 10,000 frames at 100 ms round trip, 10 ms jitter and 2% loss.</summary>
        [Test]
        public void Lag_10000Frames_100msJitterLoss_NoDesync()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 100, jitterMs: 10, loss: 0.02, seed: 7);
            var settings = RollbackSettings.Default;
            var a = new Peer(net.A, 1, data, settings);
            var b = new Peer(net.B, 2, data, settings);
            int ticks = 0;
            while ((a.Session.Frame < 10_000 || b.Session.Frame < 10_000) && ticks < 14_000)
            {
                net.Advance(TickMs);
                a.Tick();
                b.Tick();
                ticks++;
            }

            var sa = a.Session.Stats;
            var sb = b.Session.Stats;
            TestContext.WriteLine($"ticks {ticks}, dropped {net.Dropped}/{net.Sent}; " +
                $"A: rollbacks {sa.Rollbacks} avg {(float)sa.RolledBackFrames / Math.Max(1, sa.Rollbacks):0.0} max {sa.MaxRollback} stalls {sa.Stalls} waits {sa.Waits} rtt {sa.RoundTripMs} adv {sa.FrameAdvantage:0.0}; " +
                $"B: rollbacks {sb.Rollbacks} max {sb.MaxRollback} stalls {sb.Stalls} waits {sb.Waits}");

            Assert.GreaterOrEqual(a.Session.Frame, 10_000);
            Assert.GreaterOrEqual(b.Session.Frame, 10_000);
            Assert.Greater(net.Dropped, 0, "the network really did drop packets");
            Assert.Greater(sa.Rollbacks, 0, "latency caused rollbacks");
            Assert.LessOrEqual(Math.Max(sa.MaxRollback, sb.MaxRollback), settings.MaxPrediction);
            Assert.AreEqual(0, sa.Desyncs + sb.Desyncs);
            Assert.Greater(sa.HashesCompared, 500);
            Assert.That(sa.RoundTripMs, Is.InRange(80, 140), "round trip measured from echoed stamps");
            AssertMatchesOffline(a, b, data, settings.InputDelay);
        }

        [Test]
        public void SilentPeer_StallsAfterMaxPrediction()
        {
            var data = Data();
            var net = new LoopbackNetwork();
            var settings = RollbackSettings.Default;
            var a = new Peer(net.A, 1, data, settings);
            for (int t = 0; t < 30; t++)
            {
                net.Advance(TickMs);
                a.Tick();
            }
            Assert.AreEqual(settings.MaxPrediction, a.Session.Frame, "runs ahead on predictions, then waits");
            Assert.AreEqual(30 - settings.MaxPrediction, a.Session.Stats.Stalls);
        }

        [Test]
        public void LateStart_TimeSyncBringsBothSidesTogether()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 60, seed: 3);
            var settings = RollbackSettings.Default;
            var a = new Peer(net.A, 1, data, settings);
            var b = new Peer(net.B, 2, data, settings);
            Run(net, a, b, 900, bLateBy: 20);

            int gap = Math.Abs(a.Session.Frame - b.Session.Frame);
            TestContext.WriteLine($"A {a.Session.Frame} waits {a.Session.Stats.Waits} stalls {a.Session.Stats.Stalls}, B {b.Session.Frame} waits {b.Session.Stats.Waits} stalls {b.Session.Stats.Stalls}, adv {a.Session.Stats.FrameAdvantage:0.00} / {b.Session.Stats.FrameAdvantage:0.00}, rtt {a.Session.Stats.RoundTripMs}");
            Assert.LessOrEqual(gap, 2, "time sync keeps the two machines within a couple of frames");
            Assert.Less(Math.Abs(a.Session.Stats.FrameAdvantage), 1.5f);
            Assert.AreEqual(0, a.Session.Stats.Desyncs + b.Session.Stats.Desyncs);
            AssertMatchesOffline(a, b, data, settings.InputDelay);
        }

        [Test]
        public void DifferentStartingState_IsReportedAsDesync()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 30);
            var settings = RollbackSettings.Default;
            var a = new Peer(net.A, 1, data, settings, seed: 1);
            var b = new Peer(net.B, 2, data, settings, seed: 2); // RNG seed differs: the hashes can never match
            Run(net, a, b, 300);

            Assert.Greater(a.Session.Stats.Desyncs, 0);
            Assert.AreEqual(settings.HashInterval, a.Session.Stats.FirstDesyncFrame);
        }

        [Test]
        public void ZeroInputDelay_StillConverges()
        {
            var data = Data();
            var net = new LoopbackNetwork(roundTripMs: 50, jitterMs: 5, loss: 0.05, seed: 11);
            var settings = RollbackSettings.Default;
            settings.InputDelay = 0;
            var a = new Peer(net.A, 1, data, settings);
            var b = new Peer(net.B, 2, data, settings);
            Run(net, a, b, 2000);

            Assert.AreEqual(0, a.Session.Stats.Desyncs + b.Session.Stats.Desyncs);
            AssertMatchesOffline(a, b, data, 0);
        }

        [Test]
        public void AutoInputDelay_FollowsPing()
        {
            Assert.AreEqual(1, RollbackSettings.AutoInputDelay(40));
            Assert.AreEqual(2, RollbackSettings.AutoInputDelay(90));
            Assert.AreEqual(3, RollbackSettings.AutoInputDelay(180));
        }
    }
}
