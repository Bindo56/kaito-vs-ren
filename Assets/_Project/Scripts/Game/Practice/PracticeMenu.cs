using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// What the Practice scene draws over the fight, laid out for a 1080 line screen: the F5 menu on the left,
    /// the numbers of the last hit and the player's inputs on the right, and the picked combo along the bottom.
    /// </summary>
    public sealed class PracticeMenu : MonoBehaviour
    {
        enum Tab { Combos, Moves, Dummy, Match, Controls }

        static readonly string[] TabNames = { "Combos", "Moves", "Dummy", "Match", "Controls" };
        static readonly float[] Speeds = { 1f, 0.5f, 0.25f };
        static readonly Color Panel = new Color(0.04f, 0.05f, 0.08f, 0.97f); // the street behind it is nearly white
        static readonly Color Good = new Color(0.45f, 1f, 0.55f);
        static readonly Color Bad = new Color(1f, 0.5f, 0.42f);
        static readonly Color Dim = new Color(0.72f, 0.74f, 0.8f);

        PracticeRoom _room;
        CpuOverlay _thoughts;
        Tab _tab;
        Vector2 _scroll;
        System.Action _pending; // changes are made between frames, so the layout holds still during one
        GUIStyle _text, _small, _title, _button, _on, _step, _stepOn, _big;
        float _width;
        int _crowded;

        public bool Open { get; set; }

        MatchRunner Runner => _room.Runner;
        int Facing => Runner.State.P1.Facing;
        bool Pad => _room.Input.OnPad;

        public void Bind(PracticeRoom room)
        {
            _room = room;
            _thoughts = room.Runner.GetComponent<CpuOverlay>();
        }

        /// <summary>Opens a tab by name.</summary>
        public void ShowTab(string tab) => _tab = (Tab)System.Array.IndexOf(TabNames, tab);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f5Key.wasPressedThisFrame) Open = !Open;
                if (kb.escapeKey.wasPressedThisFrame) Open = false;
            }
            _pending?.Invoke();
            _pending = null;
            if (_room != null && _room.InMatch) Runner.Paused = Open;
            if (_room != null && _room.Input != null) _crowded = CrowdedSide();
        }

        void OnGUI()
        {
            if (_room == null || _room.Input == null) return;
            Styles();
            float scale = Screen.height / 1080f;
            _width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            // At a wall the camera stops and the fighters sit at one edge, so everything moves to the other one.
            const float edge = 40f, menuW = 600f, numbersW = 380f, inputsW = 180f, gap = 20f;
            if (_room.InMatch) { MatchView(edge, menuW); return; }
            bool menuRight = _crowded < 0, numbersLeft = _crowded > 0;
            float beside = edge + (Open && _crowded != 0 ? menuW + gap : 0f);
            float top = !Open && numbersLeft ? 250f : 190f;
            bool thoughts = _thoughts != null && _thoughts.Visible && Runner.P2Cpu != null; // they are written in the same place
            if (!thoughts) Numbers(new Rect(numbersLeft ? beside : _width - beside - numbersW, top, numbersW, 212f));
            Inputs(new Rect(numbersLeft ? beside : _width - beside - inputsW, top + 224f, inputsW, 376f));
            Combo();
            if (Open) Menu(new Rect(menuRight ? _width - edge - menuW : edge, 190f, menuW, 740f));
            else
            {
                var hint = new Rect(edge, 190f, 330f, 44f);
                Box(hint, Panel);
                GUI.Label(Inset(hint, 14f, 0f), "F5  menu      R  reset", _text);
            }
        }

        /// <summary>Over a match there is only the menu when asked for, and a line about the keys.</summary>
        void MatchView(float edge, float menuW)
        {
            if (Open) { Menu(new Rect(edge, 190f, menuW, 740f)); return; }
            if (Runner.InIntro) return;
            bool over = Runner.State.Round.Phase == RoundPhase.MatchOver;
            var r = over ? new Rect((_width - 420f) * 0.5f, 1000f, 420f, 48f) : new Rect(edge, 190f, 330f, 44f);
            Box(r, Panel);
            GUI.Label(Inset(r, 14f, 0f), over ? "R  fight again      F5  menu" : "F5  menu      R  restart", _text);
        }

        /// <summary>
        /// -1 while the fighters stand at the left wall, 1 at the right one, 0 between. By where they stand and not by the
        /// picture, so that the camera shots of a super do not move the boxes about.
        /// </summary>
        int CrowdedSide()
        {
            float middle = SimSpace.ToMeters((Runner.State.P1.X + Runner.State.P2.X) / 2);
            float limit = SimSpace.ToMeters(Runner.Rules.Config.StageHalfWidth) - (_crowded == 0 ? 1.8f : 2.2f); // a little slack, so nothing flips back and forth
            return middle > limit ? 1 : middle < -limit ? -1 : 0;
        }

        // ------------------------------------------------------------------ F5 menu

        void Menu(Rect r)
        {
            Box(r, Panel);
            GUILayout.BeginArea(Inset(r, 18f, 14f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("PRACTICE", _title);
            GUILayout.FlexibleSpace();
            GUILayout.Label("F5 close   R reset   F1 boxes", _small);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            for (int i = 0; i < TabNames.Length; i++)
                if (Choice(TabNames[i], (int)_tab == i)) { int t = i; _pending = () => { _tab = (Tab)t; _scroll = Vector2.zero; }; }
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);

            switch (_tab)
            {
                case Tab.Combos: CombosTab(); break;
                case Tab.Moves: MovesTab(); break;
                case Tab.Dummy: DummyTab(); break;
                case Tab.Match: MatchTab(); break;
                default: ControlsTab(); break;
            }
            GUILayout.EndArea();
        }

        void CombosTab()
        {
            GUILayout.BeginHorizontal();
            if (Choice("Free play", _room.Drill.Route == null)) _pending = () => _room.Pick(null);
            GUI.enabled = _room.Drill.Route != null;
            if (GUILayout.Button("Show me", _button)) _pending = _room.ShowCombo;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("Pick one, then do it. The steps are along the bottom.", _small);

            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var route in _room.Combos)
            {
                var picked = route;
                string where = (route.Needs & RouteNeeds.Corner) != 0 ? "at the wall" : (route.Needs & RouteNeeds.JumpIn) != 0 ? "from a jump" : "up close";
                string cost = (route.DriveCost > 0 ? $"   {route.DriveCost / (float)Runner.Rules.Config.DriveBar:0.#} Drive" : "") +
                              (route.SuperBars > 0 ? $"   {route.SuperBars} Super" : "");
                string label = $"{route.Name.Replace(">", "›")}\n<size=17><color=#B8BCCC>{where}{cost}</color></size>";
                if (GUILayout.Button(label, _room.Drill.Route == route ? _stepOn : _step, GUILayout.Height(60f))) _pending = () => _room.Pick(picked);
            }
            GUILayout.EndScrollView();
        }

        void MovesTab()
        {
            Row("Move", "Input", "Start", "Hit", "Block", "Dmg", _small);
            _scroll = GUILayout.BeginScrollView(_scroll);
            var data = Runner.Roster.Get(_room.PlayerCharacter).character;
            var table = Runner.Data.P1;
            for (int i = 0; i < table.Moves.Length; i++)
            {
                var m = table.Moves[i];
                bool measured = m.Hits.Length > 0 && m.Projectile == null && m.Posture != Posture.Airborne;
                bool falls = m.Hits.Length > 0 && m.Hits[m.Hits.Length - 1].Reaction != HitReaction.Stun;
                Row(data.moves[i].displayName.Replace("Crouching", "Crouch").Replace("Standing", "Stand"), InputText.Command(m, Facing, Pad), m.Startup.ToString(),
                    !measured ? "" : falls ? "down" : Signed(m.OnHit), measured ? Signed(m.OnBlock) : "", Damage(m), _text);
            }
            GUILayout.EndScrollView();
        }

        static string Damage(MoveDef m)
        {
            if (m.Throw != null) return m.Throw.Damage.ToString();
            int total = m.Projectile != null ? m.Projectile.Hit.Damage * m.Projectile.Hits : 0;
            foreach (var h in m.Hits) total += h.Damage;
            return total.ToString();
        }

        void Row(string name, string input, string start, string hit, string block, string damage, GUIStyle style)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, _small, GUILayout.Width(196f));
            GUILayout.Label(input, style, GUILayout.Width(118f));
            GUILayout.Label(start, style, GUILayout.Width(42f));
            GUILayout.Label(hit, style, GUILayout.Width(54f));
            GUILayout.Label(block, style, GUILayout.Width(48f));
            GUILayout.Label(damage, style, GUILayout.Width(48f));
            GUILayout.EndHorizontal();
        }

        void DummyTab()
        {
            var d = Runner.Dummy;
            Head("You play");
            for (int i = 0; i < 2; i++)
                if (Choice(_room.NameOf(i), _room.PlayerCharacter == i)) { int c = i; _pending = () => _room.Play(c); }
            GUILayout.EndHorizontal();

            Head($"The opponent (CPU: it fights back at level {_room.CpuLevel}, health refills)");
            foreach (DummyStance s in System.Enum.GetValues(typeof(DummyStance)))
                if (Choice(Capital(TrainingPanel.Name(s)), !_room.Sparring && d.Stance == s))
                {
                    d.Stance = s;
                    if (_room.Sparring) _pending = () => _room.Sparring = false;
                }
            if (Choice("CPU", _room.Sparring)) _pending = () => _room.Sparring = true;
            GUILayout.EndHorizontal();

            Head("Its guard");
            foreach (DummyGuard g in System.Enum.GetValues(typeof(DummyGuard)))
                if (Choice(Capital(TrainingPanel.Name(g)), d.Guard == g)) d.Guard = g;
            GUILayout.EndHorizontal();

            Head("Place both");
            if (GUILayout.Button("Close", _button)) _pending = () => _room.PlaceApart(Units.Cm(70));
            if (GUILayout.Button("Round start", _button)) _pending = () => _room.PlaceApart(Runner.Rules.Config.StartDistance);
            if (GUILayout.Button("At the wall", _button)) _pending = () => _room.PlaceInCorner(Units.Cm(70));
            GUILayout.EndHorizontal();

            Head("Speed");
            foreach (float s in Speeds)
                if (Choice($"{s * 100f:0}%", Mathf.Approximately(_room.Speed, s))) { float to = s; _pending = () => _room.Speed = to; }
            GUILayout.EndHorizontal();

            Head("Your health");
            if (Choice("Full", !Runner.TrainingLowHealth)) Runner.TrainingLowHealth = false;
            if (Choice("Low, Critical Art ready", Runner.TrainingLowHealth)) Runner.TrainingLowHealth = true;
            GUILayout.EndHorizontal();

            Head("Hit boxes (F1)");
            if (Choice("Hidden", !_room.Boxes.Visible)) _room.Boxes.Visible = false;
            if (Choice("Shown", _room.Boxes.Visible)) _room.Boxes.Visible = true;
            GUILayout.EndHorizontal();
        }

        static readonly MatchIntro.Music[] Pieces = (MatchIntro.Music[])System.Enum.GetValues(typeof(MatchIntro.Music));

        void MatchTab()
        {
            Head("CPU level (1 easy, 8 hardest)");
            for (int i = 1; i <= 8; i++)
                if (Choice(i.ToString(), _room.CpuLevel == i)) { int level = i; _pending = () => _room.CpuLevel = level; }
            GUILayout.EndHorizontal();

            Head("Entrance");
            bool on = Runner.PlayIntro;
            if (Choice("Random", on && Runner.IntroChoice == MatchIntro.Choice.Random)) Entrance(true, MatchIntro.Choice.Random);
            if (Choice("First", on && Runner.IntroChoice == MatchIntro.Choice.First)) Entrance(true, MatchIntro.Choice.First);
            if (Choice("Second", on && Runner.IntroChoice == MatchIntro.Choice.Second)) Entrance(true, MatchIntro.Choice.Second);
            if (Choice("None", !on)) Entrance(false, Runner.IntroChoice);
            GUILayout.EndHorizontal();

            Head("Music of the entrance");
            foreach (var piece in Pieces)
                if (Choice(piece.ToString(), Runner.IntroMusic == piece)) Runner.IntroMusic = piece;
            GUILayout.EndHorizontal();

            GUILayout.Space(16f);
            if (GUILayout.Button(_room.InMatch ? "Start the match again" : "Fight the CPU", _button)) _pending = () => { Open = false; _room.StartMatch(); };
            GUI.enabled = _room.InMatch;
            if (GUILayout.Button("Back to practice", _button)) _pending = _room.Practise;
            GUI.enabled = true;
            GUILayout.Space(8f);
            GUILayout.Label($"You are {_room.NameOf(_room.PlayerCharacter)}. A whole match: the entrance, rounds, K.O. and the winner's pose. " +
                            "Space, Enter or U skips the entrance. This menu pauses the match.", _small);

            Head("Finishers (after the K.O. that wins the match)");
            GUILayout.EndHorizontal();
            foreach (var def in Finishers.All)
            {
                var id = def.Id;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{def.Title}\n<size=17>{def.Character}: {FightHud.Command(def, 1)}</size>", _text, GUILayout.Width(300f));
                if (GUILayout.Button("Watch", _button)) _pending = () => { Open = false; _room.TryFinisher(id, true); };
                if (GUILayout.Button("Try it", _button)) _pending = () => { Open = false; _room.TryFinisher(id, false); };
                GUILayout.EndHorizontal();
            }

            if (_thoughts == null) return;
            Head("What the CPU is thinking (F3)");
            if (Choice("Hidden", !_thoughts.Visible)) _thoughts.Visible = false;
            if (Choice("Shown", _thoughts.Visible)) _thoughts.Visible = true;
            GUILayout.EndHorizontal();
        }

        void Entrance(bool play, MatchIntro.Choice which)
        {
            Runner.PlayIntro = play;
            Runner.IntroChoice = which;
        }

        void Head(string text)
        {
            GUILayout.Space(8f);
            GUILayout.Label(text, _small);
            GUILayout.BeginHorizontal();
        }

        void ControlsTab()
        {
            _scroll = GUILayout.BeginScrollView(_scroll);
            Control("", "Keyboard", "Pad", _small);
            Control("Move, jump, crouch", "W A S D", "Stick, D-pad", _text);
            Control("Punch, light medium heavy", "U  I  O", "X  Y  RB", _text);
            Control("Kick, light medium heavy", "J  K  L", "A  B  RT", _text);
            Control("Block", "hold away", "hold away", _text);
            Control("Throw", "U + J", "X + A", _text);
            Control("Drive Impact", ";", "LT", _text);
            Control("Parry", "hold P", "hold LB", _text);
            Control("Dash", "D D  or  A A", "tap twice", _text);
            Control("Drive Rush", "hold P, D D", "hold LB, tap twice", _text);
            Control("Reset positions", "R", "View", _text);
            GUILayout.Space(14f);
            GUILayout.Label("Special moves are a direction motion ending in a button. ↓↘→ U on the keyboard is S, then D while S is still down, " +
                            "let go of S, then U. Directions here are drawn for the side you are on.", _small);
            GUILayout.Space(8f);
            GUILayout.Label("Overdrive (OD) versions use two punches or two kicks at once. A Drive Rush also comes out of a punch or kick that " +
                            "just hit: tap towards the dummy twice.", _small);
            GUILayout.EndScrollView();
        }

        void Control(string what, string keys, string pad, GUIStyle style)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(what, _small, GUILayout.Width(232f));
            GUILayout.Label(keys, style, GUILayout.Width(138f));
            GUILayout.Label(pad, style, GUILayout.Width(165f));
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ over the fight

        void Numbers(Rect r)
        {
            var m = Runner.Meter;
            Box(r, Panel);
            GUILayout.BeginArea(Inset(r, 18f, 10f));
            Number("Startup", m.Startup > 0 ? $"{m.Startup} frames" : "-", UiKit.Ink);
            Number(m.OnBlock ? "After the block" : "After the hit",
                !m.HasAdvantage ? "-" : m.Advantage == 0 ? "even" : m.Advantage > 0 ? $"you first, {Signed(m.Advantage)}" : $"dummy first, {m.Advantage}",
                !m.HasAdvantage || m.Advantage == 0 ? UiKit.Ink : m.Advantage > 0 ? Good : Bad);
            Number("Damage", m.LastDamage.ToString(), UiKit.Ink);
            Number("Combo", $"{m.ComboHits} hits, {m.ComboDamage}", UiKit.Accent);
            Number("Speed", $"{_room.Speed * 100f:0}%", _room.Speed < 1f ? UiKit.Accent : Dim);
            GUILayout.EndArea();
        }

        void Number(string name, string value, Color color)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, _text, GUILayout.Width(150f));
            Tinted(color, () => GUILayout.Label(value, _text));
            GUILayout.EndHorizontal();
        }

        void Inputs(Rect r)
        {
            Box(r, Panel);
            var history = _room.Input.History;
            float y = r.y + 8f;
            for (int i = history.Count - 1; i >= 0 && y < r.yMax - 28f; i--, y += 30f)
            {
                var e = history[i];
                int dir = e.Input.Numpad(1);
                string buttons = InputText.Buttons(e.Input.Buttons, Pad);
                GUI.Label(new Rect(r.x + 12f, y, 40f, 30f), e.Frames.ToString(), _small);
                GUI.Label(new Rect(r.x + 54f, y, 30f, 30f), InputText.Arrow(dir, 1).ToString(), _text);
                GUI.Label(new Rect(r.x + 86f, y, 90f, 30f), buttons, _text);
            }
        }

        /// <summary>The picked combo's steps: done ones green, the next one lit, the dropped one red.</summary>
        void Combo()
        {
            var drill = _room.Drill;
            if (drill.Route == null) return;
            const float stepW = 172f, gap = 8f;
            int count = drill.Items.Count;
            float w = Mathf.Max(count * (stepW + gap) - gap + 36f, 780f);
            var r = new Rect((_width - w) * 0.5f, 944f, w, 118f);
            Box(r, Panel);
            string state = _room.Input.Demo ? "WATCH" : drill.Landed ? "LANDED!" : drill.DroppedAt >= 0 ? "DROPPED" : "";
            GUI.Label(new Rect(r.x + 18f, r.y + 4f, w - 36f, 30f),
                $"{drill.Route.Name.Replace(">", "›")}   <color=#B8BCCC>landed {drill.TimesLanded}x</color>", _text);
            Tinted(drill.Landed ? Good : drill.DroppedAt >= 0 && !_room.Input.Demo ? Bad : UiKit.Accent,
                () => GUI.Label(new Rect(r.xMax - 218f, r.y + 4f, 200f, 30f), state, _big));

            float x = r.x + (w - (count * (stepW + gap) - gap)) * 0.5f;
            for (int i = 0; i < count; i++, x += stepW + gap)
            {
                var item = drill.Items[i];
                var box = new Rect(x, r.y + 38f, stepW, 68f);
                bool done = drill.Landed || i < drill.Progress;
                bool dropped = !done && i == drill.DroppedAt && drill.Progress == 0;
                bool next = !drill.Landed && i == drill.Progress;
                Box(box, done ? new Color(0.12f, 0.42f, 0.2f, 0.95f) : dropped ? new Color(0.5f, 0.14f, 0.12f, 0.95f)
                    : next ? new Color(0.34f, 0.3f, 0.12f, 0.95f) : new Color(0.14f, 0.16f, 0.22f, 0.95f));
                string input = item.IsDriveRush ? InputText.DriveRush(Facing) : InputText.Command(item.Move.Def, Facing, Pad);
                string name = item.IsDriveRush ? "Drive Rush" : ShortName(item.Move.Index);
                GUI.Label(new Rect(box.x, box.y + 4f, box.width, 34f), input, _big);
                GUI.Label(new Rect(box.x, box.y + 38f, box.width, 26f), name, new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, wordWrap = false });
            }
        }

        string ShortName(int row) => Runner.Roster.Get(_room.PlayerCharacter).character.moves[row].displayName
            .Replace("Crouching", "Low").Replace("Standing ", "").Replace("Jumping", "Jump").Replace("Medium", "Med").Replace("Flame Rising", "Rising");

        // ------------------------------------------------------------------ helpers

        bool Choice(string text, bool on) => GUILayout.Button(text, on ? _on : _button) && !on;

        static string Capital(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);
        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();
        static Rect Inset(Rect r, float x, float y) => new Rect(r.x + x, r.y + y, r.width - 2f * x, r.height - 2f * y);

        static void Tinted(Color color, System.Action draw)
        {
            var was = GUI.contentColor;
            GUI.contentColor = color;
            draw();
            GUI.contentColor = was;
        }

        static void Box(Rect r, Color color)
        {
            var was = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = was;
        }

        void Styles()
        {
            if (_text != null) return;
            var skin = GUI.skin;
            _text = new GUIStyle(skin.label) { fontSize = 21, richText = true, alignment = TextAnchor.MiddleLeft, wordWrap = false, normal = { textColor = Color.white } };
            _small = new GUIStyle(_text) { fontSize = 18, wordWrap = true, normal = { textColor = Dim } };
            _title = new GUIStyle(_text) { fontSize = 28, fontStyle = FontStyle.Bold, normal = { textColor = UiKit.Accent } };
            _big = new GUIStyle(_text) { fontSize = 25, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _button = new GUIStyle(skin.button) { fontSize = 20, richText = true, fixedHeight = 40f };
            _on = new GUIStyle(_button) { fontStyle = FontStyle.Bold, normal = { textColor = UiKit.Accent }, hover = { textColor = UiKit.Accent } };
            _step = new GUIStyle(_button) { fixedHeight = 0f };
            _stepOn = new GUIStyle(_on) { fixedHeight = 0f };
        }
    }
}
