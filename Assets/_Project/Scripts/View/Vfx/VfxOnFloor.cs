using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Keeps marks on the floor under an effect that flies above it.</summary>
    public sealed class VfxOnFloor : VfxAnimated
    {
        public float height = 0.012f;

        public override void Evaluate(float time, float stopTime)
        {
            var p = transform.position;
            transform.position = new Vector3(p.x, height, p.z);
        }
    }
}
