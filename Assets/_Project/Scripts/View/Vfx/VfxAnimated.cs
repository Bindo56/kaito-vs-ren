using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// A part of an effect that is animated by script instead of by a particle system (light flashes, swept
    /// arcs, lightning, pulsing shells). It is driven only through <see cref="Evaluate"/> with the time since
    /// the effect started, so the effect gallery can render any moment of it without playing it.
    /// </summary>
    public abstract class VfxAnimated : MonoBehaviour
    {
        /// <param name="time">Seconds since the effect started.</param>
        /// <param name="stopTime">Seconds at which a looping effect was told to stop, or infinity.</param>
        public abstract void Evaluate(float time, float stopTime);

        /// <summary>Fade-out factor for looping parts after a stop: 1 before the stop, 0 after fadeSeconds.</summary>
        protected static float StopFade(float time, float stopTime, float fadeSeconds)
        {
            if (time <= stopTime) return 1f;
            return Mathf.Clamp01(1f - (time - stopTime) / Mathf.Max(0.0001f, fadeSeconds));
        }
    }
}
