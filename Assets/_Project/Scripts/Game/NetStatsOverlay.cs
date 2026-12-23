using ConceptHaus.Fighting.Net;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>Debug readout of the rollback session: ping, frame advantage, rollbacks, stalls and desyncs.</summary>
    [RequireComponent(typeof(MatchRunner))]
    public sealed class NetStatsOverlay : MonoBehaviour
    {
        MatchRunner _runner;
        GUIStyle _style;

        void Awake() => _runner = GetComponent<MatchRunner>();

        void OnGUI()
        {
            var session = _runner.Session;
            if (session == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            NetStats s = session.Stats;
            var net = _runner.Network;
            string text =
                $"ROLLBACK ({(net != null ? "loopback" : "online, player " + session.LocalSide)})  ping {s.RoundTripMs} ms  delay {session.Settings.InputDelay}f  adv {s.FrameAdvantage:+0.0;-0.0}\n" +
                $"frame {s.Frame}  confirmed {s.ConfirmedFrame}  rollback last {s.LastRollback} max {s.MaxRollback}  " +
                $"stalls {s.Stalls}  waits {s.Waits}\n" +
                $"hashes checked {s.HashesCompared}  desyncs {s.Desyncs}" +
                (net != null ? $"  packets lost {net.Dropped}/{net.Sent}" : "");
            var rect = new Rect(20, Screen.height - 120, 700, 60);
            GUI.color = new Color(0, 0, 0, 0.5f);
            GUI.DrawTexture(new Rect(rect.x - 6, rect.y - 4, 560, 58), Texture2D.whiteTexture);
            GUI.color = s.Desyncs > 0 ? Color.red : Color.white;
            GUI.Label(rect, text, _style);
            GUI.color = Color.white;
        }
    }
}
