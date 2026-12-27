using System;
using ConceptHaus.Fighting.View.Sound;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// Fighter select as a slot machine: pulling the lever spins one reel per player, and each reel stops on the fighter
    /// that player gets. The lever is pulled once; after that Flip swaps the two.
    /// </summary>
    public sealed class FighterSelectScreen : MonoBehaviour
    {
        const float ReelWidth = 322f, ReelHeight = 330f;
        const float MachineX = 550f, MachineY = 150f;
        const float SlowReel = 0.75f;

        Func<int, string> _nameOf, _taglineOf;
        Func<int, string[]> _movesOf;
        Action<int, int> _done;
        Action _back;
        int _count;
        RectTransform _sheet, _lever, _figures, _cards;
        Image _paintLeft, _paintRight;
        Button _pull, _fight, _flip;
        readonly SlotReel[] _reels = new SlotReel[2];
        readonly Image[][] _tiles = new Image[2][];
        readonly bool[] _shown = new bool[2];
        float _pulled = 1f;

        public bool Spinning => _reels[0].Spinning || _reels[1].Spinning;

        /// <param name="movesOf">A fighter's special moves, each as "name|command".</param>
        /// <param name="drawn">The fighters drawn before, or null for a machine that has not been played.</param>
        public static FighterSelectScreen Build(Transform screen, int count, Func<int, string> nameOf, Func<int, string> taglineOf, Func<int, string[]> movesOf,
            string p2, (int first, int second)? drawn, Action<int, int> done, Action back)
        {
            var s = screen.gameObject.AddComponent<FighterSelectScreen>();
            s._count = Mathf.Max(1, count);
            s._nameOf = nameOf;
            s._taglineOf = taglineOf;
            s._movesOf = movesOf;
            s._done = done;
            s._back = back;
            s.Draw(screen, p2);
            if (drawn.HasValue)
            {
                s._reels[0].Put(drawn.Value.first);
                s._reels[1].Put(drawn.Value.second);
                s.Ready();
            }
            else s.Offer(false);
            return s;
        }

        void Draw(Transform screen, string p2)
        {
            UiKit.Backdrop(screen, "Street_Faint");
            _sheet = UiKit.Sheet(screen);
            _paintLeft = UiKit.Shape(_sheet, "Paint Left", Color.clear, -240f, -60f, 1000f, 1000f, 0f, MenuArt.Get("Blot"));
            _paintRight = UiKit.Shape(_sheet, "Paint Right", Color.clear, 1160f, -60f, 1000f, 1000f, 0f, MenuArt.Get("Blot"));
            _paintLeft.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -20f);
            _paintRight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -50f);
            _figures = Layer("Figures");

            _lever = UiKit.Picture(_sheet, MenuArt.Get("Slot_Lever"), MachineX + 782f, MachineY + 60f, 330f).rectTransform;
            _lever.pivot = new Vector2(0.5f, 0.06f);
            _lever.anchoredPosition += new Vector2(0f, -330f * 0.44f);
            for (int r = 0; r < 2; r++)
            {
                _reels[r] = new SlotReel(_count);
                // the second reel must not run in step with the first while they idle
                if (r == 1) _reels[r].Step(0.4f);
                var window = new GameObject("Reel " + (r + 1), typeof(RectTransform)).GetComponent<RectTransform>();
                window.SetParent(_sheet, false);
                UiKit.Put(window, MachineX + 68f + r * 362f, MachineY + 140f, ReelWidth, ReelHeight);
                window.gameObject.AddComponent<RectMask2D>();
                _tiles[r] = new Image[3];
                for (int i = 0; i < 3; i++) _tiles[r][i] = UiKit.Shape(window, "Fighter", Color.white, 0f, 0f, ReelWidth, ReelHeight);
                UiKit.Shape(window, "Shade", Color.white, 0f, 0f, ReelWidth, ReelHeight, 0f, MenuArt.Get("Slot_Shade"));
            }
            UiKit.Picture(_sheet, MenuArt.Get("Slot_Body"), MachineX, MachineY, 620f);
            string[] who = { "PLAYER 1", p2 };
            for (int r = 0; r < 2; r++)
                UiKit.Words(_sheet, who[r], 38, MenuArt.Paper, MachineX + 68f + r * 362f, MachineY + 536f, ReelWidth, 48f, TextAnchor.MiddleCenter);

            UiKit.Shape(_sheet, "Title Stroke", MenuArt.Ink, 470f, 6f, 980f, 150f, 0f, MenuArt.Get("Brush"));
            UiKit.Words(_sheet, "CHOOSE YOUR FIGHTER", 66, MenuArt.Paper, 470f, 36f, 980f, 90f, TextAnchor.MiddleCenter);
            _cards = Layer("Cards");

            _pull = Choice("PULL THE LEVER", 720f, 480f, Pull);
            _fight = Choice("FIGHT", 680f, 260f, () => _done(_reels[0].Landed, _reels[1].Landed));
            _flip = Choice("FLIP", 980f, 260f, Flip);
            UiKit.Footer(_sheet, "ENTER|A|SELECT", "A D|+|CHOOSE", "ESC|B|BACK");
        }

        RectTransform Layer(string name)
        {
            var layer = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(_sheet, false);
            UiKit.Put(layer, 0f, 0f, 1920f, 1080f);
            return layer;
        }

        Button Choice(string text, float x, float width, Action chosen)
        {
            var b = UiKit.Button(_sheet, text, chosen, width, 84f);
            UiKit.Put((RectTransform)b.transform, x, 846f, width, 84f);
            return b;
        }

        // ------------------------------------------------------------------ playing

        /// <summary>Spins both reels; the first stops well before the second.</summary>
        public void Pull()
        {
            if (Spinning) return;
            var (first, second) = SlotReel.Draw(_count, below => UnityEngine.Random.Range(0, below));
            _pulled = 0f;
            MenuSound.Play("Lever", 1f, 0.3f);
            Roll(first, second, 8, 1.3f, 9, 1.3f + SlowReel);
            _roll = GameSound.Play(SoundArea.Menu, "Reel_Roll");
        }

        /// <summary>Swaps the two fighters.</summary>
        public void Flip()
        {
            if (Spinning) return;
            MenuSound.Play("Flip");
            Roll(_reels[1].Landed, _reels[0].Landed, 0, 0.35f, 0, 0.35f);
        }

        void Roll(int first, int second, int turns, float seconds, int turns2, float seconds2)
        {
            Clear(_figures);
            Clear(_cards);
            _shown[0] = _shown[1] = false;
            _paintLeft.color = _paintRight.color = Color.clear;
            _reels[0].Spin(first, turns, seconds);
            _reels[1].Spin(second, turns2, seconds2);
            Offer(false);
        }

        readonly int[] _ticked = new int[2];

        /// <summary>A click for every picture that passes the window, and the drum under both while they run fast.</summary>
        void Clicks(int r)
        {
            int picture = Mathf.FloorToInt(_reels[r].Position + 0.5f);
            if (picture == _ticked[r]) return;
            _ticked[r] = picture;
            MenuSound.Play("Reel_Tick", _reels[r].Spinning ? 1f : 0.25f, r == 0 ? -0.35f : 0.35f, r == 0 ? 1f : 1.12f);
        }

        SoundHandle _roll;

        void OnDestroy() => _roll.Stop();

        void Update()
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool rolling = Spinning;
            for (int r = 0; r < 2; r++)
            {
                bool was = _reels[r].Spinning;
                _reels[r].Step(step);
                Clicks(r);
                if (!was || _reels[r].Spinning) continue;
                MenuSound.Play("Reel_Stop", 1f, r == 0 ? -0.35f : 0.35f);
                MenuSound.Play("Name_" + _nameOf(_reels[r].Landed), 1f, r == 0 ? -0.35f : 0.35f);
                Present(r);
            }
            if (rolling && !Spinning)
            {
                _roll.Stop(0.05f);
                MenuSound.Play("Drawn");
                Offer(true);
            }
            _pulled = Mathf.MoveTowards(_pulled, 1f, step / 0.7f);
            // down fast, back up slowly: seen from the front the arm only gets shorter
            float down = _pulled < 0.3f ? _pulled / 0.3f : 1f - Mathf.InverseLerp(0.3f, 1f, _pulled);
            _lever.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.22f, down), 1f);
            for (int r = 0; r < 2; r++) Turn(r);
        }

        void Turn(int r)
        {
            float at = _reels[r].Position;
            int first = Mathf.FloorToInt(at);
            for (int i = 0; i < 3; i++)
            {
                int picture = first + i - 1;
                var tile = _tiles[r][i];
                tile.sprite = MenuArt.Of("Tile", _nameOf(_reels[r].At(picture)));
                tile.rectTransform.anchoredPosition = new Vector2(ReelWidth * 0.5f, -ReelHeight * 0.5f + (picture - at) * ReelHeight);
            }
        }

        /// <summary>Everything as it is after a spin, at once.</summary>
        void Ready()
        {
            Present(0);
            Present(1);
            Offer(true);
        }

        /// <summary>The buttons before the first pull, or the ones after it.</summary>
        void Offer(bool drawn)
        {
            _pull.gameObject.SetActive(!drawn && !Spinning);
            _fight.gameObject.SetActive(drawn);
            _flip.gameObject.SetActive(drawn && _count > 1);
            if (drawn) UiKit.Select(_fight);
            else if (!Spinning) UiKit.Select(_pull);
        }

        /// <summary>The fighter steps up on their player's side, with their name and moves.</summary>
        void Present(int r)
        {
            if (_shown[r]) return;
            _shown[r] = true;
            bool left = r == 0;
            string who = _nameOf(_reels[r].Landed);
            float side = left ? -1f : 1f;
            var paint = left ? _paintLeft : _paintRight;
            paint.color = MenuArt.ColorOf(who);
            Entrance.Stamp(paint);

            bool flipped = MenuArt.LooksLeft(who) == left;
            Stand("Splash", who, left, left ? -60f : -110f, 110f, 780f, flipped, new Vector2(side * 500f, 0f));
            Stand("Ready", who, left, -165f, 130f, 1040f, flipped, new Vector2(side * 900f, 0f));

            var name = UiKit.Picture(_cards, MenuArt.Of("Name", who), 0f, 0f, 200f).rectTransform;
            float half = name.sizeDelta.x * 0.5f;
            name.anchoredPosition = new Vector2(left ? 64f + half : 1856f - half, -648f);
            name.localRotation = Quaternion.Euler(0f, 0f, left ? 3f : -3f);
            Entrance.Stamp(name, 0.1f);

            float x = left ? 56f : 1394f;
            UiKit.Shape(_cards, "Card Shadow", MenuArt.Ink, x + 9f, 751f, 470f, 206f);
            UiKit.Shape(_cards, "Card Edge", MenuArt.Ink, x, 742f, 470f, 206f);
            var card = UiKit.Shape(_cards, "Card", MenuArt.Paper, x + 5f, 747f, 460f, 196f).transform;
            UiKit.Words(card, _taglineOf(_reels[r].Landed), 32, MenuArt.Ink, 20f, 8f, 420f, 48f);
            var moves = _movesOf(_reels[r].Landed);
            for (int i = 0; i < Mathf.Min(moves.Length, 3); i++)
            {
                float y = 60f + i * 43f;
                var part = moves[i].Split('|');
                UiKit.Shape(card, "Line", new Color(MenuArt.Ink.r, MenuArt.Ink.g, MenuArt.Ink.b, 0.2f), 20f, y, 420f, 2f);
                UiKit.Words(card, part[0], 30, MenuArt.Ink, 20f, y, 300f, 43f);
                UiKit.Words(card, part[1], 30, MenuArt.Red, 320f, y, 120f, 43f, TextAnchor.MiddleRight);
            }
        }

        /// <summary>A figure whose outer edge is this far from its side of the sheet.</summary>
        void Stand(string kind, string who, bool left, float outer, float y, float height, bool flipped, Vector2 from)
        {
            var figure = UiKit.Picture(_figures, MenuArt.Of(kind, who), 0f, y, height, flipped);
            var rt = figure.rectTransform;
            float half = rt.sizeDelta.x * 0.5f;
            rt.anchoredPosition = new Vector2(left ? outer + half : 1920f - outer - half, rt.anchoredPosition.y);
            Entrance.Slide(rt, from, 0f, 0.4f);
        }

        /// <summary>Back to the menu, unless the reels are still running.</summary>
        public void Back()
        {
            if (!Spinning) _back();
        }

        static void Clear(Transform layer)
        {
            foreach (Transform child in layer) Destroy(child.gameObject);
        }
    }
}
