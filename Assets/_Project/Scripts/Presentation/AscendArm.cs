using UnityEngine;

namespace Ascend.Presentation
{
    /// <summary>
    /// The Zonai arm Link raises when using the Ascend. It isn't part of the character: at rest
    /// only the arm painted on the texture is visible, and this 3D arm appears from the right shoulder,
    /// rises above the head with its rings glowing and retracts when finished. If the Ascend
    /// fails, the rings flash red (<see cref="Fail"/>).
    /// It's built with primitives on start (no collider) and goes on the capsule's root
    /// (2 high, 1 wide, pivot at the center, facing +Z).
    /// </summary>
    public sealed class AscendArm : MonoBehaviour
    {
        [Header("Shape")]
        [Tooltip("Where the right shoulder is, relative to the capsule.")]
        [SerializeField] Vector3 shoulder = new Vector3(0.5f, 0.42f, 0f);
        [SerializeField] float length = 0.75f;
        [SerializeField] float thickness = 0.17f;

        [Header("Colors")]
        [SerializeField] Color armColor = new Color(0.17f, 0.24f, 0.19f);
        [SerializeField] Color ringColor = new Color(0.45f, 1f, 0.6f);
        [Tooltip("Ring color when the Ascend fails.")]
        [SerializeField] Color failColor = new Color(1f, 0.25f, 0.2f);
        [Tooltip("How much the rings glow with the arm up (emission intensity).")]
        [SerializeField] float glow = 4f;

        [Header("Movement")]
        [Tooltip("Degrees it turns from hanging (0) to raised (180 = vertical).")]
        [SerializeField] float raisedAngle = 170f;
        [Tooltip("Seconds it takes to rise.")]
        [SerializeField] float raiseTime = 0.25f;
        [Tooltip("Seconds it takes to lower and disappear.")]
        [SerializeField] float lowerTime = 0.35f;

        Transform pivot;
        Material armMaterial, ringMaterial;
        float progress;      // 0 = hidden, 1 = fully raised
        bool raised;
        bool failing;

        [ContextMenu("Raise")]
        public void Raise()
        {
            raised = true;
            failing = false;
        }

        /// <summary>The Ascend fails: the arm stays up and the rings flash red until the next <see cref="Raise"/>.</summary>
        [ContextMenu("Fail")]
        public void Fail()
        {
            raised = true;
            failing = true;
        }

        [ContextMenu("Lower")]
        public void Lower() => raised = false;

        void Awake()
        {
            armMaterial = CreateMaterial(armColor, 0.25f);
            ringMaterial = CreateMaterial(ringColor, 0.6f);
            ringMaterial.EnableKeyword("_EMISSION");

            // The pivot is at the shoulder: turning it moves the whole arm like a hinge.
            pivot = new GameObject("AscendArm").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = shoulder;

            // The arm hangs down from the shoulder (a Unity capsule is 2 high).
            CreatePart(PrimitiveType.Capsule, armMaterial,
                new Vector3(0f, -length * 0.5f, 0f), new Vector3(thickness, length * 0.5f, thickness));
            CreatePart(PrimitiveType.Sphere, armMaterial,
                new Vector3(0f, -length - thickness * 0.3f, 0f), Vector3.one * thickness * 1.15f);

            // Three rings along the forearm, slightly wider than the arm so they stick out.
            for (int i = 1; i <= 3; i++)
            {
                float elevation = -length * (0.25f + 0.2f * i);
                CreatePart(PrimitiveType.Cylinder, ringMaterial,
                    new Vector3(0f, elevation, 0f), new Vector3(thickness * 1.1f, 0.012f, thickness * 1.1f));
            }

            pivot.gameObject.SetActive(false);
        }

        void Update()
        {
            float seconds = raised ? raiseTime : lowerTime;
            progress = Mathf.MoveTowards(progress, raised ? 1f : 0f, Time.deltaTime / seconds);

            pivot.gameObject.SetActive(progress > 0f);
            if (progress <= 0f) return;

            // Turning around the Z axis takes the arm from hanging (down) to outward (+X) and then up.
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            pivot.localRotation = Quaternion.Euler(0f, 0f, raisedAngle * eased);

            // It appears and disappears growing from the shoulder during the first stretch of the turn.
            pivot.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 3f));

            // The rings light up as it rises and pulse a little while up; when failing, they flash red.
            float pulse = failing
                ? (Mathf.Sin(Time.time * 25f) > 0f ? 1.2f : 0.2f)
                : 1f + 0.25f * Mathf.Sin(Time.time * 10f);
            Color color = failing ? failColor : ringColor;
            ringMaterial.SetColor("_EmissionColor", color * glow * eased * pulse);
        }

        void CreatePart(PrimitiveType shape, Material material, Vector3 position, Vector3 size)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Destroy(part.GetComponent<Collider>());   // it's just an effect: it must not collide with the ceiling
            part.transform.SetParent(pivot, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Material CreateMaterial(Color color, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        void OnDestroy()
        {
            // Nobody else cleans up materials created by code.
            if (armMaterial != null) Destroy(armMaterial);
            if (ringMaterial != null) Destroy(ringMaterial);
        }
    }
}
