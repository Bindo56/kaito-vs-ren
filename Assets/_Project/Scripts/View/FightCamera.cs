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
        float focusDistanceNow = 3.2f, focusHeightNow = 1.3f;

        bool hasOverride;
        Vector3 overridePosition;
        Quaternion overrideRotation;

        public void SetTargets(Transform a, Transform b) { fighterA = a; fighterB = b; }

        /// <summary>Holds the camera on a staged shot (the walk-in) until <see cref="ClearOverride"/>.</summary>
        public void SetOverride(Vector3 position, Quaternion rotation)
        {
            hasOverride = true;
            overridePosition = position;
            overrideRotation = rotation;
        }

        /// <summary>Back to framing the fighters; the cut is immediate.</summary>
        public void ClearOverride()
        {
            if (!hasOverride) return;
            hasOverride = false;
            hasBase = false;
            snapNext = true;
        }

        bool snapNext;
        public void SetStageLimits(float minX, float maxX) { stageMinX = minX; stageMaxX = maxX; }

        void Awake() => cam = GetComponent<Camera>();

        /// <summary>Pushes in on one fighter for a moment (super flash); framing resumes afterwards.</summary>
        public void Focus(Transform target, float seconds) => Focus(target, seconds, focusDistance, focusHeight);

        /// <summary>As <see cref="Focus(Transform, float)"/> at a chosen distance and height (a full-body win shot).</summary>
        public void Focus(Transform target, float seconds, float distance, float height)
        {
            focusDistanceNow = distance;
            focusHeightNow = height;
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
            if (hasOverride)
            {
                transform.SetPositionAndRotation(overridePosition, overrideRotation);
                return;
            }
            if (snapNext)
            {
                // A hard cut into the fight view, not a swoop from the last staged shot.
                snapNext = false;
                basePosition = target;
                velocity = Vector3.zero;
                hasBase = true;
                transform.rotation = Quaternion.identity;
            }
            if (focus != null && Time.unscaledTime < focusUntil)
                target = new Vector3(focus.position.x, focusHeightNow, -focusDistanceNow);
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
            // Eases back to the side view after the intro's angled shots; the fight view is always square on.
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.identity, 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.01f, smoothTime)));
        }
    }
}
