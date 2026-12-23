using System;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// One match's share of a connection that outlives it. Every packet carries the match's tag, so late
    /// packets from the previous match cannot be taken for frames of a rematch.
    /// </summary>
    public sealed class MatchLink : IPeerLink
    {
        const int TagSize = 2;
        const int MaxPacket = 512;

        readonly IPeerLink _link;
        readonly byte _tag0, _tag1;
        readonly byte[] _send = new byte[MaxPacket];
        readonly byte[] _receive = new byte[MaxPacket];

        public MatchLink(IPeerLink link, uint matchSeed)
        {
            _link = link;
            uint tag = matchSeed ^ (matchSeed >> 16);
            _tag0 = (byte)tag;
            _tag1 = (byte)(tag >> 8);
        }

        public bool IsConnected => _link.IsConnected;

        public void Send(ReadOnlySpan<byte> packet, bool reliable)
        {
            _send[0] = _tag0;
            _send[1] = _tag1;
            packet.CopyTo(_send.AsSpan(TagSize));
            _link.Send(new ReadOnlySpan<byte>(_send, 0, packet.Length + TagSize), reliable);
        }

        public bool TryReceive(Span<byte> buffer, out int length)
        {
            while (_link.TryReceive(_receive, out int received))
            {
                if (received < TagSize || _receive[0] != _tag0 || _receive[1] != _tag1) continue;
                length = received - TagSize;
                if (length > buffer.Length) continue;
                _receive.AsSpan(TagSize, length).CopyTo(buffer);
                return true;
            }
            length = 0;
            return false;
        }
    }
}
