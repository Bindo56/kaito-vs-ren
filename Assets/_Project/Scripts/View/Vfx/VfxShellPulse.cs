using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Scale and intensity pulse for shells and rings (Drive Parry barrier, ground glows).</summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class VfxShellPulse : VfxAnimated
    {
        public float growSeconds = 0.08f;
        public float baseScale = 1.9f;
        public float breathe = 0.03f;
        public float breatheRate = 9f;
        public float intensity = 1f;
        public float flashIntensity = 3f;
        public float fadeOut = 0.15f;

        Renderer _renderer;
        MaterialPropertyBlock _block;
        static readonly int Intensity = Shader.PropertyToID("_Intensity");

        public override void Evaluate(float time, float stopTime)
        {
            _renderer ??= GetComponent<Renderer>();
            _block ??= new MaterialPropertyBlock();
            float grow = Mathf.Clamp01(time / Mathf.Max(0.001f, growSeconds));
            float ease = 1f - (1f - grow) * (1f - grow);
            float scale = baseScale * Mathf.Lerp(0.6f, 1f, ease) * (1f + breathe * Mathf.Sin(time * breatheRate));
            transform.localScale = Vector3.one * scale;

            float flash = Mathf.Lerp(flashIntensity, intensity, Mathf.Clamp01((time - growSeconds) / 0.12f));
            float k = flash * StopFade(time, stopTime, fadeOut);
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(Intensity, k);
            _renderer.SetPropertyBlock(_block);
            _renderer.enabled = k > 0.001f;
        }
    }
}
