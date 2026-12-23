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
        const float Fps = 60f;
        const float StopFrames = 9f;

        [Tooltip("Frames each drawing is held.")] public int hold = 2;
        [Tooltip("Hidden before this frame.")] public float from;
        [Tooltip("Hidden from this frame on.")] public float to = 60f;
        [Tooltip("Paint-on: 0 nothing, 1 the whole stroke.")] public AnimationCurve head = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("Wipe-off from the start of the stroke: 0 none, 1 all of it.")] public AnimationCurve tail = AnimationCurve.Constant(0f, 1f, 0f);
        [Tooltip("Paint eaten away: 0 none, 1 all of it.")] public AnimationCurve erode = AnimationCurve.Constant(0f, 1f, 0f);
        [Tooltip("Size over time, times the authored scale.")] public AnimationCurve size = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("How far the pieces of the mesh are spread over the paint-on time (0 together).")] public float stagger = 0.5f;
        [Tooltip("Frames between changes of the ragged edge (0 = never).")] public int boil = 4;
        [Tooltip("1 paints the part in the ink colour.")] public float ink;
        [Tooltip("Share of the flying drops that are shown.")] [Range(0f, 1f)] public float density = 1f;
        [Tooltip("Centre of the oval kept free of paint, in metres from the effect (x towards the opponent).")] public Vector2 clearAt;
        [Tooltip("Half width and half height of the oval kept free of paint, so a fighter's outline stays readable. 0 = off.")] public Vector2 clearSize;
        [Tooltip("Meshes shown one after the other, from the frames below. Empty keeps the filter's mesh.")] public Mesh[] drawings;
        public float[] drawingFrames;

        [SerializeField, HideInInspector] Vector3 baseScale = Vector3.one;

        MeshFilter _filter;
        MeshRenderer _renderer;
        VfxEffect _effect;
        MaterialPropertyBlock _block;
        PaintColors? _colors;

        static readonly int Head = Shader.PropertyToID("_Head"), Tail = Shader.PropertyToID("_Tail"), Erode = Shader.PropertyToID("_Erode"),
            Boil = Shader.PropertyToID("_Boil"), Age = Shader.PropertyToID("_Age"), Stagger = Shader.PropertyToID("_Stagger"), InkOnly = Shader.PropertyToID("_InkOnly"),
            Density = Shader.PropertyToID("_Density"), Clear = Shader.PropertyToID("_Clear"),
            ColorA = Shader.PropertyToID("_ColorA"), ColorB = Shader.PropertyToID("_ColorB"), ColorC = Shader.PropertyToID("_ColorC"), Ink = Shader.PropertyToID("_Ink");

        /// <summary>Records the authored scale, which <see cref="size"/> multiplies.</summary>
        public void CaptureBase() => baseScale = transform.localScale;

        public void SetColors(in PaintColors colors) => _colors = colors;

        public override void Evaluate(float time, float stopTime)
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<MeshRenderer>();
                _filter = GetComponent<MeshFilter>();
                _effect = GetComponentInParent<VfxEffect>(true);
            }
            _block ??= new MaterialPropertyBlock();

            float raw = time * Fps + 0.01f;
            float frame = Mathf.Floor(raw / Mathf.Max(1, hold)) * Mathf.Max(1, hold);
            // told to stop early: whatever is on screen breaks up at once
            float stopped = time > stopTime ? Mathf.Floor((time - stopTime) * Fps / 2f) * 2f / StopFrames : 0f;
            float gone = Mathf.Clamp01(Mathf.Max(erode.Evaluate(frame), stopped));
            bool visible = raw >= from && raw < to && gone < 0.995f;
            _renderer.enabled = visible;
            if (!visible) return;

            if (drawings != null && drawings.Length > 0)
            {
                int k = 0;
                while (k + 1 < drawings.Length && raw >= drawingFrames[k + 1]) k++;
                if (_filter.sharedMesh != drawings[k]) _filter.sharedMesh = drawings[k];
            }
            transform.localScale = baseScale * size.Evaluate(frame);

            // the edge keeps boiling on the running clock while the move is frozen by hitstop
            float running = (_effect != null ? _effect.Running : time) * Fps;
            _block.SetFloat(Boil, boil > 0 ? Mathf.Floor(running / boil) % 7f : 0f);
            _block.SetFloat(Head, head.Evaluate(frame));
            _block.SetFloat(Tail, tail.Evaluate(frame));
            _block.SetFloat(Erode, gone);
            _block.SetFloat(Age, Mathf.Max(0f, frame - from + 1f) / Fps);
            _block.SetFloat(Stagger, stagger);
            _block.SetFloat(InkOnly, ink);
            _block.SetFloat(Density, density);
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
