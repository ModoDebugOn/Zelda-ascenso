using UnityEngine;

namespace Ascend.Presentation
{
    /// <summary>
    /// Makes a dungeon torch flicker: the light goes up and down in intensity and the flame
    /// stretches and shrinks at the same pace. It's just decoration; each torch starts at a different point
    /// of the noise so they don't all flicker at once.
    /// </summary>
    public sealed class Torch : MonoBehaviour
    {
        [SerializeField] Light lightSource;
        [SerializeField] Transform flame;
        [Tooltip("How much the light varies around its normal intensity (0.25 = 25% up or down).")]
        [SerializeField, Range(0f, 1f)] float variation = 0.25f;
        [Tooltip("How fast it flickers.")]
        [SerializeField, Range(0.5f, 20f)] float speed = 6f;

        float baseIntensity;
        Vector3 baseScale;
        float seed;

        /// <summary>Called by the dungeon generator when assembling the torch.</summary>
        public void Configure(Light lightSource, Transform flame)
        {
            this.lightSource = lightSource;
            this.flame = flame;
        }

        void Awake()
        {
            baseIntensity = lightSource.intensity;
            baseScale = flame.localScale;
            seed = Random.value * 100f;
        }

        void Update()
        {
            // Perlin noise: it changes smoothly, with no sudden jumps like Random. Mapped to -1..1.
            float noise = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f;
            lightSource.intensity = baseIntensity * (1f + variation * noise);
            flame.localScale = Vector3.Scale(baseScale, new Vector3(1f, 1f + variation * noise, 1f));
        }
    }
}
