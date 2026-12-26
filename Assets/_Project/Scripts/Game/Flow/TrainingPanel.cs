using ConceptHaus.Fighting.AI;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>Training readout on the left of the screen: startup, frame advantage, damage and dummy settings.</summary>
    public sealed class TrainingPanel : MonoBehaviour
    {
        static readonly Color Plus = new Color(0.45f, 0.85f, 1f);
        static readonly Color Minus = new Color(1f, 0.45f, 0.4f);

        MatchRunner _runner;
        Text _text;

        public static TrainingPanel Create(Transform canvas, MatchRunner runner)
        {
            var go = new GameObject("Training Panel", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(40f, -340f);
            rt.sizeDelta = new Vector2(520f, 330f);
            go.AddComponent<Image>().color = new Color(0.04f, 0.05f, 0.08f, 0.88f);

            var panel = go.AddComponent<TrainingPanel>();
            panel._runner = runner;
            panel._text = UiKit.Label(go.transform, "", 30, UiKit.Ink, 480f, 310f);
            panel._text.alignment = TextAnchor.UpperLeft;
            panel._text.supportRichText = true;
            var trt = (RectTransform)panel._text.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(20f, 10f);
            trt.offsetMax = new Vector2(-20f, -14f);
            return panel;
        }

        void LateUpdate()
        {
            if (_runner == null) return;
            var m = _runner.Meter;
            var d = _runner.Dummy;
            string adv = m.HasAdvantage ? Signed(m.Advantage) : "-";
            _text.text =
                $"<color=#FFC733>TRAINING</color>\n" +
                $"Startup      {(m.Startup > 0 ? m.Startup + "f" : "-")}\n" +
                $"{(m.OnBlock ? "On block" : "On hit  ")}     {adv}\n" +
                $"Damage       {m.LastDamage}\n" +
                $"Combo        {m.ComboHits} hits, {m.ComboDamage}\n" +
                $"<size=24>Dummy {Name(d.Stance)} · guard {Name(d.Guard)}\n" +
                $"Esc: dummy settings, reset</size>";
        }

        static string Signed(int v)
        {
            var c = ColorUtility.ToHtmlStringRGB(v >= 0 ? Plus : Minus);
            return $"<color=#{c}>{(v > 0 ? "+" : "")}{v}</color>";
        }

        public static string Name(DummyStance s) => s switch { DummyStance.Crouch => "crouch", DummyStance.Jump => "jump", _ => "stand" };

        public static string Name(DummyGuard g) => g switch
        {
            DummyGuard.All => "all",
            DummyGuard.AfterFirstHit => "after first hit",
            DummyGuard.Random => "random",
            _ => "none",
        };
    }
}
