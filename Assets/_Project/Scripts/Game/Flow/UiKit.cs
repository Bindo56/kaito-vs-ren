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
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.95f, 0.95f, 0.97f);
        public static readonly Color Accent = new Color(1f, 0.78f, 0.2f);
        public static readonly Color Shade = new Color(0.04f, 0.05f, 0.08f, 0.82f);

        static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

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
            es.AddComponent<InputSystemUIInputModule>();
        }

        /// <summary>A full-screen panel with a vertical stack of children, centred.</summary>
        public static RectTransform Screen(Transform canvas, string name, Color background)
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
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height > 0 ? height : size * 1.6f);
            var shadow = go.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(3, -3);
            return t;
        }

        public static Button Button(Transform parent, string text, Action onClick, float width = 460f, float height = 72f)
        {
            var go = new GameObject("Button " + text, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.16f, 0.18f, 0.24f, 0.95f);
            var button = go.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.16f, 0.18f, 0.24f);
            colors.highlightedColor = new Color(0.32f, 0.36f, 0.48f);
            colors.selectedColor = Accent;
            colors.pressedColor = new Color(1f, 0.6f, 0.1f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick?.Invoke());

            var label = Label(go.transform, text, 34, Ink, width, height);
            var rt = (RectTransform)label.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return button;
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
