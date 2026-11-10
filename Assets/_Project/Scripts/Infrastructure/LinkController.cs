using Ascend.Presentation;
using UnityEngine;

namespace Ascend.Infrastructure
{
    /// <summary>
    /// Moves Link through the dungeon: he walks where the camera looks, turns toward where he goes, falls with
    /// gravity and jumps (just enough to clear a railing and drop into the courtyard). It also passes the
    /// camera the mouse and the cutaway key, and locks the cursor during play.
    /// The capsule that collides with everything is the CharacterController (2 high, 1 wide, like Unity's).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class LinkController : MonoBehaviour
    {
        [Header("Movement")]
        [Tooltip("m/s walking.")]
        [SerializeField, Range(1f, 10f)] float speed = 4.5f;
        [Tooltip("m/s running (Shift).")]
        [SerializeField, Range(1f, 15f)] float runSpeed = 8f;
        [Tooltip("Degrees per second Link turns to face where he is going.")]
        [SerializeField, Range(90f, 1440f)] float turnSpeed = 720f;

        [Header("Jump")]
        [Tooltip("Meters the feet rise. Above 0.9 he clears the railings.")]
        [SerializeField, Range(0.2f, 3f)] float jumpHeight = 1.3f;
        [Tooltip("m/s². Games use more than the real 9.8 so the jump does not feel floaty.")]
        [SerializeField, Range(5f, 40f)] float gravity = 20f;

        [Header("Camera")]
        [SerializeField] ThirdPersonCamera cam;
        [Tooltip("Degrees the camera turns per pixel of mouse movement.")]
        [SerializeField, Range(0.01f, 1f)] float sensitivity = 0.12f;

        CharacterController body;
        float verticalSpeed;

        /// <summary>
        /// While true, Link doesn't walk, jump or fall (the camera does keep turning).
        /// The Ascend uses it: during the ascent it is what moves Link.
        /// </summary>
        public bool Frozen { get; set; }

        /// <summary>Called by the dungeon generator when assembling the scene.</summary>
        public void Configure(ThirdPersonCamera cam) => this.cam = cam;

        void Awake() => body = GetComponent<CharacterController>();

        void OnEnable() => LockCursor(true);

        void OnDisable() => LockCursor(false);

        void Update()
        {
            if (DemoInput.ReleaseCursorPressed) LockCursor(false);
            else if (DemoInput.LockCursorPressed) LockCursor(true);

            if (cam != null)
            {
                // With the cursor released the mouse is for the editor, not for the camera.
                if (Cursor.lockState == CursorLockMode.Locked)
                    cam.Rotate(DemoInput.Look * sensitivity);
                if (DemoInput.CutawayPressed) cam.Cutaway = !cam.Cutaway;
            }

            if (Frozen)
            {
                verticalSpeed = 0f;   // when released, so it doesn't carry over the earlier fall
                return;
            }
            Move();
        }

        void Move()
        {
            // Forward is where the camera looks, ignoring its pitch.
            Vector3 forward = cam != null ? cam.Forward : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector2 input = DemoInput.Move;
            Vector3 direction = forward * input.y + right * input.x;
            float currentSpeed = DemoInput.Run ? runSpeed : speed;

            if (body.isGrounded)
            {
                // Slightly downward on the ground, so isGrounded doesn't flicker going down ramps or steps.
                if (verticalSpeed < 0f) verticalSpeed = -2f;
                // The launch speed needed to rise exactly jumpHeight: v = √(2·g·h).
                if (DemoInput.JumpPressed) verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
            }
            verticalSpeed -= gravity * Time.deltaTime;

            CollisionFlags collisions = body.Move((direction * currentSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
            // If the head hits the ceiling, it stops rising.
            if ((collisions & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
