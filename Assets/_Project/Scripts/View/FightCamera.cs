using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Side-view fighting game camera. Keeps both fighters framed: tracks their midpoint on X,
    /// zooms out as they separate, and never shows past the stage walls.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FightCamera : MonoBehaviour
    {
        [SerializeField] Transform fighterA;
        [SerializeField] Transform fighterB;

        [Header("Framing")]
        [SerializeField] float height = 1.6f;
        [SerializeField] float minDistance = 6f;
        [SerializeField] float maxDistance = 9f;
        [Tooltip("Extra distance per metre of separation between fighters.")]
        [SerializeField] float zoomPerMetre = 0.35f;
        [SerializeField] float smoothTime = 0.12f;

        [Header("Stage limits (world X)")]
        [SerializeField] float stageMinX = -10f;
        [SerializeField] float stageMaxX = 10f;

        Camera cam;
        Vector3 velocity;

        public void SetTargets(Transform a, Transform b) { fighterA = a; fighterB = b; }
        public void SetStageLimits(float minX, float maxX) { stageMinX = minX; stageMaxX = maxX; }

        void Awake() => cam = GetComponent<Camera>();

        void LateUpdate()
        {
            if (fighterA == null || fighterB == null) return;

            float midX = (fighterA.position.x + fighterB.position.x) * 0.5f;
            float separation = Mathf.Abs(fighterA.position.x - fighterB.position.x);
            float distance = Mathf.Clamp(minDistance + separation * zoomPerMetre, minDistance, maxDistance);

            // Clamp so the visible frustum width never goes past the stage walls.
            float halfWidth = distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            float minX = stageMinX + halfWidth, maxX = stageMaxX - halfWidth;
            midX = minX < maxX ? Mathf.Clamp(midX, minX, maxX) : (stageMinX + stageMaxX) * 0.5f;

            var target = new Vector3(midX, height, -distance);
            transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, smoothTime);
            transform.rotation = Quaternion.identity;
        }
    }
}
