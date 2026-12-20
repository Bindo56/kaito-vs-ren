using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Spins a part at a constant rate (rings, swirls).</summary>
    public sealed class VfxSpinner : VfxAnimated
    {
        public Vector3 degreesPerSecond = new Vector3(0f, 0f, 360f);

        public override void Evaluate(float time, float stopTime)
        {
            transform.localRotation = Quaternion.Euler(degreesPerSecond * time);
        }
    }
}
