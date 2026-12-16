using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Places a fighter's visual from its sim state. Reads only, never writes back. For now this drives the
    /// greybox capsule (position, facing, crouch squash); the animated character replaces it later.
    /// </summary>
    public sealed class FighterView : MonoBehaviour
    {
        [Tooltip("Mesh height in metres at scale 1; the pivot is at the mesh centre.")]
        [SerializeField] float bodyHeight = 2f;
        [SerializeField] float crouchScale = 0.65f;

        Vector3 _baseScale;

        void Awake() => _baseScale = transform.localScale;

        public void Render(in FighterState f, RulesTable rules)
        {
            bool crouching = f.ActionId == ActionId.Crouch;
            float scaleY = crouching ? _baseScale.y * crouchScale : _baseScale.y;
            transform.localScale = new Vector3(_baseScale.x, scaleY, _baseScale.z);

            Vector3 feet = SimSpace.ToWorld(f.X, f.Y);
            transform.position = feet + Vector3.up * (bodyHeight * 0.5f * scaleY);
            transform.rotation = Quaternion.Euler(0f, f.Facing > 0 ? 90f : -90f, 0f);
        }
    }
}
