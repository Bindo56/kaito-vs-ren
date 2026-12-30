using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The card that introduces a fighter in the entrance: their painted name on a stroke of their colour, and below it
    /// their line and profile on the same paper card as in the fighter select.
    /// </summary>
    public sealed class ProfileCard
    {
        public const float Height = 420f;
        const float LeastWidth = 384f, Edge = 18f, LabelWidth = 88f;
        const float NameHeight = 130f, CardTop = 150f, LineHeight = 44f, RowHeight = 52f, Border = 5f;

        readonly RectTransform _root;
        readonly bool _first;
        RectTransform _content, _name, _paint;
        string _fighter, _tagline, _profile;

        public float Width { get; private set; }

        /// <param name="first">Player 1's card lies at the right edge of the picture, player 2's at the left one.</param>
        public ProfileCard(Transform parent, bool first)
        {
            _first = first;
            _root = Layer(parent, first ? "Player 1" : "Player 2");
        }

        public bool Active { set => _root.gameObject.SetActive(value); }

        /// <summary>Writes the card again if it is about somebody else now.</summary>
        /// <param name="profile">Lines of "Label  value"; a wide gap puts two of them on one line.</param>
        public void Fill(string fighter, string tagline, string profile)
        {
            if (_content != null && fighter == _fighter && tagline == _tagline && profile == _profile) return;
            _fighter = fighter;
            _tagline = tagline;
            _profile = profile;
            if (_content != null)
            {
                if (Application.isPlaying) Object.Destroy(_content.gameObject);
                else Object.DestroyImmediate(_content.gameObject);
            }
            _content = Layer(_root, "Content");
            Draw(fighter, tagline.ToUpperInvariant(), profile.Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>The name is stamped on as the card arrives.</summary>
        /// <param name="k">How far the close-up is, 0 to 1.</param>
        public void Stamp(float k)
        {
            float landed = Mathf.InverseLerp(0.1f, 0.2f, k);
            landed = 1f - (1f - landed) * (1f - landed);
            _name.localScale = k < 0.1f ? Vector3.zero : Vector3.one * Mathf.Lerp(1.7f, 1f, landed);
            _paint.localScale = new Vector3((_first ? -1f : 1f) * landed, 1f, 1f);
        }

        void Draw(string fighter, string tagline, string[] lines)
        {
            var paint = UiKit.Shape(_content, "Paint", MenuArt.ColorOf(fighter), 0f, 0f, 1f, 1f, 0f, MenuArt.Get("Brush_Short"));
            // The practice room gives a name and nothing to write below it.
            Width = tagline.Length + lines.Length > 0 ? DrawPaper(MenuArt.ColorOf(fighter), tagline, lines) : LeastWidth;
            UiKit.Put(paint.rectTransform, 0f, 18f, Width, 146f);

            float chip = _first ? 0f : Width - 118f;
            UiKit.Shape(_content, "Player Plate", MenuArt.Ink, chip, 34f, 118f, 36f, 0.12f);
            UiKit.Words(_content, _first ? "PLAYER 1" : "PLAYER 2", 28, MenuArt.Paper, chip, 34f, 118f, 36f, TextAnchor.MiddleCenter).font = MenuArt.Letters;

            _name = UiKit.Picture(_content, MenuArt.Of("Name", fighter), 0f, 26f, NameHeight).rectTransform;
            float half = _name.sizeDelta.x * 0.5f;
            _name.anchoredPosition = new Vector2(_first ? Width + 6f - half : half - 6f, _name.anchoredPosition.y);
            _name.localRotation = Quaternion.Euler(0f, 0f, _first ? -3f : 3f);
            _paint = paint.rectTransform;
        }

        /// <summary>The tagline on a band of colour and the profile in rows below it. Returns the card's width.</summary>
        float DrawPaper(Color color, string tagline, string[] lines)
        {
            var shadow = UiKit.Shape(_content, "Shadow", MenuArt.Ink, 0f, 0f, 1f, 1f);
            var frame = UiKit.Shape(_content, "Frame", MenuArt.Ink, 0f, 0f, 1f, 1f);
            var paper = UiKit.Shape(_content, "Paper", MenuArt.Paper, 0f, 0f, 1f, 1f);
            var band = UiKit.Shape(_content, "Band", color, 0f, 0f, 1f, 1f);
            var line = UiKit.Words(_content, tagline, 30, MenuArt.Ink, 0f, 0f, 1f, 1f, _first ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);

            // As wide as its words and no wider, so that it stays off the hands of the fighter it is about.
            float width = Mathf.Max(LeastWidth, line.preferredWidth + 2f * Edge);
            var rows = new (Text label, Text value)[lines.Length][];
            for (int i = 0; i < lines.Length; i++)
            {
                var parts = Regex.Split(lines[i].Trim(), @"\s{3,}");
                rows[i] = new (Text, Text)[parts.Length];
                for (int p = 0; p < parts.Length; p++)
                {
                    var words = Regex.Match(parts[p], @"^(\S+)\s*(.*)$");
                    var label = UiKit.Words(_content, words.Groups[1].Value.ToUpperInvariant(), 24, MenuArt.Red, 0f, 0f, 1f, 1f);
                    var value = UiKit.Words(_content, words.Groups[2].Value, 29, MenuArt.Ink, 0f, 0f, 1f, 1f);
                    rows[i][p] = (label, value);
                    width = Mathf.Max(width, parts.Length * (Start(label, parts.Length) + value.preferredWidth + 2f * Edge));
                }
            }
            width = Mathf.Ceil(width);

            float paperHeight = LineHeight + lines.Length * RowHeight;
            UiKit.Put(shadow.rectTransform, 8f, CardTop + 8f, width, paperHeight + 2f * Border);
            UiKit.Put(frame.rectTransform, 0f, CardTop, width, paperHeight + 2f * Border);
            UiKit.Put(paper.rectTransform, Border, CardTop + Border, width - 2f * Border, paperHeight);
            UiKit.Put(band.rectTransform, Border, CardTop + Border, width - 2f * Border, LineHeight);
            UiKit.Put(line.rectTransform, Edge, CardTop + Border, width - 2f * Edge, LineHeight);
            var faint = new Color(MenuArt.Ink.r, MenuArt.Ink.g, MenuArt.Ink.b, 0.2f);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = CardTop + Border + LineHeight + i * RowHeight, share = width / rows[i].Length;
                if (i > 0) UiKit.Shape(_content, "Line", faint, Edge, y, width - 2f * Edge, 2f);
                for (int p = 0; p < rows[i].Length; p++)
                {
                    var (label, value) = rows[i][p];
                    float x = p * share + Edge, start = Start(label, rows[i].Length);
                    if (p > 0) UiKit.Shape(_content, "Divider", faint, p * share, y + 10f, 2f, RowHeight - 20f);
                    UiKit.Put(label.rectTransform, x, y, start, RowHeight);
                    UiKit.Put(value.rectTransform, x + start, y, share - start - 2f * Edge, RowHeight);
                }
            }
            return width;
        }

        /// <summary>From a label to its value: one column where a label has the line to itself.</summary>
        static float Start(Text label, int inLine) => inLine > 1 ? label.preferredWidth + 8f : LabelWidth;

        static RectTransform Layer(Transform parent, string name)
        {
            var layer = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(parent, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            return layer;
        }
    }
}
