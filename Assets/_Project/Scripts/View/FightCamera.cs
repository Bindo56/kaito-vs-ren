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
        Vector3 basePosition;
        bool hasBase;
        float shakeAmplitude, shakeTime, shakeDuration;
        Transform focus;
        float focusUntil;
        [Header("Super focus")]
        [SerializeField] float focusDistance = 3.2f;
        [SerializeField] float focusHeight = 1.3f;

        public void SetTargets(Transform a, Transform b) { fighterA = a; fighterB = b; }
        public void SetStageLimits(float minX, float maxX) { stageMinX = minX; stageMaxX = maxX; }

        void Awake() => cam = GetComponent<Camera>();

        /// <summary>Pushes in on one fighter for a moment (super flash); framing resumes afterwards.</summary>
        public void Focus(Transform target, float seconds)
        {
            focus = target;
            focusUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Shakes the view for impact; a stronger shake replaces a weaker one still running.</summary>
        public void Shake(float amplitude, float seconds)
        {
            float remaining = shakeDuration > 0 ? shakeAmplitude * (1f - shakeTime / shakeDuration) : 0f;
            if (amplitude < remaining) return;
            shakeAmplitude = amplitude;
            shakeDuration = seconds;
            shakeTime = 0f;
        }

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
            if (focus != null && Time.unscaledTime < focusUntil)
                target = new Vector3(focus.position.x, focusHeight, -focusDistance);
            if (!hasBase) { basePosition = transform.position; hasBase = true; }
            basePosition = Vector3.SmoothDamp(basePosition, target, ref velocity, smoothTime);

            Vector3 offset = Vector3.zero;
            if (shakeTime < shakeDuration)
            {
                shakeTime += Time.unscaledDeltaTime;
                float strength = shakeAmplitude * (1f - Mathf.Clamp01(shakeTime / shakeDuration));
                float t = Time.unscaledTime * 60f;
                offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * strength);
            }
            transform.position = basePosition + offset;
            transform.rotation = Quaternion.identity;
        }
    }
}
