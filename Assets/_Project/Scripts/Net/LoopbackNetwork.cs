using System;
using System.Collections.Generic;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// Two <see cref="IPeerLink"/>s joined in one process, with simulated latency, jitter and loss on a
    /// virtual clock. Seeded, so a test run is repeatable. Reliable packets are never lost and keep their
    /// order; unreliable ones can be dropped or overtake each other.
    /// </summary>
    public sealed class LoopbackNetwork
    {
        internal struct Packet
        {
            public byte[] Data;
            public int Length;
            public double DeliverAt;
            public long Order;
        }

        public sealed class Endpoint : IPeerLink
        {
            readonly LoopbackNetwork _net;
            internal readonly List<Packet> Inbox = new List<Packet>();
            internal Endpoint Other;
            internal double LastReliableAt;

            internal Endpoint(LoopbackNetwork net) { _net = net; }

            public bool IsConnected => _net.Connected;
            public void Send(ReadOnlySpan<byte> packet, bool reliable) => _net.Deliver(this, packet, reliable);

            public bool TryReceive(Span<byte> buffer, out int length)
            {
                int best = -1;
                for (int i = 0; i < Inbox.Count; i++)
                {
                    var p = Inbox[i];
                    if (p.DeliverAt > _net.Now) continue;
                    if (best < 0 || p.DeliverAt < Inbox[best].DeliverAt ||
                        (p.DeliverAt == Inbox[best].DeliverAt && p.Order < Inbox[best].Order))
                        best = i;
                }
                if (best < 0)
                {
                    length = 0;
                    return false;
                }
                var packet = Inbox[best];
                Inbox.RemoveAt(best);
                packet.Data.AsSpan(0, packet.Length).CopyTo(buffer);
                length = packet.Length;
                _net.Recycle(packet.Data);
                return true;
            }
        }

        readonly Stack<byte[]> _pool = new Stack<byte[]>();
        uint _rng;
        long _order;

        public Endpoint A { get; }
        public Endpoint B { get; }
        /// <summary>Virtual time in milliseconds.</summary>
        public double Now { get; private set; }
        public bool Connected { get; set; } = true;
        /// <summary>Round trip without jitter, in milliseconds.</summary>
        public int RoundTripMs { get; set; }
        /// <summary>Each one-way trip varies by up to this many milliseconds either way.</summary>
        public int JitterMs { get; set; }
        /// <summary>Chance, 0 to 1, that an unreliable packet is dropped.</summary>
        public double Loss { get; set; }
        public int Sent { get; private set; }
        public int Dropped { get; private set; }

        public LoopbackNetwork(int roundTripMs = 0, int jitterMs = 0, double loss = 0, uint seed = 1)
        {
            RoundTripMs = roundTripMs;
            JitterMs = jitterMs;
            Loss = loss;
            _rng = seed == 0 ? 1u : seed;
            A = new Endpoint(this);
            B = new Endpoint(this);
            A.Other = B;
            B.Other = A;
        }

        public void Advance(double milliseconds) => Now += milliseconds;

        void Deliver(Endpoint from, ReadOnlySpan<byte> data, bool reliable)
        {
            if (!Connected) return;
            Sent++;
            if (!reliable && Loss > 0 && NextDouble() < Loss)
            {
                Dropped++;
                return;
            }
            double at = Now + RoundTripMs / 2.0;
            if (JitterMs > 0) at += (NextDouble() * 2 - 1) * JitterMs;
            if (at < Now) at = Now;
            if (reliable)
            {
                // Reliable traffic is ordered: never deliver before the previous reliable packet.
                if (at < from.LastReliableAt) at = from.LastReliableAt;
                from.LastReliableAt = at;
            }
            var buffer = _pool.Count > 0 ? _pool.Pop() : new byte[512];
            if (buffer.Length < data.Length) buffer = new byte[data.Length];
            data.CopyTo(buffer);
            from.Other.Inbox.Add(new Packet { Data = buffer, Length = data.Length, DeliverAt = at, Order = _order++ });
        }

        void Recycle(byte[] buffer) => _pool.Push(buffer);

        double NextDouble()
        {
            // xorshift32
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / (double)0x1000000;
        }
    }
}
