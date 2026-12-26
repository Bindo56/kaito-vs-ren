using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Paint overlay on a fighter: a brushed rim and torn patches for Burnout, burning, crackling and each character's super.
    /// Adds one extra material (ConceptHaus/VFX/BodyTint) on the fighter's body renderers while a look is
    /// active and removes it when the look has faded out, so the fighter's own materials are never changed.
    /// Driven every frame by <see cref="EventPlayer"/> through <see cref="Show"/>.
    /// On the modular fighter (every mesh has the UV2 body gradient) a new look sweeps over the body instead
    /// of popping on: up from the feet by default, or out from the chest (<see cref="PlaySweep"/>).
    /// </summary>
    public sealed class FighterTint : MonoBehaviour
    {
        public enum Look { None, Burnout, Burn, SuperKaito, SuperRen, Drive, Ki }

        const float FadeIn = 0.08f;
        const float FadeOut = 0.3f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        static readonly int RimId = Shader.PropertyToID("_Rim");
        static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        static readonly int FillInkId = Shader.PropertyToID("_FillInk");
        static readonly int FillId = Shader.PropertyToID("_Fill");
        static readonly int NoiseScrollId = Shader.PropertyToID("_NoiseScroll");
        static readonly int NoiseAmountId = Shader.PropertyToID("_NoiseAmount");
        static readonly int WeightId = Shader.PropertyToID("_Weight");
        static readonly int SweepId = Shader.PropertyToID("_Sweep");
        static readonly int SweepDirId = Shader.PropertyToID("_SweepDir");
        static readonly int SweepEdgeColorId = Shader.PropertyToID("_SweepEdgeColor");

        /// <summary>Sweep axes in UV2: up the body from the soles, or out from the chest to the hands and feet.</summary>
        public static readonly Vector2 FeetToHead = new Vector2(0f, 1f), CoreToLimbs = new Vector2(1f, 0f);
        const float SweepStart = -0.2f, SweepDone = 1.2f;

        [Tooltip("Seconds a new look takes to sweep over the whole body (0 = appear at once).")]
        public float sweepTime = 0.3f;
        [Tooltip("Real seconds the paint of a Drive Impact stays on the body, counted from when it lands. The last 0.2 s it breaks up.")]
        public float paintSeconds = 1f;
        const float PaintBreakUp = 0.2f;
        /// <summary>Share of the time in which a hit stops the fighter that counts for the paint and the fire on the body.</summary>
        public const float HeldShare = 0.5f;
        /// <summary>A hit stops this fighter: what is on the body lasts longer by a part of that time, so that enough of it is left when they move again.</summary>
        public bool Held { get; set; }
        // it runs out from the contact point over the body, in held steps
        const float PaintSpread = 0.1f, PaintReach = 1.3f, PaintStart = 0.22f;
        Vector3 _paintAt;
        float _paintFor, _paintReach;
        float _sweep = SweepDone;
        Vector2 _sweepDir = FeetToHead;

        Material _overlay;
        Animator _model;
        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Material[]> _originals = new List<Material[]>();
        bool _attached, _paintAttached;
        Material _paint, _fire; // the coat worn last: burning or crackling
        readonly Dictionary<Material, Material> _coats = new Dictionary<Material, Material>(); // by library material
        float _fireTime = float.PositiveInfinity, _fireFor;
        bool _fireAttached, _warming;
        const float FireClimb = 0.28f, FireBreakUp = 0.3f;
        static readonly int FrontId = Shader.PropertyToID("_Front"), LeftId = Shader.PropertyToID("_Left"), StepId = Shader.PropertyToID("_Step");
        float _paintTime = float.PositiveInfinity;
        PaintColors _drive;
        static readonly int ColorAId = Shader.PropertyToID("_ColorA"), ColorBId = Shader.PropertyToID("_ColorB"),
            ColorCId = Shader.PropertyToID("_ColorC"), InkId = Shader.PropertyToID("_Ink"), AmountId = Shader.PropertyToID("_Amount"), FromId = Shader.PropertyToID("_From"),
            ContactId = Shader.PropertyToID("_Contact"), ArmFromId = Shader.PropertyToID("_ArmFrom"), ArmToId = Shader.PropertyToID("_ArmTo"), ArmColorId = Shader.PropertyToID("_ArmColor");
        Look _look, _shown;
        float _weight, _clock;
        static readonly int ClockId = Shader.PropertyToID("_Clock");

        /// <summary>
        /// Creates the overlay from the library's BodyTint material (no-op without one). Call it every frame: a new
        /// match can give the fighter another model, whose renderers are then picked up.
        /// </summary>
        public void Init(Material template)
        {
            if (template == null || (_overlay != null && !ModelReplaced())) return;
            if (_overlay == null) _overlay = new Material(template) { name = "BodyTint (instance)" };
            _attached = _paintAttached = _fireAttached = _warming = false;
            Reattach(); // take the overlays off whatever is left of the last model
            _model = CurrentModel;
            _renderers.Clear();
            _originals.Clear();
            _paintTime = _fireTime = float.PositiveInfinity;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                if (r.GetComponentInParent<VfxEffect>() != null) continue;
                _renderers.Add(r);
            }
        }

        bool ModelReplaced()
        {
            if (_model != CurrentModel) return true;
            foreach (var r in _renderers) if (r == null) return true;
            return false;
        }

        Animator CurrentModel => TryGetComponent<FighterView>(out var view) ? view.Model : null;

        /// <summary>Colours of <see cref="Look.Drive"/> on this fighter.</summary>
        public void SetDriveColors(in PaintColors colors) => _drive = colors;

        /// <summary>
        /// Splashes paint over the fighter from one side (world x, -1 or 1). After <paramref name="delay"/> real
        /// seconds it runs out from the contact point, stays for <see cref="paintSeconds"/>, then flakes off. Another
        /// hit starts it afresh. With <paramref name="seconds"/> and <paramref name="reach"/> it is a small patch round
        /// the contact instead, which never takes the place of the big one.
        /// </summary>
        public void Splash(Material template, in PaintColors colors, float from, Vector3 contact, float delay, float seconds = 0f, float reach = 0f)
        {
            if (template == null || _overlay == null) return;
            if (reach > 0f && _paintReach <= 0f && !float.IsPositiveInfinity(_paintTime)) return;
            _paintFor = seconds > 0f ? seconds : paintSeconds;
            _paintReach = reach;
            if (_paint == null) _paint = new Material(template) { name = "BodyPaint (instance)" };
            _paint.SetColor(ColorAId, colors.main);
            _paint.SetColor(ColorBId, colors.second);
            _paint.SetColor(ColorCId, colors.accent);
            _paint.SetColor(InkId, colors.ink);
            _paint.SetFloat(FromId, from);
            ClearPaint();
            _paintAt = transform.InverseTransformPoint(contact);
            _paintTime = -delay;
            UpdatePaint(0f);
        }

        /// <summary>Takes the paint and the fire off at once (a new round).</summary>
        public void ClearPaint()
        {
            _paintTime = _fireTime = float.PositiveInfinity;
            if (!_paintAttached && !_fireAttached) return;
            _paintAttached = _fireAttached = false;
            Reattach();
        }

        /// <summary>Takes everything off at once: the paint, the fire and the look, which else dries over some frames (the match was reset).</summary>
        public void Clear()
        {
            ClearPaint();
            _look = _shown = Look.None;
            _weight = 0f;
            if (_attached) Attach(false);
        }

        /// <summary>
        /// Sets the fighter alight for some seconds: charred, glowing paint climbs from the feet and falls off in patches
        /// at the end. Lit again while burning, it burns on without starting over. The library's BodyKi does the same with
        /// crackling paint that runs out from the chest.
        /// </summary>
        public void Ignite(Material template, in PaintColors colors, float seconds)
        {
            if (template == null || _overlay == null) return;
            var coat = Coat(template);
            if (coat != _fire)
            {
                _fireAttached = false; // the other one comes off
                _fire = coat;
            }
            _fire.SetColor(ColorAId, colors.main);
            _fire.SetColor(ColorBId, colors.second);
            _fire.SetColor(ColorCId, colors.accent);
            bool burning = _fireAttached;
            if (!burning) _fireTime = 0f;
            _fireFor = (burning ? _fireTime : 0f) + seconds;
            UpdateFire(0f);
        }

        /// <summary>
        /// Draws the overlays on the body without showing any of them, so the graphics card has set them up before the
        /// first hit. Off again it leaves the fighter as it was.
        /// </summary>
        public void Warm(Material paint, Material fire, bool on, Material ki = null)
        {
            if (_overlay == null || on == _warming) return;
            if (on)
            {
                if (_paint == null && paint != null) _paint = new Material(paint) { name = "BodyPaint (instance)" };
                if (fire != null) Coat(fire);
                if (ki != null) Coat(ki);
                if (_paint == null || _coats.Count == 0) return;
                _paint.SetFloat(AmountId, 0f);
                _paint.SetVector(ContactId, new Vector4(0f, -1000f, 0f, 0f));
                foreach (var coat in _coats.Values) coat.SetFloat(LeftId, 0f);
                _overlay.SetFloat(WeightId, 0f);
            }
            _warming = on;
            Reattach();
        }

        Material Coat(Material template)
        {
            if (!_coats.TryGetValue(template, out var coat) || coat == null)
                _coats[template] = coat = new Material(template) { name = template.name + " (instance)" };
            return coat;
        }

        void UpdateFire(float step)
        {
            if (_fire == null || float.IsPositiveInfinity(_fireTime)) return;
            _fireTime += step;
            if (Held) _fireFor += step * (1f - HeldShare);
            float steps = PaintPace.Finer(FightClock.Speed), drawing = Mathf.Floor(_fireTime * 20f * steps + 0.01f) / steps; // each picture is held for three frames
            _fire.SetFloat(StepId, drawing);
            _fire.SetFloat(FrontId, Mathf.Lerp(0f, 1.25f, (drawing + 1f) / 20f / FireClimb));
            _fire.SetFloat(LeftId, Mathf.Clamp01((_fireFor - drawing / 20f) / FireBreakUp));
            bool on = _fireTime < _fireFor;
            if (!on) _fireTime = float.PositiveInfinity;
            if (on == _fireAttached) return;
            _fireAttached = on;
            Reattach();
        }

        void UpdatePaint(float step)
        {
            if (_paint == null || float.IsPositiveInfinity(_paintTime)) return;
            _paintTime += step;
            if (Held) _paintFor += step * (1f - HeldShare);
            float left = Mathf.Ceil((_paintFor - _paintTime) * 20f - 0.01f) / 20f;
            _paint.SetFloat(AmountId, Mathf.Clamp01(left / PaintBreakUp));
            float spread = Mathf.Clamp01((Mathf.Floor(Mathf.Max(0f, _paintTime) * 30f + 0.01f) / 30f) / PaintSpread);
            Vector4 at = transform.TransformPoint(_paintAt);
            at.w = _paintReach > 0f ? Mathf.Lerp(_paintReach * 0.5f, _paintReach, spread)
                : Mathf.Lerp(PaintStart, PaintReach, spread) + (spread >= 1f ? 100f : 0f); // then it covers all of it
            _paint.SetVector(ContactId, at);
            bool on = _paintTime >= 0f && _paintTime < _paintFor;
            if (_paintTime >= _paintFor) _paintTime = float.PositiveInfinity;
            if (on == _paintAttached) return;
            _paintAttached = on;
            Reattach();
        }

        /// <summary>
        /// Draws a thin bright rim on the striking arm while a look is on, so it stands out from paint behind it.
        /// Call it every frame; a black colour takes it off.
        /// </summary>
        public void ShowArm(Vector3 shoulder, Vector3 fist, Color color)
        {
            if (_overlay == null) return;
            _overlay.SetVector(ArmFromId, shoulder);
            _overlay.SetVector(ArmToId, fist);
            _overlay.SetColor(ArmColorId, color);
        }

        /// <summary>The look wanted this frame. None fades the current one out.</summary>
        public void Show(Look look) => _look = look;

        /// <summary>Restarts the sweep of the current look along a UV2 axis (<see cref="FeetToHead"/>, <see cref="CoreToLimbs"/>).</summary>
        public void PlaySweep(Vector2 axis)
        {
            if (_overlay == null) return;
            _sweepDir = axis;
            _sweep = sweepTime > 0f ? SweepStart : SweepDone;
            _overlay.SetVector(SweepDirId, new Vector4(axis.x, axis.y, 0f, 0f));
            _overlay.SetFloat(SweepId, _sweep);
        }

        /// <summary>Editor previews: holds the sweep front at a point (0 = nothing covered, 1 = all).</summary>
        public void PreviewSweep(float front, Vector2 axis)
        {
            if (_overlay == null) return;
            _sweepDir = axis;
            _sweep = SweepDone; // LateUpdate leaves it alone
            _overlay.SetVector(SweepDirId, new Vector4(axis.x, axis.y, 0f, 0f));
            _overlay.SetFloat(SweepId, front);
        }

        /// <summary>Shows a look at a fixed weight right away (editor previews, where LateUpdate does not run).</summary>
        public void Preview(Look look, float weight)
        {
            if (_overlay == null) return;
            _look = _shown = look;
            _weight = weight;
            Apply(look);
            _overlay.SetFloat(WeightId, weight);
            if (!_attached && weight > 0f) Attach(true);
            else if (_attached && weight <= 0f) Attach(false);
        }

        void LateUpdate()
        {
            if (_overlay == null) return;
            // the clock on the wall, unless pictures are being captured at a fixed rate
            UpdatePaint(FightClock.Delta);
            UpdateFire(FightClock.Delta);
            _clock += PaintPace.Delta;
            _overlay.SetFloat(ClockId, _clock);
            if (_look != Look.None && _look != _shown)
            {
                if (_weight < 0.01f) PlaySweep(_sweepDir); // a look starting from nothing climbs over the body
                _shown = _look;
                Apply(_shown);
            }
            if (_sweep < SweepDone)
            {
                _sweep = sweepTime > 0f ? Mathf.MoveTowards(_sweep, SweepDone, (SweepDone - SweepStart) / sweepTime * FightClock.Delta) : SweepDone;
                _overlay.SetFloat(SweepId, _sweep);
            }
            float target = _look == Look.None ? 0f : 1f;
            float rate = target > _weight ? 1f / FadeIn : 1f / FadeOut;
            _weight = Mathf.MoveTowards(_weight, target, rate * FightClock.Delta);

            if (_weight > 0.001f)
            {
                if (!_attached) Attach(true);
                _overlay.SetFloat(WeightId, _weight);
            }
            else if (_attached)
            {
                Attach(false);
                _shown = Look.None;
            }
        }

        void Attach(bool on)
        {
            _attached = on;
            Reattach();
        }

        /// <summary>Gives every renderer its own materials plus the overlays in use: paint first, tint on top.</summary>
        void Reattach()
        {
            if (_originals.Count == 0)
            {
                if (!_attached && !_paintAttached && !_fireAttached && !_warming) return;
                foreach (var r in _renderers) _originals.Add(r != null ? r.sharedMaterials : null);
            }
            for (int i = 0; i < _renderers.Count; i++)
            {
                var own = _originals[i];
                if (_renderers[i] == null || own == null) continue;
                var all = new List<Material>(own);
                if (_paintAttached || _warming) all.Add(_paint);
                if (_warming) all.AddRange(_coats.Values);
                else if (_fireAttached) all.Add(_fire);
                if (_attached || _warming) all.Add(_overlay);
                _renderers[i].sharedMaterials = all.ToArray();
            }
            if (!_attached && !_paintAttached && !_fireAttached && !_warming) _originals.Clear();
        }

        void Apply(Look look)
        {
            var none = Color.black;
            switch (look)
            {
                case Look.Burnout: // worn out: dry grey paint on much of the cloth
                    Set(new Color(0.56f, 0.6f, 0.68f), 3.2f, new Color(0.4f, 0.42f, 0.47f), new Color(0.1f, 0.1f, 0.13f), 0.34f, 1f, new Vector4(0f, -0.3f, 2f, 2f), true);
                    break;
                case Look.Burn:
                    // a thin burning outline; the coat is VfxBodyFire, and its climbing flames are the front
                    Set(new Color(1f, 0.56f, 0.02f), 5f, none, none, 0f, 0.7f, new Vector4(0f, -2.5f, 3f, 3f), false);
                    break;
                case Look.Ki:
                    Set(new Color(0.35f, 0.68f, 1f), 5f, none, none, 0f, 0.6f, new Vector4(0.8f, -1f, 3f, 3f), false);
                    break;
                case Look.Drive:
                    Set(_drive.main, 3.6f, none, none, 0f, 0.5f, new Vector4(-0.6f, -0.8f, 2f, 2f), true);
                    break;
                case Look.SuperKaito:
                    Set(new Color(0.42f, 0.78f, 1f), 3f, new Color(0.03f, 0.3f, 1f), new Color(0.72f, 0.93f, 1f), 0.13f, 0.9f, new Vector4(0.3f, -1.2f, 2.5f, 2.5f), true);
                    break;
                case Look.SuperRen:
                    Set(new Color(1f, 0.62f, 0.04f), 3f, new Color(0.95f, 0.16f, 0.01f), new Color(1f, 0.8f, 0.1f), 0.13f, 0.9f, new Vector4(0f, -2f, 2.5f, 2.5f), true);
                    break;
            }
        }

        /// <summary>The paint of a look: its rim, the patches on the cloth, and whether its front is drawn as it climbs.</summary>
        void Set(Color rim, float thin, Color patch, Color patchEdge, float share, float torn, Vector4 run, bool frontLine)
        {
            _overlay.SetColor(ColorId, rim);
            _overlay.SetColor(SweepEdgeColorId, frontLine ? rim : Color.black);
            _overlay.SetFloat(RimPowerId, thin);
            _overlay.SetFloat(RimId, 1f);
            _overlay.SetColor(FillColorId, patch);
            _overlay.SetColor(FillInkId, patchEdge);
            _overlay.SetFloat(FillId, share);
            _overlay.SetFloat(NoiseAmountId, torn);
            _overlay.SetVector(NoiseScrollId, run);
        }

        void OnDestroy()
        {
            _paintAttached = _fireAttached = _warming = false;
            Attach(false);
            foreach (var coat in _coats.Values) if (coat != null) { if (Application.isPlaying) Destroy(coat); else DestroyImmediate(coat); }
            _coats.Clear();
            if (_paint != null) { if (Application.isPlaying) Destroy(_paint); else DestroyImmediate(_paint); }
            if (_overlay != null) { if (Application.isPlaying) Destroy(_overlay); else DestroyImmediate(_overlay); }
        }
    }
}
