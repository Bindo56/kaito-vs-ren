using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Side-view fighting game camera. Keeps both fighters framed: tracks their midpoint on X,
    /// zooms out as they separate, and stops just past the stage walls.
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
        [Tooltip("How far past the walls the fight view may look, in metres, so a cornered fighter is wholly in the picture.")]
        [SerializeField] float cornerRoom = 0.5f;
        [Tooltip("Room left beyond somebody who lies or sits at the wall, and the furthest the view goes past the wall for them, in metres.")]
        [SerializeField] float downedMargin = 0.7f, downedRoom = 2f;

        Camera cam;
        Vector3 velocity;
        Vector3 basePosition;
        bool hasBase;
        HitShake shake;
        float shakeTime;
        [Tooltip("How strongly hits shake the picture: 0 not at all, 1 as meant.")]
        [SerializeField, Range(0f, 1.5f)] float shakeStrength = 1f;

        /// <summary>How strongly hits shake the picture, 0 to 1.5.</summary>
        public float ShakeStrength { get => shakeStrength; set => shakeStrength = Mathf.Clamp(value, 0f, 1.5f); }

        bool hasShot;
        Vector3 shotEye;
        Quaternion shotTurn;
        float shotLens, shotWeight;

        /// <summary>
        /// A shot of a hit with an angle and a lens of its own, <paramref name="weight"/> of the way from the fight view (0)
        /// to it (1). It holds until the next call or <see cref="ClearShot"/>.
        /// </summary>
        public void SetShot(Vector3 eye, Quaternion turn, float lens, float weight)
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (hasOverride) return;
            if (!hasShot) fightLens = cam.fieldOfView;
            hasShot = true;
            shotEye = eye;
            shotTurn = turn;
            shotLens = lens;
            shotWeight = Mathf.Clamp01(weight);
        }

        public void ClearShot()
        {
            if (!hasShot) return;
            hasShot = false;
            cam.fieldOfView = fightLens;
        }

        /// <summary>The lens of the fight view, whatever the camera shows right now.</summary>
        float Lens => hasShot ? fightLens : cam.fieldOfView;
        Transform focus;
        float focusUntil;
        [Header("Super focus")]
        [SerializeField] float focusDistance = 3.2f;
        [SerializeField] float focusHeight = 1.3f;
        float? focusX;
        float focusDistanceNow = 3.2f, focusHeightNow = 1.3f, focusPastWall = float.PositiveInfinity;

        bool hasOverride;
        Vector3 overridePosition;
        Quaternion overrideRotation;
        float fightLens;

        public void SetTargets(Transform a, Transform b) { fighterA = a; fighterB = b; }

        /// <summary>Holds the camera on a staged shot (the walk-in) with its own lens until <see cref="ClearOverride"/>.</summary>
        public void SetOverride(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            if (cam == null) cam = GetComponent<Camera>();
            ClearShot();
            if (!hasOverride) fightLens = cam.fieldOfView;
            cam.fieldOfView = fieldOfView;
            hasOverride = true;
            overridePosition = position;
            overrideRotation = rotation;
        }

        /// <summary>Back to framing the fighters; the cut is immediate.</summary>
        public void ClearOverride()
        {
            if (!hasOverride) return;
            hasOverride = false;
            cam.fieldOfView = fightLens;
            hasBase = false;
            snapNext = true;
        }

        bool snapNext;
        Quaternion level = Quaternion.identity; // how the fight view is turned
        public void SetStageLimits(float minX, float maxX) { stageMinX = minX; stageMaxX = maxX; }

        void Awake() => cam = GetComponent<Camera>();

        /// <summary>Pushes in on one fighter for a moment (super flash); framing resumes afterwards.</summary>
        public void Focus(Transform target, float seconds) => Focus(target, seconds, focusDistance, focusHeight);

        /// <summary>
        /// As <see cref="Focus(Transform, float)"/> at a chosen distance and height (a full-body win shot).
        /// <paramref name="pastWall"/> limits how far beyond the stage walls the shot may look, in metres.
        /// </summary>
        public void Focus(Transform target, float seconds, float distance, float height, float pastWall = float.PositiveInfinity)
        {
            focusPastWall = pastWall;
            focusDistanceNow = distance;
            focusHeightNow = height;
            focus = target;
            focusX = null;
            focusUntil = Time.time + seconds;
        }

        /// <summary>Holds a shot worked out by <see cref="WinShot"/>; call it for every picture, as the bodies may still move.</summary>
        public void Focus(in WinShot shot, float seconds)
        {
            focusPastWall = float.PositiveInfinity;
            focusDistanceNow = shot.Distance;
            focusHeightNow = shot.Height;
            focus = null;
            focusX = shot.X;
            focusUntil = Time.time + seconds;
        }

        /// <summary>The width of the picture over its distance, at the depth of the fighters.</summary>
        public float WidthPerMetre
        {
            get
            {
                if (cam == null) cam = GetComponent<Camera>();
                return 2f * Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            }
        }

        /// <summary>Shakes the view for impact; a stronger shake replaces a weaker one still running.</summary>
        public void Shake(in HitShake knock)
        {
            float left = shake.Seconds > 0f ? Mathf.Clamp01(1f - shakeTime / shake.Seconds) : 0f;
            if (knock.Metres < shake.Metres * left * left) return;
            shake = knock;
            shakeTime = 0f;
        }

        /// <summary>
        /// A hit has stopped the fight: the view stays where it is and only shakes with the blow. A push-in on a fighter goes on.
        /// </summary>
        public bool Held { get; set; }

        bool Focusing => (focus != null || focusX.HasValue) && Time.time < focusUntil;

        /// <summary>
        /// From where to where on X the bodies reach that are down, or null. At a wall they lie further out than anybody
        /// stands, and the view goes along until they are up.
        /// </summary>
        public Vector2? Downed { get; set; }

        /// <summary>Where the camera wants to stand to frame both fighters.</summary>
        Vector3 Framing()
        {
            float midX = (fighterA.position.x + fighterB.position.x) * 0.5f;
            float separation = Mathf.Abs(fighterA.position.x - fighterB.position.x);
            float distance = Mathf.Clamp(minDistance + separation * zoomPerMetre, minDistance, maxDistance);
            // Clamp so the picture ends just past the stage walls.
            float left = cornerRoom, right = cornerRoom;
            if (Downed is Vector2 body)
            {
                left = Mathf.Clamp(stageMinX - body.x + downedMargin, cornerRoom, downedRoom);
                right = Mathf.Clamp(body.y + downedMargin - stageMaxX, cornerRoom, downedRoom);
            }
            return new Vector3(BetweenWalls(midX, distance, left, right), height, -distance);
        }

        Vector3 FocusShot() => new Vector3(BetweenWalls(focusX ?? focus.position.x, focusDistanceNow, focusPastWall), focusHeightNow, -focusDistanceNow);

        float BetweenWalls(float x, float distance, float past) => float.IsPositiveInfinity(past) ? x : BetweenWalls(x, distance, past, past);

        float BetweenWalls(float x, float distance, float left, float right)
        {
            float halfWidth = distance * Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            float minX = stageMinX - left + halfWidth, maxX = stageMaxX + right - halfWidth;
            return minX < maxX ? Mathf.Clamp(x, minX, maxX) : (stageMinX + stageMaxX) * 0.5f;
        }

        /// <summary>
        /// What the picture shows at a depth, in world X and Y: from where the camera is heading (it may still be on its
        /// way), or everything it shows from here until it gets there and back. For placing effects once, as they start.
        /// For paint hanging on a point (<see cref="Lean"/>) it is where that paint has to be, before it is moved along.
        /// </summary>
        public Rect ViewAt(float z, bool wholeMove = false, Vector3? pin = null)
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (hasOverride || fighterA == null || fighterB == null) return Shown(transform.position, z, pin);
            var view = Shown(Focusing ? FocusShot() : Framing(), z, pin);
            if (!wholeMove) return view;
            foreach (var from in new[] { Shown(transform.position, z, pin), Shown(Framing(), z, pin) })
                view = Rect.MinMaxRect(Mathf.Min(view.xMin, from.xMin), Mathf.Min(view.yMin, from.yMin), Mathf.Max(view.xMax, from.xMax), Mathf.Max(view.yMax, from.yMax));
            return view;
        }

        Rect Shown(Vector3 eye, float z, Vector3? pin)
        {
            float h = (z - eye.z) * Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad), w = h * cam.aspect;
            var shift = pin is Vector3 p ? Lean(p, eye, z) : Vector2.zero;
            return new Rect(eye.x - w - shift.x, eye.y - h - shift.y, 2f * w, 2f * h);
        }

        /// <summary>
        /// How far something at a depth has to move to be seen behind the same point <paramref name="pin"/> from
        /// <paramref name="eye"/> as from straight in front of it. The paint shader does the same.
        /// </summary>
        public static Vector2 Lean(Vector3 pin, Vector3 eye, float z) => (Vector2)(pin - eye) * ((z - pin.z) / Mathf.Max(0.5f, pin.z - eye.z));

        /// <summary>The width of the picture over its height.</summary>
        public float Aspect
        {
            get
            {
                if (cam == null) cam = GetComponent<Camera>();
                return cam.aspect;
            }
        }

        /// <summary>World X of the stage walls.</summary>
        public Vector2 Walls => new Vector2(stageMinX, stageMaxX);

        void LateUpdate()
        {
            if (fighterA == null || fighterB == null) return;

            if (hasOverride)
            {
                transform.SetPositionAndRotation(overridePosition, overrideRotation);
                level = overrideRotation;
                return;
            }
            var target = Framing();
            if (snapNext)
            {
                // A hard cut into the fight view, not a swoop from the last staged shot.
                snapNext = false;
                basePosition = target;
                velocity = Vector3.zero;
                hasBase = true;
                level = Quaternion.identity;
            }
            if (Focusing) target = FocusShot();
            if (!hasBase) { basePosition = transform.position; hasBase = true; }
            if (!Held || Focusing) basePosition = Vector3.SmoothDamp(basePosition, target, ref velocity, smoothTime);

            // Eases back to the side view after the intro's angled shots; the fight view is always square on.
            level = Quaternion.Slerp(level, Quaternion.identity, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, smoothTime)));
            Vector3 eye = basePosition;
            var turn = level;
            float size = 1f;
            if (hasShot)
            {
                eye = Vector3.Lerp(basePosition, shotEye, shotWeight);
                turn = Quaternion.Slerp(level, shotTurn, shotWeight);
                cam.fieldOfView = Mathf.Lerp(fightLens, shotLens, shotWeight);
                // a shake is as big on the screen from close by as it is in the fight view
                float reach = Mathf.Abs(eye.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                size = reach / Mathf.Max(0.1f, Mathf.Abs(basePosition.z) * Mathf.Tan(fightLens * 0.5f * Mathf.Deg2Rad));
            }
            Vector3 knock = shake.At(shakeTime) * shakeStrength;
            shakeTime += Time.deltaTime;
            // the picture goes the way of the blow, so the camera goes the other way
            eye -= turn * new Vector3(knock.x, knock.y, 0f) * size;
            eye.y = Mathf.Max(eye.y, HitShotCamera.LowestEye * 0.5f);
            transform.SetPositionAndRotation(eye, turn * Quaternion.Euler(0f, 0f, knock.z));
        }
    }
}
