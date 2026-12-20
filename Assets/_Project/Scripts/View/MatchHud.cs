using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Debug match HUD drawn with IMGUI: health, Drive (with Burnout) and Super gauges, round timer, round wins, combo counter and
    /// round calls. A stand-in until the styled UI Toolkit HUD; reads state only.
    /// </summary>
    public sealed class MatchHud : MonoBehaviour
    {
        [SerializeField] MonoBehaviour stateProvider;
        [SerializeField] string p1Name = "KAITO";
        [SerializeField] string p2Name = "REN";

        IMatchStateProvider _provider;
        GUIStyle _label, _big, _timer;
        Texture2D _white;
        int _p1Combo, _p2Combo, _p1ComboShown, _p2ComboShown;
        float _p1ComboTime, _p2ComboTime;

        public void SetProvider(IMatchStateProvider provider)
        {
            _provider = provider;
            stateProvider = provider as MonoBehaviour;
        }

        /// <summary>Off when a results screen takes over from the "wins, press Start" text.</summary>
        public bool ShowMatchOverText { get; set; } = true;

        public void SetNames(string p1, string p2)
        {
            p1Name = p1;
            p2Name = p2;
        }

        void Awake() => _provider ??= stateProvider as IMatchStateProvider;

        void Update()
        {
            if (_provider == null) return;
            ref readonly var s = ref _provider.State;
            TrackCombo(s.P2.ComboHits, ref _p1Combo, ref _p1ComboShown, ref _p1ComboTime);
            TrackCombo(s.P1.ComboHits, ref _p2Combo, ref _p2ComboShown, ref _p2ComboTime);
        }

        /// <summary>Keeps the last combo of 2+ hits on screen for a moment after it ends.</summary>
        static void TrackCombo(int hits, ref int current, ref int shown, ref float time)
        {
            if (hits >= 2 && hits != current)
            {
                shown = hits;
                time = Time.unscaledTime;
            }
            current = hits;
        }

        void OnGUI()
        {
            if (_provider == null) return;
            EnsureStyles();
            ref readonly var s = ref _provider.State;
            var c = _provider.Rules.Config;
            float w = Screen.width;
            float barW = w * 0.38f, barH = 22f, top = 16f;

            // Bars are anchored at the screen edges and empty from the centre, P2 mirrored.
            DrawBar(new Rect(20, top, barW, barH), s.P1.Health / (float)c.MaxHealth, true, new Color(1f, 0.8f, 0.2f));
            DrawBar(new Rect(w - 20 - barW, top, barW, barH), s.P2.Health / (float)c.MaxHealth, false, new Color(1f, 0.8f, 0.2f));
            float driveW = barW * 0.6f;
            DrawDrive(new Rect(20, top + barH + 4, driveW, 8), s.P1, c, true);
            DrawDrive(new Rect(w - 20 - driveW, top + barH + 4, driveW, 8), s.P2, c, false);

            float superW = barW * 0.45f, superY = Screen.height - 34f;
            DrawSuper(new Rect(20, superY, superW, 12), s.P1, c, true);
            DrawSuper(new Rect(w - 20 - superW, superY, superW, 12), s.P2, c, false);

            GUI.Label(new Rect(20, top + barH + 14, 300, 24), p1Name + Wins(s.Round.P1Wins, c.RoundsToWin), _label);
            var right = new GUIStyle(_label) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(w - 320, top + barH + 14, 300, 24), Wins(s.Round.P2Wins, c.RoundsToWin) + p2Name, right);
            GUI.Label(new Rect(w / 2 - 50, top - 6, 100, 40), s.Round.TimerSeconds(c).ToString("00"), _timer);

            ShowCombo(_p1ComboShown, _p1ComboTime, new Rect(20, 120, 300, 40), TextAnchor.UpperLeft);
            ShowCombo(_p2ComboShown, _p2ComboTime, new Rect(w - 320, 120, 300, 40), TextAnchor.UpperRight);

            string call = RoundCall(s, c);
            if (call != null) GUI.Label(new Rect(0, Screen.height * 0.3f, w, 180), call, _big);
        }

        string RoundCall(in GameState s, in RulesConfig c)
        {
            var r = s.Round;
            switch (r.Phase)
            {
                case RoundPhase.Ready:
                    return r.PhaseFrame < c.RoundReadyFrames * 2 / 3 ? $"ROUND {r.Round}" : "FIGHT!";
                case RoundPhase.Fight:
                    return r.PhaseFrame < 30 ? "FIGHT!" : null;
                case RoundPhase.KO:
                    return r.LastWinner == 3 ? "DOUBLE K.O." : "K.O.";
                case RoundPhase.TimeOver:
                    return r.LastWinner == 3 ? "TIME OVER - DRAW" : "TIME OVER";
                case RoundPhase.MatchOver:
                    if (!ShowMatchOverText) return null;
                    string winner = r.MatchWinner == 1 ? p1Name : r.MatchWinner == 2 ? p2Name : "NOBODY";
                    return $"{winner} WINS\n<size=24>Press Start to play again</size>";
                default:
                    return null;
            }
        }

        void ShowCombo(int hits, float since, Rect rect, TextAnchor anchor)
        {
            if (hits < 2 || Time.unscaledTime - since > 1.5f) return;
            var style = new GUIStyle(_big) { alignment = anchor, fontSize = 30 };
            GUI.Label(rect, $"{hits} HITS", style);
        }

        static string Wins(int wins, int needed)
        {
            var sb = new System.Text.StringBuilder("  ");
            for (int i = 0; i < needed; i++) sb.Append(i < wins ? "●" : "○");
            sb.Append("  ");
            return sb.ToString();
        }

        void DrawBar(Rect r, float fill, bool fromLeft, Color color)
        {
            fill = Mathf.Clamp01(fill);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, _white);
            GUI.color = color;
            float fw = r.width * fill;
            GUI.DrawTexture(fromLeft ? new Rect(r.x, r.y, fw, r.height) : new Rect(r.xMax - fw, r.y, fw, r.height), _white);
            GUI.color = Color.white;
        }

        static readonly Color DriveColor = new Color(0.3f, 1f, 0.5f);
        static readonly Color BurnoutColor = new Color(0.45f, 0.45f, 0.45f);
        static readonly Color SuperColor = new Color(0.3f, 0.7f, 1f);

        /// <summary>Six segments; grey and labelled while in Burnout.</summary>
        void DrawDrive(Rect r, in FighterState f, in RulesConfig c, bool fromLeft)
        {
            int bars = Mathf.Max(1, c.DriveMax / c.DriveBar);
            DrawSegments(r, f.Drive, c.DriveBar, bars, fromLeft, f.Burnout ? BurnoutColor : DriveColor);
            if (!f.Burnout) return;
            var style = new GUIStyle(_label) { fontSize = 12, alignment = fromLeft ? TextAnchor.UpperLeft : TextAnchor.UpperRight };
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.4f;
            if (blink) GUI.Label(new Rect(r.x, r.yMax + 2, r.width, 16), "BURNOUT", style);
        }

        /// <summary>Three segments and the stocked bar count, at the bottom of the screen.</summary>
        void DrawSuper(Rect r, in FighterState f, in RulesConfig c, bool fromLeft)
        {
            DrawSegments(r, f.Super, c.SuperBar, c.SuperBars, fromLeft, SuperColor);
            int stocked = f.Super / c.SuperBar;
            var style = new GUIStyle(_label) { fontSize = 22, alignment = fromLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight };
            var label = fromLeft ? new Rect(r.xMax + 8, r.y - 8, 40, 28) : new Rect(r.x - 48, r.y - 8, 40, 28);
            GUI.Label(label, stocked.ToString(), style);
        }

        void DrawSegments(Rect r, int value, int perSegment, int segments, bool fromLeft, Color color)
        {
            const float gap = 3f;
            float segW = (r.width - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                // Segment 0 sits at the screen edge, so the gauge empties towards the centre.
                float x = fromLeft ? r.x + i * (segW + gap) : r.xMax - (i + 1) * segW - i * gap;
                float fill = Mathf.Clamp01((value - i * perSegment) / (float)perSegment);
                DrawBar(new Rect(x, r.y, segW, r.height), fill, fromLeft, fill >= 1f ? color : color * 0.7f);
            }
        }

        void EnsureStyles()
        {
            if (_label != null) return;
            _white = Texture2D.whiteTexture;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _timer = new GUIStyle(_label) { fontSize = 34, alignment = TextAnchor.UpperCenter };
            _big = new GUIStyle(_label) { fontSize = 56, alignment = TextAnchor.MiddleCenter, richText = true };
        }
    }
}
