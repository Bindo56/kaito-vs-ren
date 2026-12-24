using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Flying drops that take the colours handed to their effect (<see cref="VfxEffect.SetColors"/>), as its painted parts do:
    /// mostly the main one, some of the second, one in twenty in the accent.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class VfxInColors : MonoBehaviour
    {
        Gradient _mix;

        public void SetColors(in PaintColors colors)
        {
            _mix ??= new Gradient { mode = GradientMode.Fixed };
            _mix.SetKeys(new[] { new GradientColorKey(colors.main, 0.6f), new GradientColorKey(colors.second, 0.95f), new GradientColorKey(colors.accent, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            var main = GetComponent<ParticleSystem>().main;
            main.startColor = new ParticleSystem.MinMaxGradient(_mix) { mode = ParticleSystemGradientMode.RandomColor };
        }
    }
}
