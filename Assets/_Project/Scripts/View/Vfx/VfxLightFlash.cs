using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Point light that flashes up and decays: sells impacts on the stage and fighters.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class VfxLightFlash : VfxAnimated
    {
        public float peak = 6f;
        public float delay;
        public float attack = 0.02f;
        public float decay = 0.2f;
        [Tooltip("Looping lights hold at this fraction of peak (with flicker) until stopped.")]
        public float sustain;
        public float flicker;
        [Tooltip("Keeps the colour set here instead of taking the fighter's main paint colour.")] public bool ownColor;

        Light _light;

        public override void Evaluate(float time, float stopTime)
        {
            _light ??= GetComponent<Light>();
            float t = time - delay;
            float k;
            if (t < 0f) k = 0f;
            else if (t < attack) k = t / attack;
            else
            {
                float tail = Mathf.Exp(-(t - attack) / Mathf.Max(0.001f, decay));
                k = Mathf.Max(tail, sustain);
            }
            if (flicker > 0f) k *= 1f - flicker * Mathf.PerlinNoise(time * 18f, 0.37f);
            k *= StopFade(time, stopTime, 0.15f);
            _light.intensity = peak * k;
            _light.enabled = _light.intensity > 0.01f;
        }
    }
}
