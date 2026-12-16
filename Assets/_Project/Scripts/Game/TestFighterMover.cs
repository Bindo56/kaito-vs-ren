using UnityEngine;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// Placeholder fighter used on the test stage to prove input, physics and camera work end to end.
    /// Walks on X, jumps, crouches, always faces the opponent. Replaced later by the real fighter state machine.
    /// Two players can share one keyboard: each mover clones the actions and masks them to its control scheme.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TestFighterMover : MonoBehaviour
    {
        [SerializeField] InputActionAsset controls;
        [Tooltip("KeyboardP1, KeyboardP2 or Gamepad")]
        [SerializeField] string controlScheme = "KeyboardP1";
        [SerializeField] Transform opponent;

        [SerializeField] float walkSpeed = 3.5f;
        [SerializeField] float jumpVelocity = 7.5f;
        [SerializeField] float crouchScaleY = 0.6f;

        InputActionAsset actions;
        InputAction move;
        Rigidbody body;
        Vector3 baseScale;
        bool grounded;

        public void Configure(InputActionAsset asset, string scheme, Transform opp)
        {
            controls = asset; controlScheme = scheme; opponent = opp;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;
            baseScale = transform.localScale;
        }

        void OnEnable()
        {
            if (controls == null) return;
            actions = Instantiate(controls);
            actions.bindingMask = InputBinding.MaskByGroup(controlScheme);
            move = actions.FindAction("Fighter/Move", throwIfNotFound: true);
            foreach (var name in new[] { "LightPunch", "HeavyPunch", "LightKick", "HeavyKick" })
            {
                var n = name;
                actions.FindAction("Fighter/" + n, true).performed += _ => Debug.Log($"[{gameObject.name}] {n}");
            }
            actions.Enable();
        }

        void OnDisable()
        {
            if (actions == null) return;
            actions.Disable();
            Destroy(actions);
            actions = null;
        }

        void FixedUpdate()
        {
            Vector2 input = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
            bool crouching = grounded && input.y < -0.5f;

            var v = body.linearVelocity;
            v.x = crouching ? 0f : Mathf.Round(input.x) * walkSpeed;
            if (grounded && input.y > 0.5f) { v.y = jumpVelocity; grounded = false; }
            body.linearVelocity = v;

            transform.localScale = new Vector3(baseScale.x, crouching ? baseScale.y * crouchScaleY : baseScale.y, baseScale.z);

            if (opponent != null && grounded)
            {
                float facing = Mathf.Sign(opponent.position.x - transform.position.x);
                if (facing != 0f) transform.rotation = Quaternion.Euler(0f, facing > 0f ? 90f : -90f, 0f);
            }
        }

        void OnCollisionStay(Collision c)
        {
            foreach (var contact in c.contacts)
                if (contact.normal.y > 0.5f) { grounded = true; return; }
        }

        void OnCollisionExit(Collision c) => grounded = false;
    }
}
