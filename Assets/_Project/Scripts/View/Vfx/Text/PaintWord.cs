using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// A word, or a few short lines, in 3D graffiti letters on a brush mark. It slams in within a few drawings, holds and
    /// breaks up into paint. It is placed by where it should be in the picture and stands just behind the fighters, so
    /// it never covers a body. Made once and used again: changing the text refills the same mesh without allocating.
    /// </summary>
    public sealed class PaintWord : MonoBehaviour
    {
        const float Fps = 60f;
        /// <summary>Frames each drawing is held.</summary>
        const int Hold = 2;
        const int MaxLetters = 48, DropsPerLetter = 3, MaxLines = 4;
        /// <summary>Metres behind the fighters, and how flat the letters are pressed: they keep their shape seen from the front.</summary>
        public const float Behind = 0.36f;
        const float Flat = 0.09f, PlateFlat = 0.05f;
        const float LineGap = 0.3f, LetterGap = 0.012f, DigitSize = 1.45f;
        static readonly float[] Slam = { 1.9f, 0.9f, 1.07f, 1f };

        static readonly int Break = Shader.PropertyToID("_Break"), Boil = Shader.PropertyToID("_Boil"), Top = Shader.PropertyToID("_Top"), Bottom = Shader.PropertyToID("_Bottom"),
            Top2 = Shader.PropertyToID("_Top2"), Bottom2 = Shader.PropertyToID("_Bottom2"), Block = Shader.PropertyToID("_Block"), Ink = Shader.PropertyToID("_Ink"),
            ColorA = Shader.PropertyToID("_ColorA"), ColorB = Shader.PropertyToID("_ColorB"), ColorC = Shader.PropertyToID("_ColorC"),
            Head = Shader.PropertyToID("_Head"), Erode = Shader.PropertyToID("_Erode");

        struct Row { public int From, Count; public float Size, Width; }

        FightTextStyle _style;
        Mesh _mesh;
        MeshRenderer _letters, _plate;
        MeshFilter _plateFilter;
        MaterialPropertyBlock _lettersBlock, _plateBlock;
        readonly char[] _text = new char[MaxLetters];
        readonly Row[] _rows = new Row[MaxLines];
        int _length, _rowCount;
        readonly List<Vector3> _at = new List<Vector3>(16384), _normals = new List<Vector3>(16384);
        readonly List<Vector4> _uv0 = new List<Vector4>(16384), _uv1 = new List<Vector4>(16384);
        readonly List<int> _triangles = new List<int>(32768);

        // ------------------------------------------------------------------ where and how big; may be changed while it shows

        /// <summary>Place in the picture, 0 to 1 from the bottom left, of the point given by <see cref="Pivot"/>.</summary>
        public Vector2 Place { get; set; }
        /// <summary>The point of the word that is at its place: -1 its left edge, 0 the middle, 1 its right edge.</summary>
        public float Pivot { get; set; }
        /// <summary>Height of a capital of the main line, as a share of the picture's height.</summary>
        public float Height { get; set; }
        /// <summary>The word is made smaller if it would be wider than this share of the picture.</summary>
        public float MaxWidth { get; set; } = 1f;
        /// <summary>Degrees the line rises to the right.</summary>
        public float Tilt { get; set; }
        /// <summary>Frames until it breaks up by itself; 0 stays until it is stopped.</summary>
        public float Life { get; set; }
        /// <summary>How much of the slam-in to play: 1 all of it, 0 none.</summary>
        public float Impact { get; set; } = 1f;

        /// <summary>The point that stays where it is while the word slams in: 0 its middle, -1 its foot, so that it covers nothing below it.</summary>
        public float SlamFrom { get; set; }

        /// <summary>Size of the text itself, for capitals 1 high.</summary>
        public Vector2 Size { get; private set; }
        public string Text => new string(_text, 0, _length);
        public int LetterCount { get; private set; }
        /// <summary>On the screen, breaking up included.</summary>
        public bool Visible { get; private set; }
        /// <summary>On the screen and not breaking up.</summary>
        public bool Holding => Visible && _stopped < 0f;
        /// <summary>The part of the picture that the word covered when it was last placed.</summary>
        public Rect Covers { get; private set; }

        float _started, _stopped = -1f, _breakFrames;
        float? _clock;
        bool _withPlate, _plateDry;
        Rect _drawn; // the letters with their block and ink, which reach further to the right than to the left

        public static PaintWord Create(Transform parent, FightTextStyle style, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var word = go.AddComponent<PaintWord>();
            word.Init(style);
            return word;
        }

        void Init(FightTextStyle style)
        {
            _style = style;
            _mesh = new Mesh { name = "Word", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _letters = Part("Letters", style.letterMaterial, out var filter);
            filter.sharedMesh = _mesh;
            _plate = Part("Plate", style.plateMaterial, out _plateFilter);
            _lettersBlock = new MaterialPropertyBlock();
            _plateBlock = new MaterialPropertyBlock();
        }

        MeshRenderer Part(string name, Material material, out MeshFilter filter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            filter = go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        void OnDestroy()
        {
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }

        // ------------------------------------------------------------------ text

        /// <summary>Starts a new text; add its lines, then <see cref="Build"/>.</summary>
        public PaintWord Clear()
        {
            _length = _rowCount = 0;
            return this;
        }

        /// <summary>Adds a line, in capitals. <paramref name="size"/> is relative to the main line.</summary>
        public PaintWord Line(ReadOnlySpan<char> text, float size = 1f)
        {
            if (_rowCount == MaxLines) return this;
            var row = new Row { From = _length, Size = size };
            foreach (char c in text)
                if (_length < MaxLetters) _text[_length++] = char.ToUpperInvariant(c);
            row.Count = _length - row.From;
            _rows[_rowCount++] = row;
            return this;
        }

        /// <summary>A whole number as a line, or in front of a word on the same line.</summary>
        public PaintWord Number(int value, string after = "", float size = 1f)
        {
            Span<char> line = stackalloc char[MaxLetters];
            value.TryFormat(line, out int n);
            after.AsSpan().CopyTo(line.Slice(n));
            return Line(line.Slice(0, n + after.Length), size);
        }

        /// <summary>Makes the lines equally wide, within limits, so that they form a block.</summary>
        public PaintWord Justify(float smallest = 0.72f, float largest = 1.5f)
        {
            float widest = 0f;
            for (int i = 0; i < _rowCount; i++) widest = Mathf.Max(widest, Width(_rows[i], 1f));
            for (int i = 0; i < _rowCount; i++)
                _rows[i].Size = Mathf.Clamp(widest / Mathf.Max(0.1f, Width(_rows[i], 1f)) * smallest, smallest, largest);
            return this;
        }

        float Width(in Row row, float digits)
        {
            float w = 0f;
            for (int i = row.From; i < row.From + row.Count; i++)
                w += (_style.Advance(_text[i]) + LetterGap) * (char.IsDigit(_text[i]) ? digits : 1f);
            return w / FightTextStyle.Cap;
        }

        /// <summary>
        /// Puts the letters together. <paramref name="align"/>: -1 lines start on the left, 0 centred, 1 end on the right.
        /// With <paramref name="bigDigits"/> the numbers are larger and in the other colours.
        /// </summary>
        public PaintWord Build(LetterColors colors, float align = 0f, bool bigDigits = false, bool plate = true)
        {
            _at.Clear(); _normals.Clear(); _uv0.Clear(); _uv1.Clear(); _triangles.Clear();
            LetterCount = 0;
            float digits = bigDigits ? DigitSize : 1f, widest = 0f, tall = 0f;
            for (int i = 0; i < _rowCount; i++)
            {
                _rows[i].Width = Width(_rows[i], digits) * _rows[i].Size;
                widest = Mathf.Max(widest, _rows[i].Width);
                tall += _rows[i].Size + (i > 0 ? LineGap * Mathf.Min(_rows[i].Size, _rows[i - 1].Size) : 0f);
            }
            float y = tall * 0.5f;
            for (int i = 0; i < _rowCount; i++)
            {
                var row = _rows[i];
                if (i > 0) y -= LineGap * Mathf.Min(row.Size, _rows[i - 1].Size);
                y -= row.Size;
                float x = -row.Width * 0.5f + align * (widest - row.Width) * 0.5f, em = row.Size / FightTextStyle.Cap;
                for (int k = row.From; k < row.From + row.Count; k++)
                {
                    char c = _text[k];
                    bool big = bigDigits && char.IsDigit(c);
                    float size = em * (big ? digits : 1f), wide = (_style.Advance(c) + LetterGap) * size;
                    var glyph = _style.Get(c);
                    if (glyph != null) Add(glyph, k, new Vector2(x, y - (big ? row.Size * (digits - 1f) * 0.5f : 0f)), size, big);
                    x += wide;
                }
            }
            Size = new Vector2(widest, tall);
            Vector2 from = Size * -0.5f, to = Size * 0.5f;
            for (int i = 0; i < _at.Count; i++)
            {
                if (_uv1[i].x > 3.5f) continue; // drops, not to be seen while the word is whole
                from = Vector2.Min(from, _at[i]);
                to = Vector2.Max(to, _at[i]);
            }
            _drawn = Rect.MinMaxRect(from.x, from.y, to.x, to.y);
            _mesh.Clear();
            _mesh.SetVertices(_at);
            _mesh.SetNormals(_normals);
            _mesh.SetUVs(0, _uv0);
            _mesh.SetUVs(1, _uv1);
            _mesh.SetTriangles(_triangles, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(widest + 4f, tall + 4f, 2f)); // the break-up included

            _withPlate = plate;
            if (plate)
            {
                bool wide = widest > 2.6f * tall;
                _plateFilter.sharedMesh = wide ? _style.plateLong : _style.plateShort;
                _plate.transform.localScale = new Vector3((widest + 0.5f) / (wide ? 5.2f : 2.3f), tall * 0.88f + 0.12f, PlateFlat / Flat);
                _plate.transform.localPosition = new Vector3(0f, -0.04f, 0.4f);
            }
            SetColors(colors);
            return this;
        }

        public void SetColors(LetterColors c)
        {
            _lettersBlock.SetColor(Top, c.top); _lettersBlock.SetColor(Bottom, c.bottom);
            _lettersBlock.SetColor(Top2, c.top2); _lettersBlock.SetColor(Bottom2, c.bottom2);
            _lettersBlock.SetColor(Block, c.block); _lettersBlock.SetColor(Ink, c.ink);
            _plateBlock.SetColor(ColorA, c.ink); _plateBlock.SetColor(ColorB, c.plate); _plateBlock.SetColor(ColorC, c.plateAccent); _plateBlock.SetColor(Ink, c.ink);
        }

        static float Random(int seed)
        {
            uint x = (uint)seed * 0x9E3779B1u + 0x7F4A7C15u;
            x ^= x >> 15; x *= 0x2C1B3C6Du; x ^= x >> 12; x *= 0x297A2D39u; x ^= x >> 15;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }

        void Add(FightTextStyle.Glyph g, int index, Vector2 at, float size, bool marked)
        {
            LetterCount++;
            // written by hand: no two letters stand quite alike
            float random = Random(index * 7 + _text[index]);
            float turn = (random - 0.5f) * 5f * Mathf.Deg2Rad, up = (Random(index * 13 + 5) - 0.5f) * 0.07f * size;
            float s = Mathf.Sin(turn), c = Mathf.Cos(turn), mark = marked ? 1f : 0f;
            var middle = new Vector2((g.Left + g.Right) * 0.5f, FightTextStyle.Cap * 0.5f);
            Vector2 centre = at + middle * size + new Vector2(0f, up);
            int first = _at.Count;
            for (int i = 0; i < g.At.Length; i++)
            {
                Vector3 p = g.At[i], n = g.Normals[i];
                float x = (p.x - middle.x) * size, y = (p.y - middle.y) * size;
                _at.Add(new Vector3(centre.x + x * c - y * s, centre.y + x * s + y * c, p.z));
                _normals.Add(new Vector3(n.x * c - n.y * s, n.x * s + n.y * c, n.z));
                _uv0.Add(new Vector4(p.x, p.y, centre.x, centre.y));
                _uv1.Add(new Vector4(g.Part[i].x, g.Part[i].y, random, mark));
            }
            foreach (int t in g.Triangles) _triangles.Add(first + t);
            for (int d = 0; d < DropsPerLetter; d++) Drop(centre, size, index * 31 + d * 7, d == 0 ? 1f : 0f);
        }

        /// <summary>A blob of paint with an ink rim that is only seen when the word breaks up.</summary>
        void Drop(Vector2 centre, float size, int seed, float mark)
        {
            const int Corners = 7;
            float angle = Random(seed) * Mathf.PI * 2f, speed = Mathf.Lerp(0.5f, 1.1f, Random(seed + 1)) * size, radius = Mathf.Lerp(0.03f, 0.075f, Random(seed + 2)) * size;
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.8f + 0.25f), fly = way * speed, along = way.normalized;
            for (int layer = 0; layer < 2; layer++)
            {
                int first = _at.Count;
                float r = radius + (layer == 0 ? 0f : 0.022f * size), z = layer == 0 ? -0.06f : 0.02f;
                var uv0 = new Vector4(fly.x, fly.y, centre.x, centre.y);
                var uv1 = new Vector4(4 + layer, 0f, Random(seed + 3), mark);
                for (int i = 0; i < Corners; i++)
                {
                    // drawn out against its way, like a drop
                    float a = -i * Mathf.PI * 2f / Corners, x = Mathf.Cos(a) * r, y = Mathf.Sin(a) * r;
                    if (x < 0f) x *= 1.9f;
                    _at.Add(new Vector3(centre.x + along.x * x - along.y * y, centre.y + along.y * x + along.x * y, z));
                    _normals.Add(Vector3.back);
                    _uv0.Add(uv0);
                    _uv1.Add(uv1);
                }
                for (int i = 2; i < Corners; i++) { _triangles.Add(first); _triangles.Add(first + i - 1); _triangles.Add(first + i); }
            }
        }

        // ------------------------------------------------------------------ show

        float Now => _clock ?? FightClock.Now;

        /// <summary>Pictures for review and tests: a fixed time instead of the game's.</summary>
        public void SetClock(float? seconds) => _clock = seconds;

        public void Show()
        {
            _plateDry = Holding; // shown again: the letters jump, the brush mark stays
            Visible = true;
            _started = Now;
            _stopped = -1f;
        }

        /// <summary>Breaks up from now on.</summary>
        public void Stop(float frames = 10f)
        {
            if (!Holding) return;
            _stopped = Now;
            _breakFrames = Mathf.Max(1f, frames);
        }

        /// <summary>Off the screen at once.</summary>
        public void Cut()
        {
            Visible = false;
            _stopped = -1f;
            _letters.enabled = _plate.enabled = false;
        }

        static float Step(float frames) => Mathf.Floor(frames / Hold + 0.01f) * Hold;

        /// <summary>Works out which part of the picture the word covers, also before it is shown, and returns the height of its capitals.</summary>
        public float Settle(float aspect)
        {
            float height = Height, wide = Size.x * height / aspect;
            if (wide > MaxWidth) { height *= MaxWidth / wide; wide = MaxWidth; }
            float high = Size.y * height;
            Covers = new Rect(Place.x - Pivot * wide * 0.5f - wide * 0.5f, Place.y - high * 0.5f, wide, high);
            return height;
        }

        /// <summary>The middle nearest to this one at which a word that reaches this far to its left and right is whole in the picture.</summary>
        public static float Inside(float middle, float left, float right)
        {
            const float Edge = 0.01f;
            float least = left + Edge, most = 1f - right - Edge;
            return least > most ? (least + most) * 0.5f : Mathf.Clamp(middle, least, most);
        }

        /// <summary>Puts the word in the picture for this frame. Call after the camera has moved.</summary>
        public void Draw(Camera cam, float depth)
        {
            if (!Visible) return;
            float age = (Now - _started) * Fps;
            if (Life > 0f && age >= Life) Stop();
            float gone = _stopped < 0f ? 0f : Mathf.Clamp01((Step((Now - _stopped) * Fps) + Hold) / _breakFrames);
            if (gone >= 1f) { Cut(); return; }

            float tall = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = cam.aspect;
            float height = Settle(aspect);
            var middle = Covers.center;

            int drawing = Mathf.Min((int)(Step(age) / Hold), Slam.Length - 1);
            float slam = Mathf.Lerp(1f, Slam[drawing], Impact), size = height * tall * slam;
            middle.y -= SlamFrom * (slam - 1f) * (Covers.height * 0.44f + height * 0.06f); // half the brush mark, which reaches as low as the letters
            // the slam-in never takes it over the left or right edge
            float wide = height * slam / aspect, cos = Mathf.Cos(Tilt * Mathf.Deg2Rad), sin = Mathf.Sin(Tilt * Mathf.Deg2Rad);
            middle.x = Inside(middle.x, wide * (Mathf.Max(sin * _drawn.yMin, sin * _drawn.yMax) - cos * _drawn.xMin), wide * (cos * _drawn.xMax - Mathf.Min(sin * _drawn.yMin, sin * _drawn.yMax)));
            var view = cam.transform;
            transform.SetPositionAndRotation(
                view.position + view.forward * depth + view.right * ((middle.x - 0.5f) * tall * aspect) + view.up * ((middle.y - 0.5f) * tall),
                view.rotation * Quaternion.Euler(0f, 0f, Tilt));
            transform.localScale = new Vector3(size, size, Flat);

            float boil = Mathf.Floor(age / 8f) % 4f;
            _lettersBlock.SetFloat(Break, gone);
            _lettersBlock.SetFloat(Boil, boil * 0.13f);
            _letters.SetPropertyBlock(_lettersBlock);
            _letters.enabled = true;
            _plate.enabled = _withPlate;
            if (!_withPlate) return;
            _plateBlock.SetFloat(Head, _plateDry ? 1f : Mathf.Clamp01((Step(age) + Hold) / 6f));
            _plateBlock.SetFloat(Erode, gone);
            _plateBlock.SetFloat(Boil, boil);
            _plate.SetPropertyBlock(_plateBlock);
        }
    }
}
