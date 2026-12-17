using System;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// A connection to the other player: the only thing <see cref="RollbackSession"/> needs from a network
    /// backend. Unreliable packets may be lost, duplicated or reordered; reliable ones arrive once, in order.
    /// Implemented over Relay for online play and by <see cref="LoopbackNetwork"/> in tests.
    /// </summary>
    public interface IPeerLink
    {
        bool IsConnected { get; }
        void Send(ReadOnlySpan<byte> packet, bool reliable);
        bool TryReceive(Span<byte> buffer, out int length);
    }
}
