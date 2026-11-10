using UnityEngine;

namespace Ascend.Presentation
{
    /// <summary>
    /// The demo's camera, with two modes:
    /// - Follow: orbits behind Link with the mouse. If there's a wall between Link and the camera, the camera
    ///   moves in front of it so as not to go into the stone (in a dungeon this happens at every step).
    /// - Cutaway: looks horizontally and cuts the dungeon open just in front of Link (<see cref="SectionView"/>): you
    ///   see Link, the ceiling in cross-section and the room above. It's only a way of drawing: the colliders stay
    ///   there, so the Ascend and the movement don't change. It's the shot for explaining.
    /// It doesn't read the keyboard or the mouse: whoever uses it says how much to turn and when to cut away.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [Tooltip("Point it looks at, relative to Link's pivot (the center of the capsule): at head height.")]
        [SerializeField] Vector3 focus = new Vector3(0f, 0.6f, 0f);

        [Header("Follow")]
        [SerializeField, Range(1.5f, 12f)] float distance = 5f;
        [Tooltip("Degrees. Positive = looks from above.")]
        [SerializeField, Range(-30f, 80f)] float pitch = 18f;
        [SerializeField] Vector2 pitchLimits = new Vector2(-20f, 70f);
        [Tooltip("Thickness of the ray that looks for walls between Link and the camera.")]
        [SerializeField, Range(0.05f, 0.5f)] float collisionRadius = 0.25f;
        [SerializeField] LayerMask obstacles = ~0;

        [Header("Cutaway (C)")]
        [SerializeField] bool cutaway;
        [SerializeField, Range(4f, 30f)] float cutawayDistance = 13f;
        [Tooltip("How many meters in front of Link the dungeon is cut.")]
        [SerializeField, Range(0.6f, 4f)] float cutawayFront = 1.2f;

        [Header("Smoothing")]
        [Tooltip("How fast it changes from one mode to the other.")]
        [SerializeField, Range(1f, 20f)] float smoothing = 6f;

        float yaw;                 // degrees around the vertical axis
        float blend;                // 0 = follow, 1 = cutaway; in between, going from one to the other
        SectionView section;

        public bool Cutaway
        {
            get => cutaway;
            set => cutaway = value;
        }

        /// <summary>Where the camera looks, horizontally: the "forward" for moving Link.</summary>
        public Vector3 Forward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>Called by the dungeon generator when assembling the scene.</summary>
        public void Configure(Transform target) => this.target = target;

        /// <summary>x = degrees to the right, y = degrees upward.</summary>
        public void Rotate(Vector2 degrees)
        {
            yaw += degrees.x;
            pitch = Mathf.Clamp(pitch - degrees.y, pitchLimits.x, pitchLimits.y);
        }

        void Start()
        {
            // It starts behind Link, looking where he looks.
            if (target != null) yaw = target.eulerAngles.y;
            blend = cutaway ? 1f : 0f;
            section = gameObject.AddComponent<SectionView>();
            section.Configure(target);
        }

        void LateUpdate()
        {
            if (target == null) return;

            // The mode change is smooth; the mouse has no delay.
            blend = Mathf.Lerp(blend, cutaway ? 1f : 0f, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            if (!cutaway && blend < 0.002f) blend = 0f;

            Vector3 center = target.position + focus;

            // In the cutaway it looks perfectly horizontal: that way the cut is vertical, as in an architect's drawing.
            float currentPitch = Mathf.Lerp(pitch, 0f, blend);
            float d = Mathf.Lerp(distance, cutawayDistance, blend);

            Quaternion orientation = Quaternion.Euler(currentPitch, yaw, 0f);
            Vector3 backward = orientation * Vector3.back;

            // It moves in front of the wall, unsmoothed: otherwise you'd see through it for an instant.
            if (blend == 0f && Physics.SphereCast(center, collisionRadius, backward, out RaycastHit hit, d, obstacles, QueryTriggerInteraction.Ignore))
                d = hit.distance;

            transform.SetPositionAndRotation(center + backward * d, orientation);
            section.Apply(blend, cutawayDistance - cutawayFront);
        }
    }
}
