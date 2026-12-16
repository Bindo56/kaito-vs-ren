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

        public void Render(in FighterState f, CharacterTable character)
        {
            bool down = f.ActionId == ActionId.Knockdown || f.ActionId == ActionId.KO && !f.Airborne;
            bool crouching = !down && Boxes.IsCrouching(f, character);
            float scaleY = crouching ? _baseScale.y * crouchScale : _baseScale.y;
            transform.localScale = new Vector3(_baseScale.x, scaleY, _baseScale.z);

            Vector3 feet = SimSpace.ToWorld(f.X, f.Y);
            float yaw = f.Facing > 0 ? 90f : -90f;
            if (down)
            {
                // Lying on the floor, head away from the opponent.
                transform.position = feet + Vector3.up * (bodyHeight * 0.15f);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                return;
            }
            float tilt = f.ActionId == ActionId.AirHit || f.ActionId == ActionId.KO ? -60f
                       : f.ActionId.IsHitstun() ? -12f : 0f;
            transform.position = feet + Vector3.up * (bodyHeight * 0.5f * scaleY);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f);
        }
    }
}
