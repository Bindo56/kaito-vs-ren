using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ConceptHaus.Fighting.Net.Ugs
{
    /// <summary>
    /// <see cref="ILobbyService"/> on Unity Multiplayer Services sessions. A room is a two-player session:
    /// indexed properties make it searchable, player properties carry the fighter and ready flag, and the
    /// host's match property carries the <see cref="MatchTicket"/>. The room opens without a gameplay
    /// connection; the host adds the Relay one (<see cref="RelayLink"/>) when the first match starts, and the
    /// session connects the guest to it.
    /// </summary>
    public sealed class UgsLobbyService : ILobbyService
    {
        const string VersionKey = "ver", HostNameKey = "host", MatchKey = "match";
        const string NameKey = "name", CharacterKey = "char", ReadyKey = "ready";
        const int BrowseCount = 20;

        readonly string _version;
        ISession _session;
        Task _signIn;
        RelayLink _link = new RelayLink();

        public LobbyRoom Room { get; private set; }
        public IOnlineLink Link => _link;
        public event Action<LobbyRoom> RoomChanged;
        public event Action<string> RoomClosed;

        /// <param name="version">Only builds with the same version can see or join each other.</param>
        public UgsLobbyService(string version)
        {
            _version = version;
        }

        // ------------------------------------------------------------------ sign in

        public Task SignInAsync()
        {
            if (_signIn == null || _signIn.IsFaulted || _signIn.IsCanceled) _signIn = Guard(SignInOnce);
            return _signIn;
        }

        static async Task SignInOnce()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(PlayerProfile.Pick()));
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            await LeaveOldRooms();
        }

        /// <summary>
        /// A crash leaves this player listed in the old room, and quick match could then pick it. Sessions can
        /// only leave a room they have joined, so this goes to the lobby service directly.
        /// </summary>
        static async Task LeaveOldRooms()
        {
            try
            {
                foreach (string id in await MultiplayerService.Instance.GetJoinedSessionIdsAsync())
                    await Unity.Services.Lobbies.LobbyService.Instance.RemovePlayerAsync(id, AuthenticationService.Instance.PlayerId);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not leave an old room; it will time out by itself. " + e.Message);
            }
        }

        // ------------------------------------------------------------------ find, create, join

        public Task<IReadOnlyList<LobbyInfo>> SearchAsync() => Guard<IReadOnlyList<LobbyInfo>>(async () =>
        {
            var results = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions
            {
                Count = BrowseCount,
                FilterOptions = OpenRooms(),
                SortOptions = new List<SortOption> { new SortOption(SortOrder.Descending, SortField.CreationTime) },
            });
            var rooms = new List<LobbyInfo>();
            foreach (var s in results.Sessions)
                rooms.Add(new LobbyInfo { Id = s.Id, Name = s.Name, HostName = Value(s.Properties, HostNameKey) });
            return rooms;
        });

        public Task<LobbyRoom> CreateAsync(string roomName, bool isPrivate, string playerName) => Guard(async () =>
            Enter(await MultiplayerService.Instance.CreateSessionAsync(RoomOptions(roomName, isPrivate, playerName))));

        public Task<LobbyRoom> JoinAsync(string roomId, string playerName) => Guard(async () =>
            await EnterChecked(await MultiplayerService.Instance.JoinSessionByIdAsync(roomId, JoinOptions(playerName))));

        public Task<LobbyRoom> JoinByCodeAsync(string code, string playerName) => Guard(async () =>
        {
            ISession session;
            try
            {
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code, JoinOptions(playerName));
            }
            catch (SessionException e) when (e.Error == SessionError.Unknown)
            {
                // The service reports a mistyped code and a full room the same way.
                throw new LobbyException("That code did not work. Check it for typing mistakes, or the room may be full.", e);
            }
            return await EnterChecked(session);
        });

        public Task<LobbyRoom> QuickMatchAsync(string playerName) => Guard(async () =>
        {
            var quick = new QuickJoinOptions { Filters = OpenRooms(), CreateSession = true };
            return Enter(await MultiplayerService.Instance.MatchmakeSessionAsync(quick,
                RoomOptions(playerName + "'s room", false, playerName)));
        });

        List<FilterOption> OpenRooms() => new List<FilterOption>
        {
            new FilterOption(FilterField.StringIndex1, _version, FilterOperation.Equal),
            new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater),
        };

        SessionOptions RoomOptions(string roomName, bool isPrivate, string playerName) => new SessionOptions
        {
            Name = roomName,
            MaxPlayers = LobbyRoom.MaxPlayers,
            IsPrivate = isPrivate,
            SessionProperties = new Dictionary<string, SessionProperty>
            {
                [VersionKey] = new SessionProperty(_version, VisibilityPropertyOptions.Public, PropertyIndex.String1),
                [HostNameKey] = new SessionProperty(playerName, VisibilityPropertyOptions.Public),
            },
            PlayerProperties = NewPlayer(playerName),
        }.WithNetworkHandler(NewLink());

        JoinSessionOptions JoinOptions(string playerName) =>
            new JoinSessionOptions { PlayerProperties = NewPlayer(playerName) }.WithNetworkHandler(NewLink());

        /// <summary>One link per room, so an old session shutting down late cannot close a new room's connection.</summary>
        RelayLink NewLink() => _link = new RelayLink();

        static Dictionary<string, PlayerProperty> NewPlayer(string playerName) => new Dictionary<string, PlayerProperty>
        {
            [NameKey] = new PlayerProperty(playerName, VisibilityPropertyOptions.Member),
        };

        // ------------------------------------------------------------------ in the room

        public Task SetChoiceAsync(string character, bool ready) => Guard(async () =>
        {
            var session = Joined();
            session.CurrentPlayer.SetProperty(CharacterKey, new PlayerProperty(character, VisibilityPropertyOptions.Member));
            session.CurrentPlayer.SetProperty(ReadyKey, new PlayerProperty(ready ? "1" : "0", VisibilityPropertyOptions.Member));
            await session.SaveCurrentPlayerDataAsync();
            Refresh();
        });

        uint? _lastSeed;

        public Task StartMatchAsync() => Guard(async () =>
        {
            Joined();
            if (!Room.CanStart) throw new LobbyException("Both players must be ready first.");
            uint seed = MatchTicket.NextSeed((uint)Guid.NewGuid().GetHashCode(), _lastSeed);
            _lastSeed = seed;
            var ticket = MatchTicket.For(Room, seed);
            if (!_link.IsHosting || !_link.IsConnected) await OpenConnection();
            await SaveMatch(ticket.Encode());
        });

        /// <summary>
        /// Starts Relay from this machine. Also replaces a connection left by a host who went away, or one
        /// that dropped: the session notices the new one and the guest reconnects.
        /// </summary>
        async Task OpenConnection()
        {
            var network = Joined().AsHost().Network;
            if (network.State == NetworkState.Started) await network.StopNetworkAsync();
            await network.StartRelayNetworkAsync(RelayNetworkOptions.Default);
        }

        public Task ClearMatchAsync() => Guard(() => SaveMatch(""));

        async Task SaveMatch(string ticket)
        {
            var host = Joined().AsHost();
            host.SetProperty(MatchKey, new SessionProperty(ticket, VisibilityPropertyOptions.Member));
            await host.SavePropertiesAsync();
            Refresh();
        }

        public Task LeaveAsync() => Guard(async () =>
        {
            var session = Forget();
            if (session != null) await session.LeaveAsync();
        });

        ISession Joined() => _session ?? throw new LobbyException("You are not in a room.");

        /// <summary>A code or id can lead to a room on another build, which search would have filtered out.</summary>
        async Task<LobbyRoom> EnterChecked(ISession session)
        {
            if (Value(session.Properties, VersionKey) == _version) return Enter(session);
            await session.LeaveAsync();
            throw new LobbyException("That room is running a different version of the game.");
        }

        LobbyRoom Enter(ISession session)
        {
            Forget();
            _session = session;
            session.Changed += Refresh;
            session.RemovedFromSession += OnRemoved;
            session.Deleted += OnDeleted;
            Room = Snapshot(session);
            return Room;
        }

        ISession Forget()
        {
            var session = _session;
            if (session != null)
            {
                session.Changed -= Refresh;
                session.RemovedFromSession -= OnRemoved;
                session.Deleted -= OnDeleted;
            }
            _session = null;
            Room = null;
            return session;
        }

        void OnRemoved() => Close("You are no longer in the room.");
        void OnDeleted() => Close("The room was closed.");

        void Close(string reason)
        {
            Forget();
            RoomClosed?.Invoke(reason);
        }

        void Refresh()
        {
            if (_session == null) return; // left while a save was on its way
            Room = Snapshot(_session);
            RoomChanged?.Invoke(Room);
        }

        static LobbyRoom Snapshot(ISession session)
        {
            var players = new List<LobbyPlayer>();
            foreach (var p in session.Players)
            {
                var player = new LobbyPlayer
                {
                    Id = p.Id,
                    Name = LobbyText.CleanName(Value(p.Properties, NameKey), "Player"),
                    Character = Value(p.Properties, CharacterKey),
                    Ready = Value(p.Properties, ReadyKey) == "1",
                    IsHost = p.Id == session.Host,
                    IsLocal = p.Id == session.CurrentPlayer?.Id,
                };
                if (player.IsHost) players.Insert(0, player);
                else players.Add(player);
            }

            var room = new LobbyRoom
            {
                Id = session.Id,
                Name = LobbyText.CleanName(session.Name, "Room"),
                Code = session.Code,
                IsPrivate = session.IsPrivate,
                IsHost = session.IsHost,
                Players = players,
            };
            // A ticket from before someone left or changed their mind no longer stands.
            var match = MatchTicket.Decode(Value(session.Properties, MatchKey));
            if (match != null && room.EveryoneReady && players.TrueForAll(p => match.SideOf(p.Id) != 0)) room.Match = match;
            return room;
        }

        static string Value(IReadOnlyDictionary<string, SessionProperty> properties, string key) =>
            properties != null && properties.TryGetValue(key, out var p) ? p?.Value : null;

        static string Value(IReadOnlyDictionary<string, PlayerProperty> properties, string key) =>
            properties != null && properties.TryGetValue(key, out var p) ? p?.Value : null;

        // ------------------------------------------------------------------ errors

        static Task Guard(Func<Task> action) => Guard(async () => { await action(); return true; });

        static async Task<T> Guard<T>(Func<Task<T>> action)
        {
            try
            {
                return await action();
            }
            catch (LobbyException)
            {
                throw;
            }
            catch (SessionException e)
            {
                Debug.LogWarning(e);
                throw new LobbyException(Explain(e.Error), e);
            }
            catch (Exception e) when (e is RequestFailedException || e is ServicesInitializationException)
            {
                Debug.LogWarning(e);
                throw new LobbyException("Could not reach the online service. Check your internet connection.", e);
            }
        }

        static string Explain(SessionError error)
        {
            switch (error)
            {
                case SessionError.SessionNotFound:
                case SessionError.SessionDeleted:
                case SessionError.InvalidSessionIdentifier:
                case SessionError.InvalidParameter:
                    return "That room was not found. It may have closed, or the code may be wrong.";
                case SessionError.Forbidden:
                case SessionError.SessionConflict:
                    return "That room is full or closed.";
                case SessionError.RateLimitExceeded:
                    return "Too many requests. Wait a few seconds and try again.";
                case SessionError.NotAuthorized:
                    return "Sign-in expired. Go back and try again.";
                default:
                    return "That did not work. The room may be full, or the connection may have dropped.";
            }
        }
    }
}
