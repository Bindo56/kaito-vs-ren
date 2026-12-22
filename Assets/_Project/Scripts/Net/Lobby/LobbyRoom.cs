using System.Collections.Generic;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>A room in the browse list, before joining it.</summary>
    public sealed class LobbyInfo
    {
        public string Id;
        public string Name;
        public string HostName;
    }

    /// <summary>One player in a room. The character is the player's request; the host's match ticket confirms it.</summary>
    public sealed class LobbyPlayer
    {
        public string Id;
        public string Name;
        public string Character;
        public bool Ready;
        public bool IsHost;
        public bool IsLocal;
    }

    /// <summary>A snapshot of the room this player is in. A new one arrives with every change.</summary>
    public sealed class LobbyRoom
    {
        public const int MaxPlayers = 2;

        public string Id;
        public string Name;
        public string Code;
        public bool IsPrivate;
        /// <summary>True on the machine that hosts the room, which decides when the match starts.</summary>
        public bool IsHost;
        /// <summary>Host first.</summary>
        public IReadOnlyList<LobbyPlayer> Players = new LobbyPlayer[0];
        /// <summary>Set by the host once the match is agreed, otherwise null.</summary>
        public MatchTicket Match;

        public LobbyPlayer Local
        {
            get
            {
                foreach (var p in Players)
                    if (p.IsLocal) return p;
                return null;
            }
        }

        public bool IsFull => Players.Count >= MaxPlayers;

        public bool EveryoneReady
        {
            get
            {
                if (!IsFull) return false;
                foreach (var p in Players)
                    if (!p.Ready || string.IsNullOrEmpty(p.Character)) return false;
                return true;
            }
        }

        public bool CanStart => IsHost && Match == null && EveryoneReady;
    }
}
