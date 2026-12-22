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
    /// pick a fighter and ready up. It ends with an agreed <see cref="MatchTicket"/>, which the online fight
    /// will start from. <see cref="GameFlow"/> owns the canvas; this only fills it.
    /// </summary>
    public sealed class OnlineMenu : MonoBehaviour
    {
        const string NamePref = "online.playerName";
        const int VisibleRooms = 6;

        GameFlow _flow;
        ILobbyService _lobby;
        string _playerName;
        int _operation;         // rises with every online call and cancel, so late answers can be told apart
        Task _last = Task.CompletedTask;
        bool _roomBusy;
        bool _startShown;       // START MATCH was on the last room screen
        bool _quitting;

        /// <summary>The room this player is in, or null.</summary>
        public LobbyRoom Room => _lobby?.Room;
        public ILobbyService Lobby => _lobby;

        public static OnlineMenu Create(GameFlow flow, ILobbyService lobby = null)
        {
            var menu = flow.gameObject.AddComponent<OnlineMenu>();
            menu._flow = flow;
            menu._lobby = lobby ?? new UgsLobbyService(Application.version);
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
            Run("CONNECTING", () => _lobby.SignInAsync(), () => ShowMenu(), _flow.ShowModeSelect);
        }

        void Leave() => Run("LEAVING", () => _lobby.LeaveAsync(), () => ShowMenu(), () => ShowMenu());

        void EnterRoom(string title, Func<Task> join) => Run(title, join, ShowRoom, () => ShowMenu());

        /// <summary>
        /// Shows a waiting screen while the call runs. Cancel returns at once; if the call then turns out to
        /// have entered a room, that room is left again before the next call begins.
        /// </summary>
        async void Run(string title, Func<Task> call, Action done, Action back)
        {
            int operation = ++_operation;
            var s = Open(title);
            UiKit.Label(s, title + "...", 60, UiKit.Accent);
            UiKit.Select(UiKit.Button(s, "CANCEL", () => { _operation++; back(); }));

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

        RectTransform Open(string name) => _flow.Open("Online " + name, GameFlow.Screen.Online);

        void ShowError(string message, Action back)
        {
            var s = Open("Error");
            UiKit.Label(s, "ONLINE", 72, UiKit.Accent);
            UiKit.Label(s, message, 34, UiKit.Ink, 1400f, 100f);
            UiKit.Select(UiKit.Button(s, "BACK", back));
        }

        void ShowMenu()
        {
            var s = Open("Menu");
            UiKit.Label(s, "ONLINE", 72, UiKit.Accent);
            UiKit.Label(s, "YOUR NAME", 26, UiKit.Ink);
            UiKit.Input(s, _playerName, LobbyText.MaxNameLength, SetPlayerName);
            var first = UiKit.Button(s, "QUICK MATCH", () => EnterRoom("FINDING A MATCH", () => _lobby.QuickMatchAsync(_playerName)));
            UiKit.Button(s, "CREATE ROOM", ShowCreate);
            UiKit.Button(s, "BROWSE ROOMS", Browse);
            UiKit.Button(s, "JOIN BY CODE", ShowCode);
            UiKit.Button(s, "BACK", _flow.ShowModeSelect);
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
            var s = Open("Create");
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
            var s = Open("Rooms");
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
            var s = Open("Code");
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
            if (room.Match != null)
            {
                ShowMatch(room);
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
                buttons.Add(Named("Start", UiKit.Button(s, "START MATCH", () => Change(_lobby.StartMatchAsync), 560f)));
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
            var s = Open("Match");
            UiKit.Label(s, "MATCH SET", 72, UiKit.Accent);
            UiKit.Label(s, NameOf(room, match.P1Id) + "   ·   " + match.P1Character.ToUpperInvariant(), 52, new Color(0.45f, 0.7f, 1f));
            UiKit.Label(s, "VS", 80, UiKit.Accent);
            UiKit.Label(s, NameOf(room, match.P2Id) + "   ·   " + match.P2Character.ToUpperInvariant(), 52, new Color(1f, 0.45f, 0.4f));
            UiKit.Label(s, "You are player " + match.SideOf(room.Local?.Id) + ". The online fight is not connected yet.", 28, UiKit.Ink);
            Button first = null;
            if (room.IsHost) first = UiKit.Button(s, "BACK TO ROOM", () => Change(_lobby.ClearMatchAsync));
            var leave = UiKit.Button(s, "LEAVE ROOM", Leave);
            UiKit.Select(first != null ? first : leave);
        }

        void OnRoomChanged(LobbyRoom room)
        {
            // While a waiting screen is up, its own ending decides what comes next.
            if (_flow.Current == GameFlow.Screen.Online && _flow.IsOpen("Online Room", "Online Match")) ShowRoom();
        }

        void OnRoomClosed(string reason)
        {
            if (_flow.Current == GameFlow.Screen.Online) ShowError(reason, ShowMenu);
        }

        // ------------------------------------------------------------------ helpers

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
