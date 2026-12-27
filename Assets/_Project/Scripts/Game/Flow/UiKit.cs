using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// Builds the menu screens in code with uGUI: one canvas, full-screen panels, labels and buttons that a
    /// keyboard or pad can navigate. Code-built so the screens need no hand-made prefabs and diff cleanly.
    /// Simple screens stack their parts (<see cref="Screen"/>); drawn ones place them on a 1920 x 1080 sheet
    /// (<see cref="Sheet"/>), measured from the top left corner.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.95f, 0.95f, 0.97f);
        public static readonly Color Accent = new Color(1f, 0.78f, 0.2f);
        public static readonly Color Shade = new Color(0.04f, 0.05f, 0.08f, 0.93f);

        /// <summary>Up to this size text is set in the narrow letters, above it in the heavy ones.</summary>
        const int SmallText = 32;

        /// <summary>The share of a button's width its stroke goes on for, so that long words stay on the full paint.</summary>
        const float DryEnd = 0.18f;

        public static Canvas CreateCanvas(Transform parent, int sortOrder)
        {
            var go = new GameObject("Menu Canvas", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            // a click beside the buttons must not leave the keys and pad without a cursor
            es.AddComponent<InputSystemUIInputModule>().deselectOnBackgroundClick = false;
        }

        /// <summary>A full-screen panel, with its children in a centred vertical stack or placed by hand.</summary>
        public static RectTransform Screen(Transform canvas, string name, Color background, bool stacked = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = background;
            img.raycastTarget = background.a > 0f;
            if (!stacked) return rt;
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 18f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>A horizontal row inside a screen.</summary>
        public static RectTransform Row(Transform parent, float width = 1400f, float height = 90f)
        {
            var go = new GameObject("Row", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 18f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rt;
        }

        public static Text Label(Transform parent, string text, int size, Color color, float width = 1600f, float height = 0f)
        {
            var t = Line(parent, text, size, color, width, height);
            t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);
            return t;
        }

        static Text Line(Transform parent, string text, int size, Color color, float width, float height)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = size > SmallText ? MenuArt.Letters : MenuArt.Small;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height > 0 ? height : size * 1.6f);
            return t;
        }

        public static Button Button(Transform parent, string text, Action onClick, float width = 460f, float height = 72f)
        {
            var go = new GameObject("Button " + text, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
            bool isShort = width < height * 4f;
            var button = Painted(go, new Vector2(10f, 6f), MenuArt.Ink, isShort ? "Brush_Short" : "Brush", isShort ? 0f : width * DryEnd);
            button.onClick.AddListener(() => onClick?.Invoke());

            var label = Label(go.transform, text, 34, Ink, width, height);
            var rt = (RectTransform)label.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return button;
        }

        /// <summary>Makes an object a button that gets a stroke of red paint behind it while the cursor is on it.</summary>
        /// <param name="over">How far the paint reaches past the object on each side.</param>
        /// <param name="rest">The paint's colour without the cursor; none when left out.</param>
        /// <param name="tail">How much further it reaches on the right, where the stroke runs dry.</param>
        public static Button Painted(GameObject go, Vector2 over, Color? rest = null, string brush = "Brush", float tail = 0f)
        {
            var paint = Part(go.transform, "Paint", MenuArt.Get(brush), Color.white);
            paint.rectTransform.anchorMin = Vector2.zero;
            paint.rectTransform.anchorMax = Vector2.one;
            paint.rectTransform.offsetMin = -over;
            paint.rectTransform.offsetMax = over + new Vector2(tail, 0f);
            paint.raycastTarget = true;
            var idle = rest ?? new Color(MenuArt.Red.r, MenuArt.Red.g, MenuArt.Red.b, 0f);
            paint.canvasRenderer.SetColor(idle); // before the button fades it from what it finds
            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // it starts on the object's own picture, which must keep its colour
            var colors = button.colors;
            colors.normalColor = idle;
            colors.disabledColor = idle;
            colors.highlightedColor = MenuArt.Red;
            colors.selectedColor = MenuArt.Red;
            colors.pressedColor = new Color(1f, 0.45f, 0.1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            button.targetGraphic = paint;
            button.transition = Selectable.Transition.ColorTint;
            go.AddComponent<SelectOnHover>();
            return button;
        }

        // ------------------------------------------------------------------ drawn screens

        /// <summary>A 1920 x 1080 sheet in the middle of a screen.</summary>
        public static RectTransform Sheet(Transform screen)
        {
            var rt = new GameObject("Sheet", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(screen, false);
            rt.sizeDelta = new Vector2(1920f, 1080f);
            rt.gameObject.AddComponent<FitFrame>();
            return rt;
        }

        /// <summary>A picture that fills the screen whatever its shape.</summary>
        public static Image Backdrop(Transform screen, string picture)
        {
            var img = Part(screen, picture, MenuArt.Get(picture), Color.white);
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f / 9f;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return img;
        }

        /// <summary>A picture on a sheet, in its own proportions.</summary>
        public static Image Picture(Transform sheet, Sprite picture, float x, float y, float height, bool flipped = false)
        {
            float width = picture != null ? height * picture.rect.width / picture.rect.height : height;
            var img = Part(sheet, picture != null ? picture.name : "Missing Picture", picture, picture != null ? Color.white : Color.clear);
            Put(img.rectTransform, x, y, width, height);
            if (flipped) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            return img;
        }

        /// <summary>A filled shape on a sheet, leaning by the slope.</summary>
        public static Image Shape(Transform sheet, string name, Color color, float x, float y, float width, float height, float slope = 0f, Sprite picture = null)
        {
            var img = Part(sheet, name, picture, color);
            Put(img.rectTransform, x, y, width, height);
            Slant.Add(img, slope);
            return img;
        }

        /// <summary>A line of text on a sheet.</summary>
        public static Text Words(Transform sheet, string text, int size, Color color, float x, float y, float width, float height, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Line(sheet, text, size, color, width, height);
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Put(t.rectTransform, x, y, width, height);
            return t;
        }

        /// <summary>The bar along the bottom with what the keys and pad buttons do: "ENTER|A|SELECT".</summary>
        public static RectTransform Footer(Transform sheet, params string[] keys)
        {
            var bar = Shape(sheet, "Footer", MenuArt.Ink, -1000f, 1002f, 3920f, 600f).rectTransform;
            Shape(sheet, "Footer Line", MenuArt.Ink, -1000f, 991f, 3920f, 5f);
            float x = 1070f;
            foreach (var key in keys)
            {
                var part = key.Split('|');
                x += Chip(bar, part[0], "Key", x) + 8f;
                x += Chip(bar, part[1], "Pad", x) + 12f;
                var what = Words(bar, part[2], 30, MenuArt.Paper, x, 14f, 10f, 48f);
                x += what.preferredWidth + 48f;
            }
            return bar;
        }

        static float Chip(Transform bar, string text, string shape, float x)
        {
            var frame = Shape(bar, "Key " + text, MenuArt.Paper, x, 17f, 44f, 44f, 0f, MenuArt.Get(shape));
            var label = Words(bar, text, 24, MenuArt.Paper, x, 17f, 44f, 42f, TextAnchor.MiddleCenter);
            if (shape != "Key") return 44f;
            float width = Mathf.Max(44f, label.preferredWidth + 24f);
            frame.type = Image.Type.Sliced;
            Put(frame.rectTransform, x, 17f, width, 44f);
            Put(label.rectTransform, x, 17f, width, 42f);
            return width;
        }

        static Image Part(Transform parent, string name, Sprite picture, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = picture;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Places a part by its top left corner, measured from its parent's.</summary>
        public static void Put(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f); // so that flips and stamps stay in place
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x + width * 0.5f, -y - height * 0.5f);
        }

        /// <summary>A one-line text box. <paramref name="onChange"/> gets the text after every edit.</summary>
        public static InputField Input(Transform parent, string text, int maxLength, Action<string> onChange, float width = 640f, float height = 72f)
        {
            var go = new GameObject("Input", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
            var img = go.AddComponent<Image>();
            img.color = Color.white; // tinted by the colours below
            var label = Label(go.transform, "", 34, Ink, width, height);
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rt = (RectTransform)label.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(16f, 0f);
            rt.offsetMax = new Vector2(-16f, 0f);
            var input = go.AddComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = label;
            input.characterLimit = maxLength;
            input.shouldActivateOnSelect = false; // a pad passing over it must not get stuck typing
            input.customCaretColor = true;
            input.caretColor = Accent;
            input.caretWidth = 3;
            var colors = input.colors;
            colors.normalColor = new Color(0.1f, 0.11f, 0.15f);
            colors.highlightedColor = new Color(0.2f, 0.23f, 0.32f);
            colors.selectedColor = new Color(0.24f, 0.28f, 0.4f);
            colors.pressedColor = colors.selectedColor;
            input.colors = colors;
            input.text = text;
            input.onValueChanged.AddListener(t => onChange(t));
            return input;
        }

        public static void Select(Selectable s)
        {
            if (s == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(s.gameObject);
        }
    }
}
