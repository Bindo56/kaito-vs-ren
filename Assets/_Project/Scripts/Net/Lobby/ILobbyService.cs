using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// Finding an opponent: sign in, then create, browse or join a two-player room and agree on a match.
    /// Every call throws <see cref="LobbyException"/>, whose message can be shown to the player.
    /// </summary>
    public interface ILobbyService
    {
        /// <summary>The room this player is in, or null.</summary>
        LobbyRoom Room { get; }

        /// <summary>The connection to the other player. Opens when the host starts the first match and lasts as long as the room.</summary>
        IOnlineLink Link { get; }

        /// <summary>Players, fighters, ready flags or the match changed.</summary>
        event Action<LobbyRoom> RoomChanged;
        /// <summary>The room ended without this player asking: closed, removed or lost. Carries the reason.</summary>
        event Action<string> RoomClosed;

        /// <summary>Safe to call again; does nothing once signed in.</summary>
        Task SignInAsync();
        Task<IReadOnlyList<LobbyInfo>> SearchAsync();
        Task<LobbyRoom> CreateAsync(string roomName, bool isPrivate, string playerName);
        Task<LobbyRoom> JoinAsync(string roomId, string playerName);
        Task<LobbyRoom> JoinByCodeAsync(string code, string playerName);
        /// <summary>Joins anyone waiting on the same build, or opens a public room when nobody is.</summary>
        Task<LobbyRoom> QuickMatchAsync(string playerName);
        Task SetChoiceAsync(string character, bool ready);
        /// <summary>Host only, once everyone is ready. Opens <see cref="Link"/> if needed, then publishes the match.</summary>
        Task StartMatchAsync();
        /// <summary>Host only: clears the match so the room can agree on another.</summary>
        Task ClearMatchAsync();
        /// <summary>Does nothing when not in a room.</summary>
        Task LeaveAsync();
    }

    public sealed class LobbyException : Exception
    {
        public LobbyException(string message, Exception inner = null) : base(message, inner) { }
    }
}
