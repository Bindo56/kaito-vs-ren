using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Net.Ugs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The online screens: quick match, create, browse and join by code, then the room where both players
    /// pick a fighter and ready up. An agreed <see cref="MatchTicket"/> plus a live connection starts the fight.
    /// <see cref="GameFlow"/> owns the canvas; this only fills it.
    /// </summary>
    public sealed class OnlineMenu : MonoBehaviour
    {
        const string NamePref = "online.playerName";
        const int VisibleRooms = 6;
        const string MatchScreen = "Online Match";
        const float ConnectSeconds = 25f;
        const int WaitingTicks = 60;

        GameFlow _flow;
        ILobbyService _lobby;
        string _playerName;
        int _operation;         // rises with every online call and cancel, so late answers can be told apart
        Task _last = Task.CompletedTask;
        bool _roomBusy;
        bool _startShown;       // START MATCH was on the last room screen
        bool _quitting;
        MatchTicket _match;      // the match being fought or whose result is showing
        uint _playedSeed;       // the last match started, so its ticket is not started twice
        float _connectUntil;
        MatchGreeting _greeting;
        Text _waiting;

        /// <summary>The room this player is in, or null.</summary>
        public LobbyRoom Room => _lobby?.Room;
        public ILobbyService Lobby => _lobby;

        public static OnlineMenu Create(GameFlow flow, ILobbyService lobby = null)
        {
            var menu = flow.gameObject.AddComponent<OnlineMenu>();
            menu._flow = flow;
            menu._lobby = lobby ?? new UgsLobbyService(Application.version + "-" + flow.Runner.Fingerprint());
            menu._lobby.RoomChanged += menu.OnRoomChanged;
            menu._lobby.RoomClosed += menu.OnRoomClosed;
            menu._playerName = PlayerPrefs.GetString(NamePref, "Player " + UnityEngine.Random.Range(1000, 10000));
            Application.wantsToQuit += menu.OnWantsToQuit;
            return menu;
        }

        /// <summary>A text box takes every key while typing, so a pad needs its own way out.</summary>
        void Update()
        {
            if (Gamepad.current == null || !Gamepad.current.buttonEast.wasPressedThisFrame) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.TryGetComponent(out InputField field) && field.isFocused) field.DeactivateInputField();
        }

        void LateUpdate()
        {
            // Also carries the fight's packets of this frame out: the match loop has already run.
            _lobby.Link.Pump();
            if (_match != null) WatchFight();
            else if (_flow.IsOpen(MatchScreen)) WaitForConnection();
        }

        void WaitForConnection()
        {
            var room = _lobby.Room;
            var match = NextMatch(room);
            if (match == null) return;
            if (_greeting == null || _greeting.Seed != match.Seed) _greeting = new MatchGreeting(_lobby.Link, match.Seed);
            if (_lobby.Link.IsConnected && _greeting.Heard())
            {
                _match = match;
                _playedSeed = match.Seed;
                _flow.StartOnlineMatch(match, _lobby.Link, match.SideOf(room.Local.Id));
            }
            else if (Time.unscaledTime > _connectUntil)
            {
                _playedSeed = match.Seed;
                BackToRoom(false, "Could not connect to the other player. Please try again.");
            }
        }

        void WatchFight()
        {
            bool fighting = _flow.Current == GameFlow.Screen.Fight || _flow.Current == GameFlow.Screen.Paused;
            if (fighting && !_lobby.Link.IsConnected)
            {
                EndFight();
                ShowError("The other player left the match.", () => BackToRoom(false));
                return;
            }
            if (_flow.Current == GameFlow.Screen.Results && NextMatch(_lobby.Room) != null)
            {
                // The host started again before this player left the results.
                EndFight();
                ShowRoom();
                return;
            }
            var session = _flow.Runner.Session;
            bool waiting = fighting && !_flow.Runner.InIntro && session != null && session.Stats.TicksSinceReceive > WaitingTicks;
            if (waiting && _waiting == null) _waiting = _flow.Notice("Waiting for the other player...");
            else if (!waiting && _waiting != null) HideWaiting();
        }

        void HideWaiting()
        {
            if (_waiting != null) Destroy(_waiting.gameObject);
            _waiting = null;
        }

        void EndFight()
        {
            HideWaiting();
            _match = null;
            _flow.Runner.StopOnline();
        }

        /// <summary>The room's match, unless it is the one that was just played.</summary>
        MatchTicket NextMatch(LobbyRoom room) => room?.Match != null && room.Match.Seed != _playedSeed ? room.Match : null;

        /// <summary>A finished match clears READY, so the next one waits until both players choose to go on.</summary>
        async void StandDown()
        {
            string fighter = _lobby.Room?.Local?.Character;
            if (string.IsNullOrEmpty(fighter)) return;
            var previous = _last;
            var finished = new TaskCompletionSource<bool>();
            _last = finished.Task;
            try
            {
                await previous;
                await _lobby.SetChoiceAsync(fighter, false);
            }
            catch (LobbyException e)
            {
                Debug.LogWarning("Could not clear READY after the match. " + e.Message);
            }
            finally
            {
                finished.SetResult(true);
            }
        }

        internal void AddResultButtons(Transform screen)
        {
            StandDown();
            var again = UiKit.Button(screen, "REMATCH", () => BackToRoom(true));
            UiKit.Button(screen, "BACK TO ROOM", () => BackToRoom(false));
            UiKit.Button(screen, "LEAVE ROOM", LeaveRoom);
            UiKit.Select(again);
        }

        /// <summary>Back in the room, already ready for a rematch or free to change fighter.</summary>
        void BackToRoom(bool ready, string message = null)
        {
            EndFight();
            var room = _lobby.Room;
            if (room == null)
            {
                ShowMenu();
                return;
            }
            string fighter = room.Local?.Character;
            Run("BACK TO ROOM", async () =>
            {
                if (_lobby.Room.IsHost) await _lobby.ClearMatchAsync();
                if (!string.IsNullOrEmpty(fighter)) await _lobby.SetChoiceAsync(fighter, ready);
            }, () => ShowRoom(message), () => ShowMenu());
        }

        void OnDestroy()
        {
            Application.wantsToQuit -= OnWantsToQuit;
            if (_lobby == null) return;
            _lobby.RoomChanged -= OnRoomChanged;
            _lobby.RoomClosed -= OnRoomClosed;
            if (_lobby.Room != null) _ = LeaveQuietly();
        }

        /// <summary>Leaves the room before the game closes, so it does not linger in other players' lists.</summary>
        bool OnWantsToQuit()
        {
            if (_quitting || _lobby.Room == null) return true;
            _quitting = true;
            LeaveThenQuit();
            return false;
        }

        async void LeaveThenQuit()
        {
            await Task.WhenAny(LeaveQuietly(), Task.Delay(2000));
            Application.Quit();
        }

        async Task LeaveQuietly()
        {
            try
            {
                await _lobby.LeaveAsync();
            }
            catch (LobbyException e)
            {
                Debug.LogWarning("Leaving the room failed; it will time out by itself. " + e.Message);
            }
        }

        // ------------------------------------------------------------------ online calls

        /// <summary>Signs in, then opens the online menu.</summary>
        public void Enter()
        {
            // The room is kept alive by regular messages, which must go on while the window is in the background.
            Application.runInBackground = true;
            Run("CONNECTING", () => _lobby.SignInAsync(), () => ShowMenu(), _flow.ShowTitle);
        }

        internal void LeaveRoom()
        {
            EndFight();
            Leave();
        }

        void Leave() => Run("LEAVING", () => _lobby.LeaveAsync(), () => ShowMenu(), () => ShowMenu());

        void EnterRoom(string title, Func<Task> join) => Run(title, join, ShowRoom, () => ShowMenu());

        /// <summary>
        /// Shows a waiting screen while the call runs. Cancel returns at once; if the call then turns out to
        /// have entered a room, that room is left again before the next call begins.
        /// </summary>
        /// <param name="cancelled">Where CANCEL leads, if not to the same place as an error.</param>
        async void Run(string title, Func<Task> call, Action done, Action back, Action cancelled = null)
        {
            int operation = ++_operation;
            void Cancel()
            {
                _operation++;
                (cancelled ?? back)();
            }
            var s = Open(title, Cancel);
            UiKit.Label(s, title + "...", 60, UiKit.Accent);
            UiKit.Select(UiKit.Button(s, "CANCEL", NotAtOnce(Cancel)));

            string error = null;
            var previous = _last;
            var finished = new TaskCompletionSource<bool>();
            _last = finished.Task;
            try
            {
                await previous;
                if (operation == _operation) await call();
                if (this == null || operation != _operation)
                {
                    if (_lobby.Room != null) await LeaveQuietly();
                    return;
                }
            }
            catch (LobbyException e)
            {
                error = e.Message;
            }
            finally
            {
                finished.SetResult(true);
            }
            if (this == null || operation != _operation) return;
            if (error == null) done();
            else ShowError(error, back);
        }

        /// <summary>A change inside the room: no waiting screen, and one at a time.</summary>
        async void Change(Func<Task> call)
        {
            if (_roomBusy) return;
            _roomBusy = true;
            string error = null;
            try
            {
                await call();
            }
            catch (LobbyException e)
            {
                error = e.Message;
            }
            _roomBusy = false;
            if (this != null && error != null && _lobby.Room != null) ShowRoom(error);
        }

        // ------------------------------------------------------------------ screens

        /// <param name="back">Where Esc and B lead. None in a room: leaving it takes the button.</param>
        RectTransform Open(string name, Action back = null)
        {
            var s = _flow.Open("Online " + name, GameFlow.Screen.Online);
            _flow.BackLeadsTo(back);
            return s;
        }

        void ShowError(string message, Action back)
        {
            var s = Open("Error", back);
            UiKit.Label(s, "ONLINE", 72, UiKit.Accent);
            UiKit.Label(s, message, 34, UiKit.Ink, 1400f, 100f);
            UiKit.Select(UiKit.Button(s, "BACK", back));
        }

        void ShowMenu()
        {
            var s = Open("Menu", _flow.ShowTitle);
            UiKit.Label(s, "ONLINE", 72, UiKit.Accent);
            UiKit.Label(s, "YOUR NAME", 26, UiKit.Ink);
            UiKit.Input(s, _playerName, LobbyText.MaxNameLength, SetPlayerName);
            var first = UiKit.Button(s, "QUICK MATCH", () => EnterRoom("FINDING A MATCH", () => _lobby.QuickMatchAsync(_playerName)));
            UiKit.Button(s, "CREATE ROOM", ShowCreate);
            UiKit.Button(s, "BROWSE ROOMS", Browse);
            UiKit.Button(s, "JOIN BY CODE", ShowCode);
            UiKit.Button(s, "BACK", _flow.ShowTitle);
            UiKit.Select(first);
        }

        void SetPlayerName(string text)
        {
            _playerName = LobbyText.CleanName(text, _playerName);
            PlayerPrefs.SetString(NamePref, _playerName);
        }

        void ShowCreate()
        {
            string fallback = LobbyText.CleanName(_playerName + "'s room", "Room");
            string roomName = fallback;
            var s = Open("Create", ShowMenu);
            UiKit.Label(s, "CREATE ROOM", 72, UiKit.Accent);
            UiKit.Label(s, "ROOM NAME", 26, UiKit.Ink);
            UiKit.Input(s, roomName, LobbyText.MaxNameLength, t => roomName = LobbyText.CleanName(t, fallback));
            var first = UiKit.Button(s, "PUBLIC  (anyone can find it)", () => Create(roomName, false), 640f);
            UiKit.Button(s, "PRIVATE  (join by code only)", () => Create(roomName, true), 640f);
            UiKit.Button(s, "BACK", ShowMenu);
            UiKit.Select(first);
        }

        void Create(string roomName, bool isPrivate) =>
            EnterRoom("CREATING ROOM", () => _lobby.CreateAsync(roomName, isPrivate, _playerName));

        void Browse()
        {
            IReadOnlyList<LobbyInfo> rooms = null;
            Run("SEARCHING", async () => rooms = await _lobby.SearchAsync(), () => ShowRooms(rooms), ShowMenu);
        }

        void ShowRooms(IReadOnlyList<LobbyInfo> rooms)
        {
            var s = Open("Rooms", ShowMenu);
            UiKit.Label(s, "OPEN ROOMS", 72, UiKit.Accent);
            if (rooms.Count == 0) UiKit.Label(s, "Nobody is waiting right now. Create a room and it will show up here.", 30, UiKit.Ink);
            Button first = null;
            for (int i = 0; i < Mathf.Min(rooms.Count, VisibleRooms); i++)
            {
                string id = rooms[i].Id;
                string label = LobbyText.CleanName(rooms[i].Name, "Room") + "   ·   " + LobbyText.CleanName(rooms[i].HostName, "Player");
                var b = UiKit.Button(s, label, () => EnterRoom("JOINING", () => _lobby.JoinAsync(id, _playerName)), 1000f);
                if (first == null) first = b;
            }
            if (rooms.Count > VisibleRooms) UiKit.Label(s, $"and {rooms.Count - VisibleRooms} more", 24, UiKit.Ink);
            var refresh = UiKit.Button(s, "REFRESH", Browse);
            UiKit.Button(s, "BACK", ShowMenu);
            UiKit.Select(first != null ? first : refresh);
        }

        void ShowCode()
        {
            string code = "";
            var s = Open("Code", ShowMenu);
            UiKit.Label(s, "JOIN BY CODE", 72, UiKit.Accent);
            UiKit.Label(s, "Ask the other player for the code shown in their room.", 28, UiKit.Ink);
            var input = UiKit.Input(s, "", 12, t => code = LobbyText.CleanCode(t));
            void Join()
            {
                if (code.Length > 0) EnterRoom("JOINING", () => _lobby.JoinByCodeAsync(code, _playerName));
                else input.ActivateInputField();
            }
            input.onSubmit.AddListener(_ => Join());
            UiKit.Button(s, "JOIN", Join);
            UiKit.Button(s, "BACK", ShowMenu);
            input.ActivateInputField();
        }

        void ShowRoom() => ShowRoom(null);

        void ShowRoom(string error)
        {
            var room = _lobby.Room;
            if (room == null) return; // closed while the screen was on its way
            if (NextMatch(room) != null)
            {
                if (!_flow.IsOpen(MatchScreen)) ShowMatch(room);
                return;
            }

            // Every change rebuilds the screen, so keep the cursor on the button it was on.
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            string selectedName = selected != null ? selected.name : null;

            var me = room.Local;
            string fighter = string.IsNullOrEmpty(me?.Character) ? DefaultFighter(room) : me.Character;
            bool ready = me != null && me.Ready;

            var s = Open("Room");
            UiKit.Label(s, room.Name, 60, UiKit.Accent);
            UiKit.Label(s, (room.IsPrivate ? "PRIVATE" : "PUBLIC") + "   ·   CODE  " + room.Code, 36, UiKit.Ink);
            for (int i = 0; i < LobbyRoom.MaxPlayers; i++)
                UiKit.Label(s, i < room.Players.Count ? Describe(room.Players[i]) : "Waiting for an opponent...", 36,
                    i < room.Players.Count && room.Players[i].Ready ? UiKit.Accent : UiKit.Ink);
            if (error != null) UiKit.Label(s, error, 26, new Color(1f, 0.45f, 0.4f));

            var buttons = new List<Button>();
            if (room.CanStart)
                buttons.Add(Named("Start", UiKit.Button(s, "START MATCH", () => Run("STARTING", _lobby.StartMatchAsync, ShowRoom, ShowRoom, ShowMenu), 560f)));
            else if (room.EveryoneReady)
                UiKit.Label(s, "Waiting for the host to start.", 28, UiKit.Ink);
            buttons.Add(Named("Ready", UiKit.Button(s, ready ? "NOT READY" : "READY",
                () => Change(() => _lobby.SetChoiceAsync(fighter, !ready)), 560f)));
            if (!ready)
                buttons.Add(Named("Fighter", UiKit.Button(s, "FIGHTER: " + fighter.ToUpperInvariant(),
                    () => Change(() => _lobby.SetChoiceAsync(NextFighter(fighter), false)), 560f)));
            buttons.Add(Named("Leave", UiKit.Button(s, "LEAVE ROOM", Leave, 560f)));

            // START takes the cursor when it appears; otherwise the cursor would sit on NOT READY.
            bool startAppeared = room.CanStart && !_startShown;
            _startShown = room.CanStart;
            UiKit.Select((startAppeared ? null : buttons.Find(b => b.name == selectedName)) ?? buttons[0]);
        }

        void ShowMatch(LobbyRoom room)
        {
            var match = room.Match;
            _connectUntil = Time.unscaledTime + ConnectSeconds;
            var s = Open("Match");
            UiKit.Label(s, "CONNECTING", 72, UiKit.Accent);
            UiKit.Label(s, NameOf(room, match.P1Id) + "   ·   " + match.P1Character.ToUpperInvariant(), 52, new Color(0.45f, 0.7f, 1f));
            UiKit.Label(s, "VS", 80, UiKit.Accent);
            UiKit.Label(s, NameOf(room, match.P2Id) + "   ·   " + match.P2Character.ToUpperInvariant(), 52, new Color(1f, 0.45f, 0.4f));
            UiKit.Label(s, "You are player " + match.SideOf(room.Local?.Id) + ".", 28, UiKit.Ink);
            UiKit.Select(UiKit.Button(s, "LEAVE ROOM", NotAtOnce(Leave)));
        }

        void OnRoomChanged(LobbyRoom room)
        {
            // While a waiting screen is up, its own ending decides what comes next.
            if (_flow.Current == GameFlow.Screen.Online && _flow.IsOpen("Online Room", MatchScreen)) ShowRoom();
        }

        void OnRoomClosed(string reason)
        {
            if (_flow.Current == GameFlow.Screen.Online) ShowError(reason, ShowMenu);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// For the only button of a screen that opens by itself, or in place of another: a second press of the button that was there,
        /// or a press meant to skip the entrance, must not leave the match.
        /// </summary>
        static Action NotAtOnce(Action action)
        {
            const float Quiet = 1f; // without a press before one counts: a button that is hammered does nothing
            float from = Time.unscaledTime + Quiet;
            return () =>
            {
                bool meant = Time.unscaledTime >= from;
                from = Time.unscaledTime + Quiet;
                if (meant) action();
            };
        }

        static Button Named(string name, Button b)
        {
            b.name = name;
            return b;
        }

        static string Describe(LobbyPlayer p) =>
            p.Name + (p.IsLocal ? " (you)" : "") + (p.IsHost ? "  ·  host" : "") + "   ·   " +
            (string.IsNullOrEmpty(p.Character) ? "choosing" : p.Character.ToUpperInvariant()) + (p.Ready ? "   ·   READY" : "");

        static string NameOf(LobbyRoom room, string playerId)
        {
            foreach (var p in room.Players)
                if (p.Id == playerId) return p.Name;
            return "Player";
        }

        /// <summary>The host starts on the first fighter and the guest on the second, for a varied match by default.</summary>
        string DefaultFighter(LobbyRoom room) => _flow.FighterName(room.IsHost ? 0 : 1);

        string NextFighter(string current)
        {
            int count = Mathf.Max(_flow.FighterCount, 2);
            for (int i = 0; i < count; i++)
                if (_flow.FighterName(i) == current) return _flow.FighterName((i + 1) % count);
            return _flow.FighterName(0);
        }
    }
}
