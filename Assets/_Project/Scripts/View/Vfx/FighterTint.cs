using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Body tint overlay on a fighter: Burnout grey-out, burn fire rim, and each character's super glow.
    /// Adds one extra material (ConceptHaus/VFX/BodyTint) on the fighter's body renderers while a look is
    /// active and removes it when the look has faded out, so the fighter's own materials are never changed.
    /// Driven every frame by <see cref="EventPlayer"/> through <see cref="Show"/>.
    /// On the modular fighter (every mesh has the UV2 body gradient) a new look sweeps over the body instead
    /// of popping on: up from the feet by default, or out from the chest (<see cref="PlaySweep"/>).
    /// </summary>
    public sealed class FighterTint : MonoBehaviour
    {
        public enum Look { None, Burnout, Burn, SuperKaito, SuperRen }

        const float FadeIn = 0.08f;
        const float FadeOut = 0.3f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        static readonly int RimId = Shader.PropertyToID("_Rim");
        static readonly int FillColorId = Shader.PropertyToID("_FillColor");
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
        float _sweep = SweepDone;
        Vector2 _sweepDir = FeetToHead;

        Material _overlay;
        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Material[]> _originals = new List<Material[]>();
        bool _attached;
        Look _look, _shown;
        float _weight;

        /// <summary>Creates the overlay from the library's BodyTint material (no-op without one).</summary>
        public void Init(Material template)
        {
            if (template == null || _overlay != null) return;
            _overlay = new Material(template) { name = "BodyTint (instance)" };
            _renderers.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                if (r.GetComponentInParent<VfxEffect>() != null) continue;
                _renderers.Add(r);
            }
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
            if (_look != Look.None && _look != _shown)
            {
                if (_weight < 0.01f) PlaySweep(_sweepDir); // a look starting from nothing climbs over the body
                _shown = _look;
                Apply(_shown);
            }
            if (_sweep < SweepDone)
            {
                _sweep = sweepTime > 0f ? Mathf.MoveTowards(_sweep, SweepDone, (SweepDone - SweepStart) / sweepTime * Time.deltaTime) : SweepDone;
                _overlay.SetFloat(SweepId, _sweep);
            }
            float target = _look == Look.None ? 0f : 1f;
            float rate = target > _weight ? 1f / FadeIn : 1f / FadeOut;
            _weight = Mathf.MoveTowards(_weight, target, rate * Time.deltaTime);

            if (_weight > 0.001f)
            {
                if (!_attached) Attach(true);
                float pulse = _shown == Look.Burnout ? 0.85f + 0.15f * Mathf.Sin(Time.time * 6f) : 1f;
                _overlay.SetFloat(WeightId, _weight * pulse);
            }
            else if (_attached)
            {
                Attach(false);
                _shown = Look.None;
            }
        }

        void Attach(bool on)
        {
            if (on)
            {
                _originals.Clear();
                foreach (var r in _renderers)
                {
                    var mats = r != null ? r.sharedMaterials : null;
                    _originals.Add(mats);
                    if (mats == null) continue;
                    var withOverlay = new Material[mats.Length + 1];
                    mats.CopyTo(withOverlay, 0);
                    withOverlay[mats.Length] = _overlay;
                    r.sharedMaterials = withOverlay;
                }
            }
            else
            {
                for (int i = 0; i < _renderers.Count; i++)
                    if (_renderers[i] != null && _originals[i] != null) _renderers[i].sharedMaterials = _originals[i];
            }
            _attached = on;
        }

        void Apply(Look look)
        {
            switch (look)
            {
                case Look.Burnout:
                    Set(new Color(0.5f, 0.62f, 1f) * 0.8f, 3f, 0.7f, new Color(0.42f, 0.45f, 0.52f), 0.55f, 0.2f, new Vector4(0f, -0.3f, 2f, 2f));
                    break;
                case Look.Burn:
                    Set(new Color(1f, 0.45f, 0.1f) * 2.2f, 1.8f, 1.2f, new Color(0.35f, 0.08f, 0.02f), 0.25f, 0.8f, new Vector4(0f, -2.5f, 3f, 3f));
                    break;
                case Look.SuperKaito:
                    Set(new Color(0.3f, 0.6f, 1f) * 2.6f, 1.6f, 1.4f, new Color(0.15f, 0.3f, 0.7f), 0.18f, 0.55f, new Vector4(0.3f, -1.2f, 2.5f, 2.5f));
                    break;
                case Look.SuperRen:
                    Set(new Color(1f, 0.5f, 0.12f) * 2.6f, 1.6f, 1.4f, new Color(0.6f, 0.2f, 0.05f), 0.18f, 0.75f, new Vector4(0f, -2f, 2.5f, 2.5f));
                    break;
            }
        }

        void Set(Color rim, float power, float strength, Color fill, float fillAmount, float noise, Vector4 scroll)
        {
            _overlay.SetColor(ColorId, rim);
            _overlay.SetColor(SweepEdgeColorId, rim * 1.6f);
            _overlay.SetFloat(RimPowerId, power);
            _overlay.SetFloat(RimId, strength);
            _overlay.SetColor(FillColorId, fill);
            _overlay.SetFloat(FillId, fillAmount);
            _overlay.SetFloat(NoiseAmountId, noise);
            _overlay.SetVector(NoiseScrollId, scroll);
        }

        void OnDestroy()
        {
            if (_attached) Attach(false);
            if (_overlay != null) { if (Application.isPlaying) Destroy(_overlay); else DestroyImmediate(_overlay); }
        }
    }
}
