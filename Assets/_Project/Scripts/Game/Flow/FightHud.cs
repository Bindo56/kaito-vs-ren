using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The fight HUD, built in code with uGUI: health bars with a draining damage trail, Drive gauges with
    /// Burnout, Super gauges with stocked bars, the round timer, round wins, combo counters, the round calls
    /// (ROUND, FIGHT, K.O., TIME OVER, PERFECT, the winner) and the fighters' names during the round 1 intro.
    /// Reads the match state only; nothing here feeds back into the sim.
    /// </summary>
    public sealed class FightHud : MonoBehaviour
    {
        static readonly Color HealthFull = new Color(1f, 0.82f, 0.18f);
        static readonly Color HealthLow = new Color(1f, 0.28f, 0.12f);
        static readonly Color Trail = new Color(0.85f, 0.1f, 0.08f);
        static readonly Color Frame = new Color(0.03f, 0.03f, 0.05f, 0.85f);
        static readonly Color Empty = new Color(0.12f, 0.12f, 0.16f, 0.9f);
        static readonly Color DriveColor = new Color(0.3f, 1f, 0.5f);
        static readonly Color BurnoutColor = new Color(0.45f, 0.45f, 0.45f);
        static readonly Color SuperColor = new Color(0.3f, 0.7f, 1f);
        static readonly Color P1Color = new Color(0.45f, 0.7f, 1f);
        static readonly Color P2Color = new Color(1f, 0.45f, 0.4f);

        const float BarWidth = 760f, BarHeight = 34f, Margin = 60f, Top = 34f;
        const int DriveSegments = 6;

        [SerializeField] MatchRunner runner;

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _bars;
        Side _p1, _p2;
        Text _timer, _call, _introHeader, _introName, _introTag, _introProfile, _vs;
        RectTransform _introCard, _intro, _barTop, _barBottom;
        Image _flash;
        string _p1Profile = "", _p2Profile = "";
        string _p1Name = "KAITO", _p2Name = "REN", _p1Tag = "", _p2Tag = "";
        string _lastCall;
        float _callSince;

        public void Bind(MatchRunner matchRunner) => runner = matchRunner;

        public void SetNames(string p1, string p2, string p1Tagline = "", string p2Tagline = "")
        {
            _p1Name = p1;
            _p2Name = p2;
            _p1Tag = p1Tagline ?? "";
            _p2Tag = p2Tagline ?? "";
            if (_p1 != null) _p1.Name.text = p1;
            if (_p2 != null) _p2.Name.text = p2;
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
        }

        void OnDisable()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ layout

        sealed class Side
        {
            public bool Left;
            public RectTransform Health, HealthTrail;
            public Image HealthImage;
            public Image[] Drive, Super;
            public RectTransform[] DriveFill, SuperFill;
            public Text Name, Burnout, Stock, Combo;
            public Image[] Pips;
            public float Shown = 1f, TrailFill = 1f, LastHitTime;
            public int ComboCurrent, ComboShown;
            public float ComboTime;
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

            // Timer box between the bars.
            var timerBox = Box(root, "Timer", new Vector2(0.5f, 1f), new Vector2(0f, -Top + 14f), new Vector2(132f, 92f), Frame);
            _timer = Text(timerBox, "99", 76, UiKit.Ink, TextAnchor.MiddleCenter);
            Stretch(_timer.rectTransform);

            _call = Text(root, "", 150, UiKit.Accent, TextAnchor.MiddleCenter);
            var callRt = _call.rectTransform;
            callRt.anchorMin = callRt.anchorMax = new Vector2(0.5f, 0.7f);
            callRt.sizeDelta = new Vector2(1800f, 260f);
            var outline = _call.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(5f, -5f);

            BuildIntro(_canvas.transform);
        }

        Side BuildSide(Transform root, bool left, string name)
        {
            var side = new Side { Left = left };
            var anchor = new Vector2(left ? 0f : 1f, 1f);
            float sign = left ? 1f : -1f;
            var pivot = new Vector2(left ? 0f : 1f, 1f);

            // Health: frame, empty, red trail, fill. Each bar empties towards the timer.
            var frame = Box(root, left ? "P1 Health" : "P2 Health", anchor, new Vector2(sign * Margin, -Top), new Vector2(BarWidth + 8f, BarHeight + 8f), Frame, pivot);
            var inner = Box(frame, "Empty", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BarWidth, BarHeight), Empty);
            side.HealthTrail = Fill(inner, "Trail", Trail, left);
            side.Health = Fill(inner, "Fill", HealthFull, left);
            side.HealthImage = side.Health.GetComponent<Image>();

            // Name under the Drive gauge, round-win pips under the inner end of the bar.
            side.Name = Text(root, name, 40, left ? P1Color : P2Color, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight);
            Place(side.Name.rectTransform, anchor, new Vector2(sign * Margin, -Top - BarHeight - 40f), new Vector2(600f, 54f), pivot);
            side.Pips = new Image[3];
            for (int i = 0; i < side.Pips.Length; i++)
            {
                var pip = Box(root, "Win " + (i + 1), anchor,
                    new Vector2(sign * (Margin + BarWidth - 12f - i * 34f), -Top - BarHeight - 30f), new Vector2(22f, 22f), Empty,
                    new Vector2(0.5f, 0.5f));
                pip.localRotation = Quaternion.Euler(0f, 0f, 45f);
                side.Pips[i] = pip.GetComponent<Image>();
            }

            // Drive: six segments under the name.
            float driveW = 460f, segGap = 5f, segW = (driveW - segGap * (DriveSegments - 1)) / DriveSegments;
            side.Drive = new Image[DriveSegments];
            side.DriveFill = new RectTransform[DriveSegments];
            for (int i = 0; i < DriveSegments; i++)
            {
                var seg = Box(root, "Drive " + i, anchor, new Vector2(sign * (Margin + i * (segW + segGap)), -Top - BarHeight - 18f),
                    new Vector2(segW, 14f), Empty, pivot);
                side.DriveFill[i] = Fill(seg, "Fill", DriveColor, left);
                side.Drive[i] = side.DriveFill[i].GetComponent<Image>();
            }
            side.Burnout = Text(root, "BURNOUT", 24, BurnoutColor, left ? TextAnchor.UpperLeft : TextAnchor.UpperRight);
            Place(side.Burnout.rectTransform, anchor, new Vector2(sign * (Margin + driveW + 16f), -Top - BarHeight - 16f), new Vector2(200f, 30f), pivot);

            // Super: three segments and the stock count, bottom corner.
            var bottom = new Vector2(left ? 0f : 1f, 0f);
            var bottomPivot = new Vector2(left ? 0f : 1f, 0f);
            var stockBox = Box(root, "Super Stock", bottom, new Vector2(sign * Margin, 40f), new Vector2(70f, 70f), Frame, bottomPivot);
            side.Stock = Text(stockBox, "0", 54, SuperColor, TextAnchor.MiddleCenter);
            Stretch(side.Stock.rectTransform);
            float superW = 420f, gap = 6f, sw = (superW - gap * 2f) / 3f;
            side.Super = new Image[3];
            side.SuperFill = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var seg = Box(root, "Super " + i, bottom, new Vector2(sign * (Margin + 86f + i * (sw + gap)), 56f), new Vector2(sw, 20f), Empty, bottomPivot);
                side.SuperFill[i] = Fill(seg, "Fill", SuperColor, left);
                side.Super[i] = side.SuperFill[i].GetComponent<Image>();
            }

            side.Combo = Text(root, "", 64, UiKit.Accent, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            Place(side.Combo.rectTransform, new Vector2(left ? 0f : 1f, 0.66f), new Vector2(sign * Margin, 0f), new Vector2(520f, 90f),
                new Vector2(left ? 0f : 1f, 0.5f));
            var o = side.Combo.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(3f, -3f);
            return side;
        }

        // ------------------------------------------------------------------ update

        void LateUpdate()
        {
            if (runner == null || runner.Rules == null) return;
            ref readonly var s = ref runner.State;
            var c = runner.Rules.Config;
            bool training = runner.Setup.Mode == GameMode.Training;

            // Hidden for the intro close-ups (bar the name banner), fading in for ROUND 1.
            float target = runner.InIntro ? 0f : 1f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime * 3f);
            UpdateIntro();

            UpdateSide(_p1, s.P1, s.P2.ComboHits, s.Round.P1Wins, c);
            UpdateSide(_p2, s.P2, s.P1.ComboHits, s.Round.P2Wins, c);

            int secs = s.Round.TimerSeconds(c);
            _timer.text = training ? "∞" : secs.ToString("00");
            bool hurry = !training && secs <= 10 && s.Round.Phase == RoundPhase.Fight;
            _timer.color = hurry && Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f ? HealthLow : UiKit.Ink;

            UpdateCall(s, c);
        }

        /// <summary>Walk-in overlay: letterbox bars, a profile card per close-up, and the VS flash at the cut.</summary>
        void BuildIntro(Transform canvas)
        {
            _intro = new GameObject("Intro", typeof(RectTransform)).GetComponent<RectTransform>();
            _intro.SetParent(canvas, false);
            Stretch(_intro);

            _barTop = Box(_intro, "Letterbox Top", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000f, 120f), Color.black);
            _barBottom = Box(_intro, "Letterbox Bottom", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 120f), Color.black);

            _introCard = Box(_intro, "Profile Card", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(760f, 420f), new Color(0f, 0f, 0f, 0.5f));
            _introHeader = CardText(_introCard, 30, UiKit.Accent, 0.84f, 1f);
            _introName = CardText(_introCard, 110, UiKit.Ink, 0.5f, 0.86f);
            _introTag = CardText(_introCard, 30, UiKit.Ink, 0.4f, 0.52f);
            _introProfile = CardText(_introCard, 30, new Color(0.85f, 0.87f, 0.92f), 0.02f, 0.4f);
            _introProfile.verticalOverflow = VerticalWrapMode.Overflow;

            var flash = Box(_intro, "Flash", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.clear);
            Stretch(flash);
            _flash = flash.GetComponent<Image>();
            _vs = Text(_intro, "VS", 300, UiKit.Accent, TextAnchor.MiddleCenter);
            _vs.rectTransform.anchorMin = _vs.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _vs.rectTransform.sizeDelta = new Vector2(1200f, 420f);
            var o = _vs.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.6f, 0.1f, 0f, 0.95f);
            o.effectDistance = new Vector2(8f, -8f);
        }

        Text CardText(RectTransform card, int size, Color color, float yMin, float yMax)
        {
            var t = Text(card, "", size, color, TextAnchor.UpperLeft);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, yMin);
            rt.anchorMax = new Vector2(1f, yMax);
            rt.offsetMin = new Vector2(40f, 0f);
            rt.offsetMax = new Vector2(-40f, 0f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        void UpdateIntro()
        {
            bool active = runner.InIntro;
            _intro.gameObject.SetActive(active);
            if (!active) return;
            float t = runner.IntroTime;
            var shot = ConceptHaus.Fighting.View.MatchIntro.ShotAt(t);
            float k = ConceptHaus.Fighting.View.MatchIntro.ShotProgress(t);
            float cut = ConceptHaus.Fighting.View.MatchIntro.CutTime;

            // Letterbox slides in at the start and out at the cut.
            float bars = Mathf.Clamp01(t / 0.4f) * (1f - Mathf.InverseLerp(cut - 0.2f, cut, t));
            _barTop.anchoredPosition = new Vector2(0f, (1f - bars) * 120f);
            _barBottom.anchoredPosition = new Vector2(0f, -(1f - bars) * 120f);

            bool card = shot == ConceptHaus.Fighting.View.MatchIntro.Shot.P1Close || shot == ConceptHaus.Fighting.View.MatchIntro.Shot.P2Close;
            _introCard.gameObject.SetActive(card);
            if (card)
            {
                bool first = shot == ConceptHaus.Fighting.View.MatchIntro.Shot.P1Close;
                // Each card sits on the side away from its fighter's face and slides in from that edge.
                var anchor = new Vector2(first ? 1f : 0f, 0.5f);
                _introCard.anchorMin = _introCard.anchorMax = _introCard.pivot = anchor;
                float slide = 1f - Smooth01(k / 0.18f);
                _introCard.anchoredPosition = new Vector2((first ? -80f : 80f) + (first ? 1f : -1f) * slide * 900f, -40f);
                var align = first ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                foreach (var text in new[] { _introHeader, _introName, _introTag, _introProfile }) text.alignment = align;
                _introHeader.text = first ? "PLAYER 1" : "PLAYER 2";
                _introName.text = first ? _p1Name : _p2Name;
                _introName.color = first ? P1Color : P2Color;
                _introTag.text = (first ? _p1Tag : _p2Tag).ToUpperInvariant();
                _introProfile.text = first ? _p1Profile : _p2Profile;
            }

            // VS slams in over the two-shot's end; a white-orange flash peaks on the cut.
            bool versus = shot == ConceptHaus.Fighting.View.MatchIntro.Shot.Versus;
            _vs.gameObject.SetActive(versus);
            if (versus) _vs.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, Smooth01(k * 3f));
            float flash = 1f - Mathf.Abs(t - cut) / 0.25f;
            _flash.color = new Color(1f, 0.85f, 0.55f, Mathf.Clamp01(flash));
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        void UpdateSide(Side side, in FighterState f, int comboAgainst, int wins, in RulesConfig c)
        {
            // Health with a damage trail that waits, then drains to the new value.
            float health = Mathf.Clamp01(f.Health / (float)c.MaxHealth);
            if (health > side.Shown + 0.001f) side.TrailFill = health; // refill (new round, training)
            if (health < side.Shown - 0.0001f) side.LastHitTime = Time.unscaledTime;
            side.Shown = health;
            if (Time.unscaledTime - side.LastHitTime > 0.6f)
                side.TrailFill = Mathf.MoveTowards(side.TrailFill, health, Time.unscaledDeltaTime * 0.6f);
            side.TrailFill = Mathf.Max(side.TrailFill, health);
            SetFill(side.Health, health, side.Left);
            SetFill(side.HealthTrail, side.TrailFill, side.Left);
            var hc = Color.Lerp(HealthLow, HealthFull, Mathf.InverseLerp(0.15f, 0.4f, health));
            if (health < 0.25f && health > 0f && Mathf.Repeat(Time.unscaledTime, 0.4f) < 0.2f) hc = Color.Lerp(hc, Color.white, 0.5f);
            side.HealthImage.color = hc;

            for (int i = 0; i < side.Pips.Length; i++)
            {
                side.Pips[i].gameObject.SetActive(i < c.RoundsToWin);
                side.Pips[i].color = i < wins ? UiKit.Accent : Empty;
            }

            int perBar = Mathf.Max(1, c.DriveBar);
            for (int i = 0; i < DriveSegments; i++)
            {
                float fill = Mathf.Clamp01((f.Drive - i * perBar) / (float)perBar);
                SetFill(side.DriveFill[i], fill, side.Left);
                side.Drive[i].color = f.Burnout ? BurnoutColor : fill >= 1f ? DriveColor : DriveColor * 0.7f;
            }
            side.Burnout.gameObject.SetActive(f.Burnout && Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.4f);

            int superBar = Mathf.Max(1, c.SuperBar);
            int stocked = f.Super / superBar;
            for (int i = 0; i < side.Super.Length; i++)
            {
                float fill = Mathf.Clamp01((f.Super - i * superBar) / (float)superBar);
                SetFill(side.SuperFill[i], fill, side.Left);
                bool full = fill >= 1f;
                side.Super[i].color = full ? Color.Lerp(SuperColor, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f)) : SuperColor * 0.7f;
            }
            side.Stock.text = stocked.ToString();

            // Combo counter: N HITS with a punch on each new hit, kept on screen a moment after the combo ends.
            if (comboAgainst >= 2 && comboAgainst != side.ComboCurrent)
            {
                side.ComboShown = comboAgainst;
                side.ComboTime = Time.unscaledTime;
            }
            side.ComboCurrent = comboAgainst;
            float age = Time.unscaledTime - side.ComboTime;
            bool showCombo = side.ComboShown >= 2 && age < 1.6f;
            side.Combo.gameObject.SetActive(showCombo);
            if (showCombo)
            {
                side.Combo.text = $"{side.ComboShown} HITS";
                side.Combo.rectTransform.localScale = Vector3.one * (1f + 0.35f * Mathf.Clamp01(1f - age / 0.12f));
                var col = side.Combo.color;
                col.a = Mathf.Clamp01((1.6f - age) / 0.3f);
                side.Combo.color = col;
            }
        }

        void UpdateCall(in GameState s, in RulesConfig c)
        {
            string call = RoundCall(s, c);
            if (call != _lastCall)
            {
                _lastCall = call;
                _callSince = Time.unscaledTime;
            }
            _call.gameObject.SetActive(call != null);
            if (call == null) return;
            _call.text = call;
            // The winner is centred by the camera, so their name goes beside them rather than over their head.
            int posing = runner.PosingWinner;
            _call.rectTransform.anchorMin = _call.rectTransform.anchorMax =
                posing == 1 ? new Vector2(0.74f, 0.55f) : posing == 2 ? new Vector2(0.26f, 0.55f) : new Vector2(0.5f, 0.7f);
            // Slams in from large and settles.
            float t = Mathf.Clamp01((Time.unscaledTime - _callSince) / 0.18f);
            _call.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, 1f - (1f - t) * (1f - t));
            var col = _call.color;
            col.a = t;
            _call.color = col;
        }

        string RoundCall(in GameState s, in RulesConfig c)
        {
            if (runner.InIntro) return null;
            var r = s.Round;
            bool training = runner.Setup.Mode == GameMode.Training;
            switch (r.Phase)
            {
                case RoundPhase.Ready:
                    if (r.PhaseFrame >= c.RoundReadyFrames * 2 / 3) return "FIGHT!";
                    bool final = r.P1Wins == c.RoundsToWin - 1 && r.P2Wins == c.RoundsToWin - 1;
                    return final ? "FINAL ROUND" : $"ROUND {r.Round}";
                case RoundPhase.Fight:
                    return !training && r.PhaseFrame < 30 ? "FIGHT!" : null;
                case RoundPhase.KO:
                    if (runner.PosingWinner != 0) return WinnerCall(runner.PosingWinner);
                    if (r.LastWinner == 3) return "DOUBLE K.O.";
                    return Perfect(s, c) ? "K.O.\n<size=70>PERFECT</size>" : "K.O.";
                case RoundPhase.TimeOver:
                    if (runner.PosingWinner != 0) return WinnerCall(runner.PosingWinner);
                    return r.LastWinner == 3 ? "TIME OVER\n<size=70>DRAW</size>" : "TIME OVER";
                case RoundPhase.MatchOver:
                    return runner.PosingWinner != 0 ? WinnerCall(runner.PosingWinner) : r.MatchWinner == 3 ? "DRAW" : null;
                default:
                    return null;
            }
        }

        string WinnerCall(int winner) => $"{(winner == 1 ? _p1Name : _p2Name)}\n<size=90>WINS</size>";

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

        /// <summary>Fills from the screen edge: P1's bars are anchored left, P2's right, so both empty towards the centre.</summary>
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
