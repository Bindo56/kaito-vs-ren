using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Drives a swept-arc mesh (VfxSlash shader): the head runs along the arc, then the trail fades.</summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class VfxArcSweep : VfxAnimated
    {
        public float delay;
        public float sweepSeconds = 0.12f;
        public float tailLength = 0.6f;
        public float fadeSeconds = 0.15f;
        [Tooltip("Spin around local Y while sweeping (degrees per second), for spinning kicks.")]
        public float spin;
        public bool repeat;

        [SerializeField, HideInInspector] Quaternion baseRotation = Quaternion.identity;
        [SerializeField, HideInInspector] bool baseCaptured;

        Renderer _renderer;
        MaterialPropertyBlock _block;
        static readonly int Progress = Shader.PropertyToID("_Progress");
        static readonly int Length = Shader.PropertyToID("_Length");
        static readonly int Fade = Shader.PropertyToID("_Fade");

        /// <summary>Records the authored rotation as the tilt that spin is applied on top of.</summary>
        public void CaptureBaseRotation()
        {
            baseRotation = transform.localRotation;
            baseCaptured = true;
        }

        public override void Evaluate(float time, float stopTime)
        {
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            _block ??= new MaterialPropertyBlock();
            float t = time - delay;
            float cycle = sweepSeconds + fadeSeconds;
            if (repeat && t > 0f) t %= cycle;

            float head = t <= 0f ? 0f : Mathf.Clamp01(t / sweepSeconds) * (1f + tailLength * 0.5f);
            float fade = t < sweepSeconds ? 1f : Mathf.Clamp01(1f - (t - sweepSeconds) / fadeSeconds);
            if (t <= 0f) fade = 0f;
            fade *= StopFade(time, stopTime, 0.1f);

            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(Progress, head);
            _block.SetFloat(Length, tailLength);
            _block.SetFloat(Fade, fade);
            _renderer.SetPropertyBlock(_block);
            _renderer.enabled = fade > 0.001f;

            if (spin != 0f)
            {
                // spin around the part's own (possibly tilted) up axis, keeping the authored tilt
                if (!baseCaptured) { baseRotation = transform.localRotation; baseCaptured = true; }
                transform.localRotation = baseRotation * Quaternion.Euler(0f, time * spin, 0f);
            }
        }
    }
}
