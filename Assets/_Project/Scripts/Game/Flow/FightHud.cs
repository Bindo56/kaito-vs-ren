using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The fight HUD, built in code with uGUI: a portrait and leaning bars per fighter, health with a draining damage trail, Drive gauges with
    /// Burnout, Super gauges with stocked bars, the round timer, round wins and the fighters' names during the round 1
    /// intro. It also decides the round calls (ROUND, FIGHT, K.O., TIME OVER, PERFECT, the winner), which
    /// <see cref="FightTextBoard"/> paints in the picture together with the hit counters, damage numbers and move names.
    /// Reads the match state only; nothing here feeds back into the sim.
    /// </summary>
    public sealed class FightHud : MonoBehaviour
    {
        static readonly Color HealthFull = new Color(1f, 0.82f, 0.18f);
        static readonly Color HealthLow = new Color(1f, 0.28f, 0.12f);
        static readonly Color Trail = new Color(0.85f, 0.1f, 0.08f);
        static readonly Color Frame = MenuArt.Ink; // solid: the street behind it is white paper
        static readonly Color Empty = MenuArt.Empty;
        static readonly Color DriveColor = new Color(0.18f, 0.88f, 0.48f);
        static readonly Color BurnoutColor = new Color(0.45f, 0.45f, 0.45f);

        /// <summary>Bars start beside the portrait and all lean the same way, mirrored on the right.</summary>
        const float BarX = 178f, BarWidth = 658f, BarHeight = 46f, Top = 38f, Border = 10f, Lean = 0.35f;
        const float PortraitX = 24f, PortraitTop = 16f;
        const float DriveTop = 100f, DriveHeight = 14f, DriveStep = 74f, DriveGap = 7f;
        const float NameTop = 126f, NameHeight = 46f;
        const float SuperX = 180f, SuperBottom = 54f, SuperHeight = 28f, SuperStep = 142f, SuperGap = 10f;
        const int DriveSegments = 6;
        /// <summary>The sign for no time limit is drawn much smaller than the numbers are.</summary>
        const int TimerSize = 92, EndlessSize = 190;
        /// <summary>How long FIGHT! still stands once the fighters can move.</summary>
        const int FightCallFrames = 12;
        /// <summary>How long END IT stands over the dazed loser.</summary>
        const int FinishCallFrames = 130;
        /// <summary>From the picture's edge to a profile card, and from the card's edge to its text.</summary>
        const float CardMargin = 28f, CardPadding = 40f;

        [SerializeField] MatchRunner runner;

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _bars;
        Side _p1, _p2;
        Text _timer, _introHeader, _introName, _introTag, _introProfile;
        RectTransform _introCard, _intro, _barTop, _barBottom;
        string _p1Profile = "", _p2Profile = "";
        string _p1Name = "KAITO", _p2Name = "REN", _p1Tag = "", _p2Tag = "";
        FightTextBoard _text;
        int _calledRound;
        RectTransform _finish, _finishBar, _finishTime;
        Text[] _finishLines;
        int _finishFor = -1;
        string _roundText;

        public void Bind(MatchRunner matchRunner) => runner = matchRunner;

        public void SetNames(string p1, string p2, string p1Tagline = "", string p2Tagline = "")
        {
            _p1Name = p1;
            _p2Name = p2;
            _p1Tag = p1Tagline ?? "";
            _p2Tag = p2Tagline ?? "";
            if (_p1 != null) Dress(_p1, p1);
            if (_p2 != null) Dress(_p2, p2);
        }

        /// <summary>Profile lines for the walk-in cards (height, weight, style...), one per line.</summary>
        public void SetProfiles(string p1, string p2)
        {
            _p1Profile = p1 ?? "";
            _p2Profile = p2 ?? "";
        }

        void OnEnable()
        {
            if (_canvas == null) Build();
            _canvas.gameObject.SetActive(true);
            if (_text != null) _text.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            if (_text != null) _text.gameObject.SetActive(false);
        }

        /// <summary>The style of the painted text, from the effect library in the scene.</summary>
        public FightTextStyle TextStyle
        {
            get
            {
                if (_style != null) return _style;
                var spawner = FindFirstObjectByType<VfxSpawner>(); // the options ask before the first fight
                return _style = spawner != null && spawner.Library != null ? spawner.Library.TextStyle : null;
            }
        }
        FightTextStyle _style;

        void Start()
        {
            if (TextStyle != null && runner != null) _text = FightTextBoard.Create(runner, TextStyle);
        }

        void OnDestroy()
        {
            if (_text != null) Destroy(_text.gameObject);
        }

        /// <summary>Where the Burnout sign goes, in the HUD's units from the outer edge and the top.</summary>
        public const float BurnoutX = BarX + 176f, BurnoutY = NameTop + NameHeight * 0.5f + 2f;

        /// <summary>One of the HUD's units as a share of the picture's height, as the canvas scaler has it.</summary>
        public static float Unit(float aspect) => Mathf.Sqrt(aspect / (1920f * 1080f));

        // ------------------------------------------------------------------ layout

        sealed class Side
        {
            public bool Left;
            public RectTransform Health, HealthTrail;
            public Image HealthImage;
            public Image[] Drive, Super;
            public RectTransform[] DriveFill, SuperFill;
            public Text Name;
            public RectTransform NamePlate;
            public Image Portrait, Stock;
            public Image[] Pips;
            public string Fighter;
            public Color Color;
            public int ShownStock = -1;
            public float Shown = 1f, TrailFill = 1f, LastHitTime;
        }

        void Build()
        {
            _canvas = UiKit.CreateCanvas(transform, 5);
            _canvas.name = "Fight HUD";
            // Bars, gauges and calls fade together; the intro banner sits outside the group so it shows alone.
            _bars = new GameObject("Bars", typeof(RectTransform)).GetComponent<RectTransform>();
            _bars.SetParent(_canvas.transform, false);
            Stretch(_bars);
            _group = _bars.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            var root = _bars.transform;

            _p1 = BuildSide(root, true, _p1Name);
            _p2 = BuildSide(root, false, _p2Name);

            // The timer on a blot of ink between the bars.
            var blot = Box(root, "Timer", new Vector2(0.5f, 1f), new Vector2(0f, 72f), new Vector2(280f, 280f), Frame);
            Picture(blot, "Blot_Wide");
            _timer = Text(root, "99", TimerSize, MenuArt.Paper, TextAnchor.MiddleCenter);
            Place(_timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(200f, 116f), new Vector2(0.5f, 1f));

            BuildFinish(_canvas.transform);
            BuildIntro(_canvas.transform);
        }

        Side BuildSide(Transform root, bool left, string name)
        {
            var side = new Side { Left = left };
            var top = new Vector2(left ? 0f : 1f, 1f);
            var bottom = new Vector2(left ? 0f : 1f, 0f);
            float sign = left ? 1f : -1f, lean = sign * Lean;

            // Health: frame, empty, red trail, fill with a light upper edge. Each bar empties towards the timer.
            var frame = Box(root, left ? "P1 Health" : "P2 Health", top, new Vector2(sign * (BarX - 28f), -Top + Border), new Vector2(BarWidth + 38f, BarHeight + 2f * Border), Frame);
            Leaning(frame, lean);
            var inner = Leaning(Box(root, "Empty", top, new Vector2(sign * BarX, -Top), new Vector2(BarWidth, BarHeight), Empty), lean);
            side.HealthTrail = Leaning(Fill(inner, "Trail", Trail, left), lean);
            side.Health = Leaning(Fill(inner, "Fill", HealthFull, left), lean);
            side.HealthImage = side.Health.GetComponent<Image>();
            var shine = Fill(side.Health, "Shine", new Color(1f, 1f, 1f, 0.5f), left);
            shine.anchorMin = new Vector2(0f, 0.76f);
            Leaning(shine, lean);
            shine.anchoredPosition += new Vector2(lean * BarHeight * 0.38f, 0f); // it leans around its own middle, so it is moved onto the bar's slope

            // Round wins under the inner end of the bar.
            side.Pips = new Image[3];
            for (int i = 0; i < side.Pips.Length; i++)
            {
                var ring = Box(root, "Win Ring " + (i + 1), top, new Vector2(sign * (BarX + BarWidth - 38f - i * 42f), -112f), new Vector2(36f, 36f), Frame, new Vector2(0.5f, 0.5f));
                Picture(ring, "Dot");
                var pip = Box(ring, "Win", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f), Empty);
                Picture(pip, "Dot");
                side.Pips[i] = pip.GetComponent<Image>();
            }

            // Drive: six segments under the health.
            side.Drive = new Image[DriveSegments];
            side.DriveFill = new RectTransform[DriveSegments];
            Leaning(Box(root, "Drive Frame", top, new Vector2(sign * (BarX - 7f), -DriveTop + 5f), new Vector2(DriveStep * DriveSegments + 7f, DriveHeight + 10f), Frame), lean);
            for (int i = 0; i < DriveSegments; i++)
            {
                var seg = Leaning(Box(root, "Drive " + i, top, new Vector2(sign * (BarX + i * DriveStep), -DriveTop), new Vector2(DriveStep - DriveGap, DriveHeight), Empty), lean);
                side.DriveFill[i] = Leaning(Fill(seg, "Fill", DriveColor, left), lean);
                side.Drive[i] = side.DriveFill[i].GetComponent<Image>();
            }

            side.Portrait = Box(root, "Portrait", top, new Vector2(sign * PortraitX, -PortraitTop), new Vector2(148f, 150f), Color.white).GetComponent<Image>();
            side.NamePlate = Leaning(Box(root, "Name Plate", top, new Vector2(sign * BarX, -NameTop), new Vector2(120f, NameHeight), Frame), sign * 0.14f);
            side.Name = Text(root, name, 38, Color.white, TextAnchor.MiddleCenter);
            Place(side.Name.rectTransform, top, new Vector2(sign * BarX, -NameTop + 2f), new Vector2(120f, NameHeight), top);

            // Super: the stocked bars painted in the corner, and three segments beside them.
            Picture(Box(root, "Super Blot", bottom, new Vector2(sign * 20f, -10f), new Vector2(190f, 190f), Frame), "Blot");
            Leaning(Box(root, "Super Frame", bottom, new Vector2(sign * (SuperX - 10f), SuperBottom - 8f), new Vector2(SuperStep * 3f + 10f, SuperHeight + 16f), Frame), lean);
            side.Super = new Image[3];
            side.SuperFill = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var seg = Leaning(Box(root, "Super " + i, bottom, new Vector2(sign * (SuperX + i * SuperStep), SuperBottom), new Vector2(SuperStep - SuperGap, SuperHeight), Empty), lean);
                side.SuperFill[i] = Leaning(Fill(seg, "Fill", Color.white, left), lean);
                side.Super[i] = side.SuperFill[i].GetComponent<Image>();
            }
            Box(root, "Super Plate", bottom, new Vector2(sign * 182f, 94f), new Vector2(82f, 36f), Frame);
            Place(Text(root, "SUPER", 34, MenuArt.Paper, TextAnchor.MiddleCenter).rectTransform, bottom, new Vector2(sign * 182f, 95f), new Vector2(82f, 36f), bottom);
            side.Stock = Box(root, "Super Stock", bottom, new Vector2(sign * 115f, 85f), new Vector2(234f, 198f), Color.white, new Vector2(0.5f, 0.5f)).GetComponent<Image>();

            Dress(side, name);
            return side;
        }

        /// <summary>Puts a fighter's name, portrait and colour on their side.</summary>
        static void Dress(Side side, string fighter)
        {
            side.Fighter = fighter;
            side.Color = MenuArt.ColorOf(fighter);
            side.Name.text = fighter;
            side.Name.color = side.Color;
            float width = side.Name.preferredWidth + 36f;
            side.NamePlate.sizeDelta = new Vector2(width, NameHeight);
            side.Name.rectTransform.sizeDelta = new Vector2(width, NameHeight);
            side.Portrait.sprite = MenuArt.Of("Portrait", fighter, side.Left ? "_L" : "_R");
            side.Portrait.enabled = side.Portrait.sprite != null;
            side.ShownStock = -1;
        }

        static RectTransform Leaning(RectTransform rt, float slope)
        {
            Slant.Add(rt.GetComponent<Image>(), slope);
            return rt;
        }

        static void Picture(RectTransform rt, string picture) => rt.GetComponent<Image>().sprite = MenuArt.Get(picture);

        // ------------------------------------------------------------------ update

        void LateUpdate()
        {
            if (runner == null || runner.Rules == null) return;
            ref readonly var s = ref runner.State;
            var c = runner.Rules.Config;
            bool training = runner.Setup.Mode == GameMode.Training;

            // Gone from the first picture of an entrance (bar the name banner) or a finisher, fading in for ROUND 1.
            bool away = runner.InIntro || runner.Film != null;
            if (away) _group.alpha = 0f;
            UpdateFinish(s, c);
            if (!away) _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime * 3f);
            UpdateIntro();

            bool fighting = s.Round.Phase == RoundPhase.Fight;
            UpdateSide(_p1, s.P1, s.Round.P1Wins, c, fighting);
            UpdateSide(_p2, s.P2, s.Round.P2Wins, c, fighting);

            int secs = s.Round.TimerSeconds(c);
            _timer.text = training ? "∞" : secs.ToString("00");
            _timer.fontSize = training ? EndlessSize : TimerSize;
            bool hurry = !training && secs <= 10 && s.Round.Phase == RoundPhase.Fight;
            _timer.color = hurry && Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f ? HealthLow : MenuArt.Paper;

            UpdateCall(s, c);
        }

        const float FinishRow = 52f, FinishCell = 590f, FinishTimeHeight = 8f;

        /// <summary>The commands of the winner's finishers and the time that is left for them: one line below the feet, clear of the one on the knee.</summary>
        void BuildFinish(Transform canvas)
        {
            _finish = Box(canvas, "Finish", new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(FinishCell, FinishRow + FinishTimeHeight), new Color(0.03f, 0.03f, 0.05f, 0.92f), new Vector2(0.5f, 0f));
            _finishBar = Box(_finish, "Time", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(FinishCell, FinishTimeHeight), Empty, new Vector2(0.5f, 0f));
            _finishTime = Fill(_finishBar, "Left", UiKit.Accent, true);
            _finishLines = new Text[4];
            for (int i = 0; i < _finishLines.Length; i++)
            {
                bool name = i % 2 == 0;
                _finishLines[i] = Text(_finish, "", 28, name ? UiKit.Accent : UiKit.Ink, name ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                Place(_finishLines[i].rectTransform, new Vector2(0f, 1f), new Vector2(i / 2 * FinishCell + CardPadding, 0f), new Vector2(FinishCell - 2f * CardPadding, FinishRow), new Vector2(0f, 1f));
            }
            _finish.gameObject.SetActive(false);
            // The font has no arrows: the first time, the system's fonts are searched for them, which takes near half a second.
            foreach (var def in Finishers.All)
                for (int facing = -1; facing <= 1; facing += 2) _finishLines[0].font.RequestCharactersInTexture(Command(def, facing), _finishLines[0].fontSize);
        }

        void UpdateFinish(in GameState s, in RulesConfig c)
        {
            var r = s.Round;
            bool on = r.Phase == RoundPhase.Finish && runner.PlaysHere(r.LastWinner);
            if (_finish.gameObject.activeSelf != on) _finish.gameObject.SetActive(on);
            if (!on) { _finishFor = -1; return; }
            var winner = r.LastWinner == 1 ? s.P1 : s.P2;
            SetFill(_finishTime, 1f - r.PhaseFrame / (float)c.FinishWindowFrames, true);
            int now = r.LastWinner * 2 + (winner.Facing < 0 ? 1 : 0);
            if (_finishFor == now) return;
            _finishFor = now;
            int row = 0;
            foreach (var def in Finishers.All)
            {
                if (def.Character != runner.Data.Character(r.LastWinner - 1).Name || row >= 2) continue;
                _finishLines[row * 2].text = def.Title;
                _finishLines[row * 2 + 1].text = Command(def, winner.Facing);
                row++;
            }
            for (int i = 0; i < _finishLines.Length; i++) _finishLines[i].gameObject.SetActive(i / 2 < row);
            _finish.sizeDelta = new Vector2(row * FinishCell, FinishRow + FinishTimeHeight);
            _finishBar.sizeDelta = new Vector2(row * FinishCell, FinishTimeHeight);
        }

        /// <summary>A finisher's command as it is entered on this side.</summary>
        public static string Command(FinisherDef def, int facing) =>
            (def.Motion == Sim.Motion.DownDown ? "\u2193 \u2193" : facing < 0 ? "\u2193 \u2190" : "\u2193 \u2192") + (def.Button == InputBits.HP ? "  Heavy Punch" : "  Heavy Kick");

        /// <summary>Walk-in overlay: letterbox bars, a profile card per close-up, and the VS card.</summary>
        void BuildIntro(Transform canvas)
        {
            _intro = new GameObject("Intro", typeof(RectTransform)).GetComponent<RectTransform>();
            _intro.SetParent(canvas, false);
            Stretch(_intro);

            _barTop = Box(_intro, "Letterbox Top", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000f, 120f), Color.black);
            _barBottom = Box(_intro, "Letterbox Bottom", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 120f), Color.black);

            _introCard = Box(_intro, "Profile Card", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(760f, 420f), new Color(0.03f, 0.03f, 0.05f, 0.95f));
            _introHeader = CardText(_introCard, 30, UiKit.Accent, 0.84f, 1f);
            _introName = CardText(_introCard, 110, UiKit.Ink, 0.5f, 0.86f);
            _introTag = CardText(_introCard, 30, UiKit.Ink, 0.4f, 0.52f);
            _introProfile = CardText(_introCard, 30, new Color(0.85f, 0.87f, 0.92f), 0.02f, 0.4f);
            _introProfile.verticalOverflow = VerticalWrapMode.Overflow;
        }

        Text CardText(RectTransform card, int size, Color color, float yMin, float yMax)
        {
            var t = Text(card, "", size, color, TextAnchor.UpperLeft);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, yMin);
            rt.anchorMax = new Vector2(1f, yMax);
            rt.offsetMin = new Vector2(CardPadding, 0f);
            rt.offsetMax = new Vector2(-CardPadding, 0f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        void UpdateIntro()
        {
            bool active = runner.InIntro;
            _intro.gameObject.SetActive(active);
            if (!active)
            {
                if (_text != null) _text.Versus(false);
                return;
            }
            float t = runner.IntroTime;
            var intro = runner.Intro;
            float cut = intro.CutTime;

            // Letterbox slides in at the start and out at the cut.
            float bars = Mathf.Clamp01(t / 0.4f) * (1f - Mathf.InverseLerp(cut - 0.2f, cut, t));
            _barTop.anchoredPosition = new Vector2(0f, (1f - bars) * 120f);
            _barBottom.anchoredPosition = new Vector2(0f, -(1f - bars) * 120f);

            int card = intro.Card(t, runner.IntroP2First, out float k);
            _introCard.gameObject.SetActive(card != 0);
            if (card != 0) ShowCard(card == 1, k);

            // VS slams in at the two-shot's end; the match wipes paint over the cut.
            if (_text != null) _text.Versus(intro.ShotAt(t, runner.IntroP2First) == ConceptHaus.Fighting.View.MatchIntro.Shot.Versus && t < cut);
        }

        /// <summary>The card of a fighter, a share of the way through their close-up.</summary>
        void ShowCard(bool first, float k)
        {
            var lines = new[] { _introHeader, _introName, _introTag, _introProfile };
            foreach (var text in lines) text.alignment = first ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            _introHeader.text = first ? "PLAYER 1" : "PLAYER 2";
            _introName.text = first ? _p1Name : _p2Name;
            _introName.color = MenuArt.ColorOf(first ? _p1Name : _p2Name);
            _introTag.text = (first ? _p1Tag : _p2Tag).ToUpperInvariant();
            _introProfile.text = first ? _p1Profile : _p2Profile;

            // No wider than its text, so that it stays off the hands of the fighter it is about.
            float width = 0f;
            foreach (var text in lines) width = Mathf.Max(width, text.preferredWidth);
            _introCard.sizeDelta = new Vector2(width + 2f * CardPadding, _introCard.sizeDelta.y);

            // Each card sits on the side away from its fighter's face and slides in from that edge.
            _introCard.anchorMin = _introCard.anchorMax = _introCard.pivot = new Vector2(first ? 1f : 0f, 0.5f);
            float slide = 1f - Smooth01(k / 0.18f);
            _introCard.anchoredPosition = new Vector2((first ? 1f : -1f) * (slide * 900f - CardMargin), -40f);
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        void UpdateSide(Side side, in FighterState f, int wins, in RulesConfig c, bool fighting)
        {
            // Health with a damage trail that waits, then drains to the new value.
            float health = Mathf.Clamp01(f.Health / (float)c.MaxHealth);
            if (health > side.Shown + 0.001f) side.TrailFill = health; // refill (new round, training)
            if (health < side.Shown - 0.0001f) side.LastHitTime = Time.unscaledTime;
            side.Shown = health;
            if (Time.unscaledTime - side.LastHitTime > 0.6f)
                side.TrailFill = Mathf.MoveTowards(side.TrailFill, health, Time.unscaledDeltaTime * 0.6f);
            side.TrailFill = Mathf.Max(side.TrailFill, health);
            SetFill(side.Health, health, !side.Left);
            SetFill(side.HealthTrail, side.TrailFill, !side.Left);
            var hc = Color.Lerp(HealthLow, HealthFull, Mathf.InverseLerp(0.15f, 0.4f, health));
            if (LowHealthBlinks(health, fighting) && Mathf.Repeat(Time.unscaledTime, 0.4f) < 0.2f) hc = Color.Lerp(hc, Color.white, 0.5f);
            side.HealthImage.color = hc;

            for (int i = 0; i < side.Pips.Length; i++)
            {
                side.Pips[i].transform.parent.gameObject.SetActive(i < c.RoundsToWin);
                side.Pips[i].color = i < wins ? UiKit.Accent : Empty;
            }

            int perBar = Mathf.Max(1, c.DriveBar);
            for (int i = 0; i < DriveSegments; i++)
            {
                float fill = Mathf.Clamp01((f.Drive - i * perBar) / (float)perBar);
                SetFill(side.DriveFill[i], fill, side.Left);
                side.Drive[i].color = f.Burnout ? BurnoutColor : fill >= 1f ? DriveColor : DriveColor * 0.7f;
            }

            int superBar = Mathf.Max(1, c.SuperBar);
            int stocked = f.Super / superBar;
            for (int i = 0; i < side.Super.Length; i++)
            {
                float fill = Mathf.Clamp01((f.Super - i * superBar) / (float)superBar);
                SetFill(side.SuperFill[i], fill, side.Left);
                bool full = fill >= 1f;
                side.Super[i].color = full ? Color.Lerp(side.Color, Color.white, 0.2f + 0.2f * Mathf.Sin(Time.unscaledTime * 6f)) : Color.Lerp(side.Color, Empty, 0.3f);
            }
            if (stocked == side.ShownStock) return;
            side.ShownStock = stocked;
            side.Stock.sprite = MenuArt.Of("Stock", side.Fighter, "_" + Mathf.Clamp(stocked, 0, 3)); // the third one reads MAX
            side.Stock.enabled = side.Stock.sprite != null;
        }

        /// <summary>Low health is a warning, so it stands still again once the round is decided.</summary>
        public static bool LowHealthBlinks(float health, bool fighting) => fighting && health < 0.25f && health > 0f;

        void UpdateCall(in GameState s, in RulesConfig c)
        {
            if (_text == null) return;
            string call = RoundCall(s, c, out string second, out int posing);
            _text.Round(call, second, posing);
        }

        /// <summary>What to call now, with a smaller second line, or null. <paramref name="posing"/> is the winner (1 or 2) while they pose.</summary>
        string RoundCall(in GameState s, in RulesConfig c, out string second, out int posing)
        {
            second = null;
            posing = 0;
            if (runner.InIntro) return null;
            var r = s.Round;
            bool training = runner.Setup.Mode == GameMode.Training;
            if (r.Phase == RoundPhase.Finish) return r.PhaseFrame < FinishCallFrames ? "END IT" : null;
            if (runner.Film != null && runner.PosingWinner == 0) return null;
            if (r.Phase != RoundPhase.Ready && r.Phase != RoundPhase.Fight && runner.PosingWinner != 0)
            {
                posing = runner.PosingWinner;
                second = "WINS";
                return posing == 1 ? _p1Name : _p2Name;
            }
            switch (r.Phase)
            {
                case RoundPhase.Ready:
                    if (r.PhaseFrame >= c.RoundReadyFrames * 2 / 3) return "FIGHT!";
                    bool final = r.P1Wins == c.RoundsToWin - 1 && r.P2Wins == c.RoundsToWin - 1;
                    if (final) return "FINAL ROUND";
                    if (_calledRound != r.Round) { _calledRound = r.Round; _roundText = $"ROUND {r.Round}"; }
                    return _roundText;
                case RoundPhase.Fight:
                    return !training && r.PhaseFrame < FightCallFrames ? "FIGHT!" : null;
                case RoundPhase.KO:
                    if (!runner.PhaseIsFinal) return null;
                    if (r.LastWinner == 3) return "DOUBLE K.O.";
                    if (Perfect(s, c)) second = "PERFECT";
                    return "K.O.";
                case RoundPhase.TimeOver:
                    if (r.LastWinner == 3) second = "DRAW";
                    return "TIME OVER";
                case RoundPhase.MatchOver:
                    return r.MatchWinner == 3 ? "DRAW" : null;
                default:
                    return null;
            }
        }

        static bool Perfect(in GameState s, in RulesConfig c) =>
            s.Round.LastWinner == 1 ? s.P1.Health == c.MaxHealth : s.Round.LastWinner == 2 && s.P2.Health == c.MaxHealth;

        // ------------------------------------------------------------------ helpers

        static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Place(rt, anchor, position, size, pivot ?? anchor);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        static RectTransform Fill(Transform parent, string name, Color color, bool fromLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Stretch(rt);
            rt.pivot = new Vector2(fromLeft ? 0f : 1f, 0.5f);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        /// <summary>Fills a part of the bar from its left or right end.</summary>
        static void SetFill(RectTransform fill, float amount, bool fromLeft)
        {
            amount = Mathf.Clamp01(amount);
            fill.anchorMin = new Vector2(fromLeft ? 0f : 1f - amount, 0f);
            fill.anchorMax = new Vector2(fromLeft ? amount : 1f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }

        static Text Text(Transform parent, string text, int size, Color color, TextAnchor align)
        {
            var t = UiKit.Label(parent, text, size, color);
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
