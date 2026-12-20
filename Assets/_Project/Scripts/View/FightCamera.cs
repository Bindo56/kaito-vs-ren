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

        [Header("Round 1 intro")]
        [Tooltip("Distance of the close-up on each fighter during the intro.")]
        [SerializeField] float introCloseDistance = 2.6f;
        [Tooltip("Share of the intro spent on each fighter's close-up; the rest pulls back to the fight view.")]
        [Range(0.2f, 0.5f)] [SerializeField] float introShotShare = 0.4f;
        float introProgress = -1f;

        /// <summary>True while the round 1 intro shots are showing.</summary>
        public bool IntroPlaying => introProgress >= 0f;

        public void SetTargets(Transform a, Transform b) { fighterA = a; fighterB = b; }

        /// <summary>
        /// Round 1 intro at <paramref name="progress"/> (0 to 1): a slow close-up on the left fighter, a cut to
        /// the right one, then a pull back into the fight framing. The match drives it; <see cref="StopIntro"/> ends it.
        /// </summary>
        public void ShowIntro(float progress) => introProgress = Mathf.Clamp01(progress);

        public void StopIntro() => introProgress = -1f;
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
            if (IntroPlaying)
            {
                IntroShot(introProgress, target, out var pos, out var rot);
                transform.SetPositionAndRotation(pos, rot);
                basePosition = pos;
                velocity = Vector3.zero;
                return;
            }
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
            // Eases back to the side view after the intro's angled shots; the fight view is always square on.
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.identity, 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.01f, smoothTime)));
        }

        /// <summary>Camera for intro progress t: close-up on A, cut to B, then a pull back to the fight view.</summary>
        void IntroShot(float t, Vector3 fightView, out Vector3 position, out Quaternion rotation)
        {
            float share = introShotShare;
            if (t < share * 2f)
            {
                bool first = t < share;
                var who = first ? fighterA : fighterB;
                var other = first ? fighterB : fighterA;
                float local = first ? t / share : (t - share) / share;
                float facing = Mathf.Sign(other.position.x - who.position.x);
                if (facing == 0f) facing = first ? 1f : -1f;
                // Slow drift round the front of the fighter, rising from chest to head height.
                float angle = Mathf.Lerp(55f, 25f, Smooth(local)) * Mathf.Deg2Rad;
                var look = who.position + Vector3.up * Mathf.Lerp(1.0f, 1.35f, local);
                var dir = new Vector3(Mathf.Sin(angle) * facing, 0f, -Mathf.Cos(angle));
                position = look + dir * Mathf.Lerp(introCloseDistance, introCloseDistance * 1.15f, local) + Vector3.up * 0.1f;
                rotation = Quaternion.LookRotation(look - position);
                return;
            }
            // Pull back from a raised three-quarter view to the fight framing, ending square on.
            float k = Smooth((t - share * 2f) / Mathf.Max(0.01f, 1f - share * 2f));
            var pivot = new Vector3(fightView.x, height, 0f);
            float yaw = Mathf.Lerp(28f, 0f, k);
            float radius = Mathf.Lerp(-fightView.z * 0.6f, -fightView.z, k);
            position = pivot + Quaternion.Euler(Mathf.Lerp(12f, 0f, k), yaw, 0f) * new Vector3(0f, 0f, -radius);
            rotation = Quaternion.LookRotation(pivot - position);
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
