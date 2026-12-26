using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// One solid paint mesh of a graffiti effect (ConceptHaus/VFX/Paint shader), drawn like hand animation: the
    /// effect's time is cut into 60 fps frames and each drawing is held for <see cref="hold"/> of them. A part can
    /// paint its strokes on and wipe them off along their length, be eaten away along the bristles, and swap
    /// between several meshes (a splash at successive moments). All times are in frames.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VfxPaintPart : VfxAnimated
    {
        const float Fps = 60f, Creep = 0.09f;

        [Tooltip("Frames each drawing is held.")] public int hold = 2;
        [Tooltip("Hidden before this frame.")] public float from;
        [Tooltip("Hidden from this frame on.")] public float to = 60f;
        [Tooltip("Paint-on: 0 nothing, 1 the whole stroke.")] public AnimationCurve head = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("Wipe-off from the start of the stroke: 0 none, 1 all of it.")] public AnimationCurve tail = AnimationCurve.Constant(0f, 1f, 0f);
        [Tooltip("Paint eaten away: 0 none, 1 all of it.")] public AnimationCurve erode = AnimationCurve.Constant(0f, 1f, 0f);
        [Tooltip("Size over time, times the authored scale.")] public AnimationCurve size = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("How far the pieces of the mesh are spread over the paint-on time (0 together).")] public float stagger = 0.5f;
        [Tooltip("Frames it takes to break up when the effect is stopped early.")] public float breakUp = 9f;
        [Tooltip("Turns with the strike (VfxEffect.Aim) around the pivot.")] public bool aimed;
        [Tooltip("Frames between changes of the ragged edge (0 = never).")] public int boil = 4;
        [Tooltip("1 paints the part in the ink colour.")] public float ink;
        [Tooltip("Share of the flying drops that are shown.")] [Range(0f, 1f)] public float density = 1f;
        [Tooltip("Centre of the oval kept free of paint, in metres from the effect (x towards the opponent).")] public Vector2 clearAt;
        [Tooltip("Half width and half height of the oval kept free of paint, so a fighter's outline stays readable. 0 = off.")] public Vector2 clearSize;
        [Tooltip("Meshes shown one after the other, from the frames below. Empty keeps the filter's mesh.")] public Mesh[] drawings;
        public float[] drawingFrames;
        [Tooltip("Goes round and round through the drawings, each held for hold frames, on the running clock (flames burn on through hitstop).")] public bool loopDrawings;
        [Tooltip("The drawing a loop starts with, so that several of them side by side are out of step.")] public int firstDrawing;

        /// <summary>What a part does when the picture ends too close to it. Worked out once, when the effect starts.</summary>
        public enum FitTo
        {
            /// <summary>Stays as authored.</summary>
            None,
            /// <summary>Swings up around <see cref="pivot"/>, then gets shorter, until enough of it is in the picture.</summary>
            Swing,
            /// <summary>Paint on the floor: moves back and gets smaller until it lies between the stage walls.</summary>
            Floor,
            /// <summary>Is squeezed towards its origin along the lane.</summary>
            Squeeze,
            /// <summary>Is centred on the picture and covers all of it.</summary>
            Backdrop,
            /// <summary>Grows around <see cref="pivot"/> until it reaches the far corners of the picture.</summary>
            Rays,
        }

        [Tooltip("What the part does near the edge of the picture.")] public FitTo fit;
        [Tooltip("The point the part is attached at, in metres from the effect.")] public Vector2 pivot;
        [Tooltip("Keeps the part on the pivot in the picture wherever the camera is, however deep it stands behind the fighter.")] public bool pinned;
        [Tooltip("Furthest swing in degrees; positive lifts a part that points towards the opponent.")] public float maxSwing;
        [Tooltip("Smallest size it may shrink to.")] [Range(0.2f, 1f)] public float minSize = 1f;
        [Tooltip("Share of the part that must be in the picture.")] [Range(0f, 1f)] public float wanted = 0.8f;
        [Tooltip("Points spread evenly over the part's area, in its own space. Filled in by the builder.")] public Vector3[] samples;
        [Tooltip("The mesh's own bounds, or the area a flying part covers. Filled in by the builder.")] public Bounds extent;

        [SerializeField, HideInInspector] Vector3 baseScale = Vector3.one;
        Vector3 _homeAt, _homeScale;
        Quaternion _homeTurn;
        float _aim;
        bool _homeKnown;

        MeshFilter _filter;
        MeshRenderer _renderer;
        VfxEffect _effect;
        MaterialPropertyBlock _block;
        PaintColors? _colors;

        static readonly int Head = Shader.PropertyToID("_Head"), Tail = Shader.PropertyToID("_Tail"), Erode = Shader.PropertyToID("_Erode"),
            Boil = Shader.PropertyToID("_Boil"), Age = Shader.PropertyToID("_Age"), Steps = Shader.PropertyToID("_Steps"), Stagger = Shader.PropertyToID("_Stagger"), InkOnly = Shader.PropertyToID("_InkOnly"),
            Density = Shader.PropertyToID("_Density"), Clear = Shader.PropertyToID("_Clear"), PinId = Shader.PropertyToID("_Pin"), PathId = Shader.PropertyToID("_Path"), PathHow = Shader.PropertyToID("_PathHow"),
            ColorA = Shader.PropertyToID("_ColorA"), ColorB = Shader.PropertyToID("_ColorB"), ColorC = Shader.PropertyToID("_ColorC"), Ink = Shader.PropertyToID("_Ink");

        /// <summary>Records the authored scale, which <see cref="size"/> multiplies.</summary>
        public void CaptureBase() => baseScale = transform.localScale;

        Vector3 PivotPoint => transform.parent.TransformPoint(pivot);

        /// <summary>The world point a pinned part hangs on.</summary>
        public Vector3? Pin => pinned ? PivotPoint : (Vector3?)null;

        /// <summary>Where the shader draws a point of this part, seen from <paramref name="eye"/>.</summary>
        public Vector3 AsDrawn(Vector3 world, Vector3 eye) => pinned ? world + (Vector3)FightCamera.Lean(PivotPoint, eye, world.z) : world;

        /// <summary>The same in a shot from another side, whose camera looks along <paramref name="fore"/>: the paint faces it. As Hang in VfxPath.hlsl.</summary>
        public Vector3 AsDrawn(Vector3 world, Vector3 eye, Vector3 fore)
        {
            if (!pinned) return world;
            Vector3 pin = PivotPoint, d = world - pin, sight = pin - eye, right = Vector3.Cross(Vector3.up, fore).normalized;
            float deep = d.z * (d.z > 0f ? 1f + 0.6f * Mathf.Abs(fore.x) : 1f);
            return pin + right * d.x + Vector3.Cross(fore, right) * d.y + sight * (deep / Mathf.Max(0.5f, Vector3.Dot(sight, fore)));
        }

        /// <summary>Degrees the strike goes up (or down) by; takes effect at the next <see cref="ResetFit"/>.</summary>
        public void Aim(float degrees) => _aim = aimed ? degrees : 0f;

        /// <summary>Puts the part back as authored, turned with the strike.</summary>
        public void ResetFit()
        {
            if (!_homeKnown)
            {
                _homeKnown = true;
                _homeAt = transform.localPosition;
                _homeTurn = transform.localRotation;
                _homeScale = baseScale;
            }
            baseScale = _homeScale;
            Pose(0f, 1f);
        }

        /// <summary>
        /// Turns, shortens or stretches the part to suit what the camera shows. Called once as the effect starts, with
        /// the effect already in place; the part then keeps that pose to its end.
        /// </summary>
        public void Fit(FightCamera view)
        {
            ResetFit();
            if (fit == FitTo.None || view == null) return;
            var root = transform.parent;
            switch (fit)
            {
                case FitTo.Swing:
                {
                    Rect shown = view.ViewAt(transform.position.z, false, Pin);
                    float best = -1f, bestTurn = 0f, bestSize = 1f;
                    for (int s = 0; s <= 6 && best < wanted; s++)
                        for (int a = 0; a <= 8 && best < wanted; a++)
                        {
                            // the full swing is tried before the part is made any smaller
                            float turn = maxSwing * a / 8f, size = Mathf.Lerp(1f, minSize, s / 6f);
                            Pose(turn, size);
                            float seen = Seen(shown);
                            if (seen > best + 0.02f) { best = seen; bestTurn = turn; bestSize = size; }
                        }
                    Pose(bestTurn, bestSize);
                    break;
                }
                case FitTo.Floor:
                {
                    // on the floor, whatever height the effect was started at
                    transform.position = new Vector3(transform.position.x, _homeAt.y, transform.position.z);
                    Vector2 walls = view.Walls;
                    Rect shown = view.ViewAt(transform.position.z);
                    float min = Mathf.Max(walls.x, shown.xMin), max = Mathf.Min(walls.y, shown.xMax);
                    Span(out float left, out float right);
                    float over = Mathf.Max(min - left, right - max, 0f);
                    if (over <= 0f) return;
                    baseScale = _homeScale * Mathf.Max(minSize, 1f - over / (right - left));
                    transform.localScale = baseScale;
                    Span(out left, out right);
                    float move = right > max ? max - right : left < min ? min - left : 0f;
                    transform.position += Vector3.right * move;
                    break;
                }
                case FitTo.Squeeze:
                {
                    Rect shown = view.ViewAt(transform.position.z, false, Pin);
                    Span(out float left, out float right);
                    float at = transform.position.x;
                    float room = Mathf.Min(right > shown.xMax ? (shown.xMax - at) / (right - at) : 1f, left < shown.xMin ? (at - shown.xMin) / (at - left) : 1f);
                    baseScale = new Vector3(_homeScale.x * Mathf.Clamp(room, minSize, 1f), _homeScale.y, _homeScale.z);
                    transform.localScale = baseScale;
                    break;
                }
                case FitTo.Backdrop:
                {
                    // sized for the depth of its far side, where the picture is widest
                    Rect shown = view.ViewAt(transform.position.z + extent.max.z * _homeScale.z, true);
                    baseScale = new Vector3(_homeScale.x * Mathf.Max(1f, shown.width / (extent.size.x * _homeScale.x) * 1.4f),
                        _homeScale.y * Mathf.Max(1f, shown.height / (extent.size.y * _homeScale.y) * 1.2f), _homeScale.z);
                    transform.localScale = baseScale;
                    Vector3 middle = transform.TransformPoint(extent.center);
                    transform.position += new Vector3(shown.center.x - middle.x, shown.center.y - middle.y, 0f);
                    break;
                }
                case FitTo.Rays:
                {
                    Rect shown = view.ViewAt(transform.position.z + extent.max.z * _homeScale.z, true, Pin);
                    Vector2 from = root.TransformPoint(pivot);
                    float far = Mathf.Max(from.x - shown.xMin, shown.xMax - from.x), reach = extent.extents.x * _homeScale.x;
                    float grow = Mathf.Max(1f, new Vector2(far, shown.yMax - from.y).magnitude / reach);
                    baseScale = new Vector3(_homeScale.x * grow, _homeScale.y * grow, _homeScale.z);
                    Vector3 off = _homeAt - (Vector3)pivot;
                    transform.localPosition = (Vector3)pivot + new Vector3(off.x * grow, off.y * grow, off.z);
                    transform.localScale = baseScale;
                    break;
                }
            }
        }

        void Pose(float degrees, float shrink)
        {
            var turn = Quaternion.Euler(0f, 0f, degrees + _aim);
            var hinge = new Vector3(pivot.x, pivot.y, _homeAt.z);
            transform.localPosition = hinge + turn * (_homeAt - hinge) * shrink;
            transform.localRotation = turn * _homeTurn;
            baseScale = new Vector3(_homeScale.x * shrink, _homeScale.y * shrink, _homeScale.z);
            transform.localScale = baseScale;
        }

        float Seen(in Rect shown)
        {
            if (samples == null || samples.Length == 0) return 1f;
            int inside = 0;
            foreach (var p in samples)
            {
                Vector3 w = transform.TransformPoint(p);
                if (shown.Contains(w) && w.y > 0f) inside++;
            }
            return inside / (float)samples.Length;
        }

        void Span(out float left, out float right)
        {
            left = float.MaxValue;
            right = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = extent.center + Vector3.Scale(extent.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                float x = transform.TransformPoint(corner).x;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
            }
        }

        public void SetColors(in PaintColors colors) => _colors = colors;

        Vector4[] _along;
        Vector4 _alongHow;
        float _drawnOn = 1f, _gap;

        /// <summary>
        /// Bends the mesh along a way through the world (<see cref="VfxTrail"/>). how: metres between its points, breadth,
        /// facing, upright. drawnOn: share of the mesh there is a way for; gap: share left out at its head.
        /// </summary>
        public void Along(Vector4[] way, Vector4 how, float drawnOn, float gap)
        {
            _along = way;
            _alongHow = how;
            _drawnOn = drawnOn;
            _gap = gap;
        }

        /// <summary>Puts one of the drawings on screen for this picture (<see cref="VfxEffect.WarmDrawing"/>).</summary>
        public void WarmDrawing(int index)
        {
            if (_renderer == null) return;
            if (drawings != null && drawings.Length > 0) _filter.sharedMesh = drawings[index % drawings.Length];
            _renderer.enabled = true;
        }

        public override void Evaluate(float time, float stopTime)
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<MeshRenderer>();
                _filter = GetComponent<MeshFilter>();
                _effect = GetComponentInParent<VfxEffect>(true);
                if (pinned)
                {
                    // the shader moves it, so it must not be culled by where the mesh was
                    var room = _filter.sharedMesh.bounds;
                    if (drawings != null) foreach (var d in drawings) room.Encapsulate(d.bounds);
                    room.Expand(2f / Mathf.Max(0.2f, Mathf.Min(baseScale.x, baseScale.y)));
                    _renderer.localBounds = room;
                }
            }
            _block ??= new MaterialPropertyBlock();

            float raw = time * Fps + 0.01f, speed = FightClock.Speed;
            int held = PaintPace.Hold(hold, speed), torn = PaintPace.Hold(2, speed);
            float frame = Mathf.Floor(raw / held) * held;
            // told to stop early: whatever is on screen breaks up at once
            float stopped = time > stopTime ? Mathf.Floor((time - stopTime) * Fps / torn) * torn / breakUp : 0f;
            float gone = Mathf.Clamp01(Mathf.Max(erode.Evaluate(frame), stopped));
            bool visible = raw >= from && raw < to && gone < 0.995f && (_along == null || _drawnOn > 0f);
            _renderer.enabled = visible;
            if (!visible) return;

            float creep = 1f;
            if (loopDrawings && drawings.Length > 0)
            {
                float burning = (_effect != null ? _effect.Alive : time) * Fps + 0.01f;
                var next = drawings[(Mathf.FloorToInt(burning / Mathf.Max(1, hold)) + firstDrawing) % drawings.Length];
                if (_filter.sharedMesh != next) _filter.sharedMesh = next;
            }
            else if (drawings != null && drawings.Length > 0)
            {
                int k = 0;
                while (k + 1 < drawings.Length && raw >= drawingFrames[k + 1]) k++;
                if (_filter.sharedMesh != drawings[k]) _filter.sharedMesh = drawings[k];
                // in slow motion one moment stands for many pictures: it goes on opening until the next takes over
                float next = k + 1 < drawings.Length ? drawingFrames[k + 1] : to;
                creep = 1f + Creep * (1f - speed) * Mathf.Clamp01((raw - drawingFrames[k]) / Mathf.Max(1f, next - drawingFrames[k]));
            }
            transform.localScale = baseScale * (size.Evaluate(frame) * creep);

            // the edge keeps boiling on the running clock while the move is frozen by hitstop
            float running = (_effect != null ? _effect.Alive : time) * Fps;
            _block.SetFloat(Boil, boil > 0 ? Mathf.Floor(running / boil) % 7f : 0f);
            _block.SetFloat(Head, Mathf.Min(head.Evaluate(frame), _drawnOn));
            _block.SetFloat(Tail, Mathf.Max(tail.Evaluate(frame), _gap));
            if (_along != null)
            {
                _block.SetVectorArray(PathId, _along);
                _block.SetVector(PathHow, _alongHow);
                var room = new Bounds(_along[0], Vector3.one);
                for (int i = 1; i < _along.Length; i++) room.Encapsulate(_along[i]);
                room.Expand(2f);
                _renderer.bounds = room;
            }
            _block.SetFloat(Erode, gone);
            _block.SetFloat(Age, Mathf.Max(0f, frame - from + 1f) / Fps);
            _block.SetFloat(Steps, 20f * PaintPace.Finer(speed));
            _block.SetFloat(Stagger, stagger);
            _block.SetFloat(InkOnly, ink);
            _block.SetFloat(Density, density);
            Vector4 pin = PivotPoint;
            pin.w = pinned ? 1f : 0f;
            _block.SetVector(PinId, pin);
            if (clearSize.x > 0f && _effect != null)
            {
                Vector3 centre = _effect.transform.TransformPoint(clearAt);
                _block.SetVector(Clear, new Vector4(centre.x, centre.y, clearSize.x, clearSize.y));
            }
            if (_colors is PaintColors c)
            {
                _block.SetColor(ColorA, c.main);
                _block.SetColor(ColorB, c.second);
                _block.SetColor(ColorC, c.accent);
                _block.SetColor(Ink, c.ink);
            }
            _renderer.SetPropertyBlock(_block);
        }
    }
}
