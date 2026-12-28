using System;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// Holds a match back until both machines know about it. The host has its ticket at once and the guest a moment later;
    /// each says hello until it hears the other, so that both begin the entrance within one trip of a packet.
    /// </summary>
    public sealed class MatchGreeting
    {
        readonly MatchLink _link;
        readonly byte[] _hello = { (byte)MessageType.Hello };
        readonly byte[] _buffer = new byte[512];

        public uint Seed { get; }

        public MatchGreeting(IPeerLink link, uint matchSeed)
        {
            Seed = matchSeed;
            _link = new MatchLink(link, matchSeed);
        }

        /// <summary>
        /// Call once per picture while waiting. True once the other machine has been heard in this match. What it sends
        /// in the fight counts as well: inputs are sent again until they are acknowledged, so none are lost here.
        /// </summary>
        public bool Heard()
        {
            _link.Send(new ReadOnlySpan<byte>(_hello), false);
            return _link.TryReceive(_buffer, out _);
        }
    }
}
