using System;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>The first screen: the game's name, the list of modes and both fighters in front of the street.</summary>
    public static class MainMenuScreen
    {
        public struct Item
        {
            public string Title, Help;
            public Action Chosen;

            public Item(string title, string help, Action chosen)
            {
                Title = title;
                Help = help;
                Chosen = chosen;
            }
        }

        const float FirstRow = 478f, RowStep = 84f;

        public static void Build(Transform screen, params Item[] items)
        {
            UiKit.Backdrop(screen, "Street_Low");
            var sheet = UiKit.Sheet(screen);
            Entrance.Slide(UiKit.Picture(sheet, MenuArt.Of("Paint", "Kaito"), 735f, 150f, 820f, true), new Vector2(-300f, -200f), 0.15f);
            Entrance.Slide(UiKit.Picture(sheet, MenuArt.Of("Paint", "Ren"), 1175f, 60f, 900f), new Vector2(200f, -400f), 0.2f);
            Entrance.Slide(UiKit.Picture(sheet, MenuArt.Of("Hero", "Ren"), 1255f, 20f, 1330f), new Vector2(700f, 0f), 0.1f);
            Entrance.Slide(UiKit.Picture(sheet, MenuArt.Of("Hero", "Kaito"), 800f, 75f, 1370f), new Vector2(900f, 0f), 0f);

            const float lean = 240f / 1080f;
            UiKit.Shape(sheet, "Panel", MenuArt.Ink, -1320f, 0f, 2000f, 1080f, lean);
            UiKit.Shape(sheet, "Panel Line", MenuArt.Ink, 698f, 0f, 14f, 1080f, lean);
            Entrance.Stamp(UiKit.Picture(sheet, MenuArt.Get("Logo"), 62f, 24f, 402f), 0.12f);

            var footer = UiKit.Footer(sheet, "ENTER|A|SELECT");
            var help = UiKit.Words(footer, "", 30, MenuArt.Paper, 2150f, 14f, 700f, 48f, TextAnchor.MiddleRight);

            var rows = new Button[items.Length];
            for (int i = 0; i < items.Length; i++) rows[i] = Row(sheet, items[i], i, help);
            for (int i = 0; i < rows.Length; i++)
                rows[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i + rows.Length - 1) % rows.Length],
                    selectOnDown = rows[(i + 1) % rows.Length],
                };
            UiKit.Select(rows[0]);
        }

        static Button Row(Transform sheet, Item item, int index, Text help)
        {
            var row = new GameObject("Button " + item.Title, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(sheet, false);
            UiKit.Put(row, 40f - index * 8f, FirstRow + index * RowStep, 600f, 76f);
            row.localRotation = Quaternion.Euler(0f, 0f, 2f);
            var button = UiKit.Painted(row.gameObject, new Vector2(14f, 24f));
            button.onClick.AddListener(() => item.Chosen());
            var title = UiKit.Words(row, item.Title, 56, MenuArt.Paper, 72f, 0f, 500f, 76f);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.anchoredPosition = new Vector2(72f, -38f);
            row.gameObject.AddComponent<SelectionWatch>().Changed = on =>
            {
                title.transform.localScale = Vector3.one * (on ? 1.3f : 1f);
                if (on) help.text = item.Help;
            };
            return button;
        }
    }
}
