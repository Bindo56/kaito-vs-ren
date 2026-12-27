using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// Where the fight takes place and, against the CPU, how good it is. There is one stage so far; the second card only
    /// says that another is on its way.
    /// </summary>
    public static class StageSelectScreen
    {
        public const int Levels = 8;

        static readonly string[] LevelText =
        {
            "Learning the controls", "Easy", "Steady", "Holds its own", "Quick", "Tough", "Very tough", "Punishes everything",
        };

        /// <param name="level">The CPU's level, or 0 when nobody needs one.</param>
        public static void Build(Transform screen, int level, Action<int> setLevel, Action fight)
        {
            UiKit.Backdrop(screen, "Street_Day");
            var sheet = UiKit.Sheet(screen);
            UiKit.Shape(sheet, "Lower Panel", MenuArt.Ink, -1000f, 660f, 3920f, 1000f);
            UiKit.Shape(sheet, "Title Panel", MenuArt.Ink, -1315f, -30f, 2000f, 430f, 70f / 430f);
            UiKit.Words(sheet, "CHOOSE THE STAGE", 46, new Color32(189, 183, 170, 255), 70f, 38f, 600f, 70f);
            Entrance.Stamp(UiKit.Picture(sheet, MenuArt.Get("Title_InkStreet"), 48f, 106f, 182f), 0.1f);
            UiKit.Shape(sheet, "Day", MenuArt.Red, 72f, 302f, 92f, 62f);
            UiKit.Words(sheet, "DAY", 40, MenuArt.Paper, 72f, 302f, 92f, 60f, TextAnchor.MiddleCenter);
            UiKit.Words(sheet, "TOKYO BACK STREET", 40, MenuArt.Paper, 184f, 302f, 500f, 60f);

            // the one that is ready
            var day = new GameObject("Button Day", typeof(RectTransform)).GetComponent<RectTransform>();
            day.SetParent(sheet, false);
            UiKit.Put(day, 480f, 694f, 440f, 256f);
            var button = UiKit.Painted(day.gameObject, new Vector2(70f, 44f));
            button.onClick.AddListener(() => fight());
            Card(day, MenuArt.Get("Street_Day"), "INK STREET", "DAY", MenuArt.Yellow, 440f, 256f);
            Entrance.Slide(day, new Vector2(0f, -400f), 0.05f);

            var soon = new GameObject("Coming Soon", typeof(RectTransform)).GetComponent<RectTransform>();
            soon.SetParent(sheet, false);
            UiKit.Put(soon, 1030f, 716f, 370f, 216f);
            Card(soon, MenuArt.Get("Coming_Soon"), "NEXT STAGE", "", MenuArt.Paper, 370f, 216f);
            Entrance.Slide(soon, new Vector2(0f, -400f), 0.12f);

            var alone = new Navigation { mode = Navigation.Mode.None };
            button.navigation = alone;
            if (level > 0)
            {
                Difficulty(sheet, button, level, setLevel, fight);
                UiKit.Footer(sheet, "ENTER|A|FIGHT", "W S|+|STAGE OR CPU LEVEL", "A D|+|CHANGE LEVEL", "ESC|B|BACK");
            }
            else UiKit.Footer(sheet, "ENTER|A|FIGHT", "ESC|B|BACK");
            UiKit.Select(button);
        }

        static void Card(RectTransform card, Sprite picture, string title, string note, Color noteColor, float width, float height)
        {
            const float lean = 0.09f;
            UiKit.Shape(card, "Paper", MenuArt.Paper, -5f, -5f, width + 10f, height + 10f, lean);
            UiKit.Shape(card, "Edge", MenuArt.Ink, 0f, 0f, width, height, lean);
            // leaning around their own middles, the parts must be moved to sit in one leaning card
            float pictureHeight = height - 62f, off = (height - pictureHeight) * 0.5f - 8f;
            UiKit.Shape(card, "Picture", Color.white, 8f + off * lean, 8f, width - 16f, pictureHeight, lean, picture);
            UiKit.Words(card, title, 34, MenuArt.Paper, 18f, height - 53f, 300f, 50f);
            UiKit.Words(card, note, 34, noteColor, width - 140f, height - 53f, 110f, 50f, TextAnchor.MiddleRight);
        }

        static void Difficulty(Transform sheet, Button stage, int level, Action<int> setLevel, Action fight)
        {
            UiKit.Shape(sheet, "CPU Panel", MenuArt.Ink, 1330f, 130f, 1000f, 440f, -40f / 440f);
            var stroke = UiKit.Shape(sheet, "CPU Stroke", MenuArt.Red, 1346f, 146f, 300f, 92f, 0f, MenuArt.Get("Brush_Short"));
            UiKit.Words(sheet, "CPU LEVEL", 46, MenuArt.Paper, 1376f, 160f, 300f, 64f);
            var number = UiKit.Words(sheet, "", 64, MenuArt.Yellow, 1762f, 150f, 100f, 84f, TextAnchor.MiddleRight);
            var says = UiKit.Words(sheet, "", 32, MenuArt.Paper, 1376f, 462f, 480f, 50f);

            var bars = new LevelBar[Levels];
            var digits = new Text[Levels];
            var fills = new Image[Levels];
            var edges = new Image[Levels];
            void Show(int now, bool chosen)
            {
                number.text = now.ToString();
                says.text = LevelText[now - 1];
                stroke.enabled = chosen;
                for (int i = 0; i < Levels; i++)
                {
                    fills[i].color = i + 1 == now ? MenuArt.Red : i + 1 < now ? MenuArt.Yellow : MenuArt.Empty;
                    digits[i].color = i + 1 < now ? MenuArt.Ink : MenuArt.Paper;
                    edges[i].color = chosen && i + 1 == now ? MenuArt.Yellow : MenuArt.Paper;
                }
                // up from the stage lands on the level it is set to
                stage.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = bars[now - 1], selectOnDown = bars[now - 1] };
            }
            for (int i = 0; i < Levels; i++)
            {
                int l = i + 1;
                float height = 48f + i * 17f, x = 1376f + i * 60f, y = 440f - height;
                const float lean = 0.14f;
                edges[i] = UiKit.Shape(sheet, "Level Edge " + l, MenuArt.Paper, x + height * lean * 0.5f, y, 52f, height, lean);
                fills[i] = UiKit.Shape(sheet, "Level " + l, MenuArt.Empty, x + height * lean * 0.5f + 4f, y + 4f, 44f, height - 8f, lean);
                fills[i].raycastTarget = true;
                digits[i] = UiKit.Words(sheet, l.ToString(), 34, MenuArt.Paper, x + 2f, 396f, 52f, 40f, TextAnchor.MiddleCenter);
                bars[i] = fills[i].gameObject.AddComponent<LevelBar>();
                bars[i].transition = Selectable.Transition.None;
                bars[i].Submitted = fight;
                bars[i].gameObject.AddComponent<SelectionWatch>().Changed = on =>
                {
                    if (!on)
                    {
                        edges[l - 1].color = MenuArt.Paper;
                        stroke.enabled = false;
                        return;
                    }
                    if (l != level) MenuSound.Play("Level", 1f, 0f, 0.8f + 0.07f * l); // the higher the harder
                    level = l;
                    setLevel(l);
                    Show(l, true);
                };
            }
            for (int i = 0; i < Levels; i++)
                bars[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = bars[Mathf.Max(0, i - 1)],
                    selectOnRight = bars[Mathf.Min(Levels - 1, i + 1)],
                    selectOnUp = stage,
                    selectOnDown = stage,
                };
            Show(Mathf.Clamp(level, 1, Levels), false);
        }
    }

    /// <summary>One step of the CPU level: moving onto it, or a click, picks it, and the key or button that confirms starts the fight.</summary>
    public sealed class LevelBar : Selectable, ISubmitHandler
    {
        public Action Submitted;
        public void OnSubmit(BaseEventData eventData) => Submitted?.Invoke();
    }
}
