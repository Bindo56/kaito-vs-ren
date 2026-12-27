using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>The two fighters face to face while the fight is made ready.</summary>
    public sealed class VersusScreen : MonoBehaviour
    {
        const float Lean = 280f / 1080f;

        RectTransform _bar;
        float _seconds, _time;

        /// <param name="left">Name, who plays them and their style.</param>
        public static void Build(Transform screen, (string name, string player, string style) left, (string name, string player, string style) right, string rules, float seconds)
        {
            var s = screen.gameObject.AddComponent<VersusScreen>();
            s._seconds = Mathf.Max(0.1f, seconds);
            var sheet = UiKit.Sheet(screen);
            // past the pictures, on wider screens, the street goes on in the fighter's colour
            UiKit.Shape(sheet, "Left Colour", MenuArt.ColorOf(left.name), -1000f, -500f, 1500f, 2080f);
            UiKit.Shape(sheet, "Right Colour", MenuArt.ColorOf(right.name), 1420f, -500f, 1500f, 2080f);
            var street = MenuArt.Get("Street_Faint");
            UiKit.Shape(sheet, "Left Street", StreetOf(left.name), -1920f, 0f, 1925f, 1080f, 0f, street);
            UiKit.Shape(sheet, "Right Street", StreetOf(right.name), 1915f, 0f, 1925f, 1080f, 0f, street);
            Entrance.Slide(UiKit.Picture(sheet, MenuArt.Of("Versus", left.name, "_L"), 0f, 0f, 1080f), new Vector2(-1200f, 0f), 0f, 0.3f);
            Entrance.Slide(UiKit.Picture(sheet, MenuArt.Of("Versus", right.name, "_R"), 820f, 0f, 1080f), new Vector2(1200f, 0f), 0f, 0.3f);
            UiKit.Shape(sheet, "Cut Edge", MenuArt.Paper, 944f, 0f, 32f, 1080f, Lean);
            UiKit.Shape(sheet, "Cut", MenuArt.Ink, 951f, 0f, 18f, 1080f, Lean);

            Name(sheet, left, true);
            Name(sheet, right, false);

            MenuSound.Play("Versus");
            var blot = UiKit.Shape(sheet, "Blot", MenuArt.Ink, 650f, 190f, 620f, 620f, 0f, MenuArt.Get("Blot_Wide"));
            Entrance.Stamp(blot, 0.3f);
            Entrance.Stamp(UiKit.Picture(sheet, MenuArt.Get("Title_VS"), 775f, 305f, 380f), 0.34f);

            var footer = UiKit.Footer(sheet);
            UiKit.Words(footer, "INK STREET, DAY", 34, MenuArt.Paper, 1070f, 12f, 500f, 52f);
            UiKit.Words(footer, rules, 34, MenuArt.Paper, 1560f, 12f, 800f, 52f, TextAnchor.MiddleCenter);
            UiKit.Words(footer, "GET READY", 34, MenuArt.Paper, 2300f, 12f, 200f, 52f, TextAnchor.MiddleRight);
            UiKit.Shape(footer, "Time Edge", MenuArt.Paper, 2520f, 26f, 330f, 26f, 0.25f);
            UiKit.Shape(footer, "Time Empty", MenuArt.Ink, 2524f, 30f, 322f, 18f, 0.25f);
            s._bar = UiKit.Shape(footer, "Time", MenuArt.Yellow, 2524f, 30f, 322f, 18f, 0.25f).rectTransform;
            s._bar.pivot = new Vector2(0f, 0.5f);
            s._bar.anchoredPosition = new Vector2(2524f, -39f);
            s.Update();
        }

        /// <summary>The colour the versus pictures have at their outer edge.</summary>
        static Color StreetOf(string fighter) => MenuArt.LooksLeft(fighter) ? new Color(0.86f, 0.22f, 0.11f) : new Color(0.14f, 0.36f, 0.94f);

        static void Name(Transform sheet, (string name, string player, string style) who, bool left)
        {
            // the strip ends short of the cut, which leans the same way
            var strip = UiKit.Shape(sheet, "Name Strip", MenuArt.Ink, left ? -1140f : 1030f, 778f, 2010f, 188f, Lean).rectTransform;
            Entrance.Slide(strip, new Vector2(left ? -1200f : 1200f, 0f), 0.15f);
            var name = UiKit.Picture(sheet, MenuArt.Of("Name", who.name), 0f, 758f, 228f).rectTransform;
            float half = name.sizeDelta.x * 0.5f;
            name.anchoredPosition = new Vector2(left ? 54f + half : 1866f - half, name.anchoredPosition.y);
            Entrance.Stamp(name, 0.25f);
            float x = left ? 54f + 2f * half + 26f : 1866f - 2f * half - 26f - 400f;
            var align = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            Entrance.Slide(UiKit.Words(sheet, who.player, 34, MenuArt.Paper, x, 822f, 400f, 50f, align), new Vector2(left ? -900f : 900f, 0f), 0.15f);
            Entrance.Slide(UiKit.Words(sheet, who.style, 34, MenuArt.ColorOf(who.name), x, 872f, 400f, 50f, align), new Vector2(left ? -900f : 900f, 0f), 0.15f);
        }

        void Update()
        {
            _time += Time.unscaledDeltaTime;
            _bar.localScale = new Vector3(Mathf.Clamp01(_time / _seconds), 1f, 1f);
        }
    }
}
